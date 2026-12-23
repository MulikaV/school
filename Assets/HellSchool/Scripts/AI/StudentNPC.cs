using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    public enum StudentRole
    {
        /// <summary>Sits at a desk and now and then looks around.</summary>
        Seated,
        /// <summary>Stands in a small group, facing the others.</summary>
        Chatting,
        /// <summary>Strolls between random points of an area.</summary>
        Wandering,
        /// <summary>One of a few friends who walk a route together at every bell: a crowd to hide in.</summary>
        Group,
    }

    /// <summary>
    /// Ambient schoolchild. Has no collider, so it never blocks the player or the teachers'
    /// sight, and it does not react to the player.
    /// </summary>
    public class StudentNPC : MonoBehaviour
    {
        const float WalkSpeed = 1.8f;

        /// <summary>As fast as a crouching player, so one can walk along inside the group.</summary>
        const float GroupSpeed = 2f;
        const float PuppetCatchUp = 12f;

        static readonly List<StudentNPC> Students = new List<StudentNPC>();
        /// <summary>Students of the running level in spawn order.</summary>
        public static IReadOnlyList<StudentNPC> All => Students;

        /// <summary>Number of students within <paramref name="radius"/> of a point (crowd hiding, stage 3).</summary>
        public static int IsNear(Vector2 pos, float radius)
        {
            int count = 0;
            foreach (var s in All)
                if (((Vector2)s.transform.position - pos).sqrMagnitude <= radius * radius) count++;
            return count;
        }

        StudentSpawn spawn;
        LevelBuilder2D level;
        CharacterAnimator2D animator;
        Rigidbody2D body;

        Vector2 homeFacing;
        Vector2 facing;
        Vector2 velocity;
        float timer;

        // errands of part B: a question for a teacher, running around during a fire alarm
        enum Errand { None, ToTeacher, Talking, Home, Alarm }
        Errand errand;
        TeacherAI asked;
        float errandUntil;
        float repathAt;
        public bool IsFree => errand == Errand.None && !BusyOnHost;
        /// <summary>On the client: the host says this student is on an errand.</summary>
        public bool BusyOnHost { get; set; }

        // walking a route at the bell
        int routeIndex;
        int routeStep = -1;
        bool onRoute;

        StudentNetState netState;
        bool hasNetState;
        bool sitting;

        readonly List<Vector2> waypoints = new List<Vector2>();
        int wpIndex;

        void OnEnable() => Students.Add(this);
        void OnDisable() => Students.Remove(this);

        public void Init(StudentSpawn studentSpawn, CharacterLook look, LevelBuilder2D builder)
        {
            spawn = studentSpawn;
            level = builder;

            body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;

            homeFacing = spawn.Facing.sqrMagnitude > 0f ? spawn.Facing.normalized : Vector2.down;
            facing = homeFacing;
            timer = Random.Range(0.5f, 4f);

            animator = CharacterAnimator2D.Attach(gameObject, look);
            animator.SetMotion(Vector2.zero, facing);
            if (spawn.Role == StudentRole.Seated) SetSitting(true);
            if (NetSession.IsClient) body.simulated = false; // moved by the host's messages
        }

        void SetSitting(bool value)
        {
            sitting = value;
            animator.SetSitting(value);
        }

        void Update()
        {
            if (level == null) return;
            if (NetSession.IsClient)
            {
                UpdatePuppet();
                return;
            }
            velocity = Vector2.zero;
            if (errand != Errand.None) RunErrand();
            else if (onRoute) WalkRoute();
            else if (spawn.Role == StudentRole.Wandering) Wander();
            else Idle();
            animator.SetMotion(velocity, facing);
        }

        void FixedUpdate()
        {
            if (velocity.sqrMagnitude > 0.0001f)
                body.MovePosition(body.position + velocity * Time.fixedDeltaTime);
        }

        // ---------------------------------------------------------------- bell

        /// <summary>The bell rings: a group walks to the other end of its route.</summary>
        public void OnBell()
        {
            if (spawn.Role != StudentRole.Group || errand != Errand.None || onRoute) return;
            routeStep = -routeStep;
            routeIndex += routeStep;
            onRoute = StartRouteLeg();
        }

        bool StartRouteLeg()
        {
            if (!PathTo(spawn.Route[routeIndex])) return false;
            // keep the own place in the group, but do not brush along the walls
            for (int i = 0; i < waypoints.Count; i++)
                if (level.IsWalkable(level.WorldToCell(waypoints[i] + spawn.Offset * 1.4f))) waypoints[i] += spawn.Offset;
            return true;
        }

        void WalkRoute()
        {
            if (!Step(GroupSpeed)) return;
            int next = routeIndex + routeStep;
            if (next >= 0 && next < spawn.Route.Length)
            {
                routeIndex = next;
                onRoute = StartRouteLeg();
                return;
            }
            onRoute = false;
            facing = homeFacing;
        }

        // ---------------------------------------------------------------- network

        public StudentNetState CaptureNet() => new StudentNetState
        {
            Position = body.position,
            Facing = facing,
            Speed = velocity.magnitude,
            Sitting = sitting,
        };

        public void ApplyNet(StudentNetState state)
        {
            if (!hasNetState || ((Vector2)transform.position - state.Position).sqrMagnitude > 9f) transform.position = state.Position;
            netState = state;
            hasNetState = true;
            if (state.Sitting != sitting) SetSitting(state.Sitting);
        }

        void UpdatePuppet()
        {
            if (!hasNetState) return;
            transform.position = Vector2.Lerp(transform.position, netState.Position, 1f - Mathf.Exp(-PuppetCatchUp * Time.deltaTime));
            animator.SetMotion(netState.Facing * netState.Speed, netState.Facing);
        }

        // ---------------------------------------------------------------- errands

        Vector2 Home => level.CellToWorld(spawn.Route != null ? spawn.Route[routeIndex] : spawn.Cell) + spawn.Offset;

        /// <summary>Walks up to the teacher and keeps them busy with a question.</summary>
        public void AskTeacher(TeacherAI teacher)
        {
            StartErrand(Errand.ToTeacher, 20f);
            asked = teacher;
            repathAt = 0f;
        }

        /// <summary>Fire alarm: runs around the corridors for a while.</summary>
        public void Alarm(float seconds)
        {
            StartErrand(Errand.Alarm, seconds);
        }

        /// <summary>Back in place at once (after a catch).</summary>
        public void ResetToHome()
        {
            if (errand == Errand.None) return;
            body.position = Home;
            transform.position = Home;
            FinishErrand();
        }

        void StartErrand(Errand kind, float seconds)
        {
            errand = kind;
            onRoute = false;
            errandUntil = Time.time + seconds;
            asked = null;
            waypoints.Clear();
            wpIndex = 0;
            if (spawn.Role == StudentRole.Seated) SetSitting(false);
        }

        void FinishErrand()
        {
            errand = Errand.None;
            asked = null;
            waypoints.Clear();
            wpIndex = 0;
            facing = homeFacing;
            timer = Random.Range(1f, 4f);
            if (spawn.Role == StudentRole.Seated) SetSitting(true);
        }

        void GoHome()
        {
            errand = Errand.Home;
            asked = null;
            var cell = level.NearestWalkable(level.WorldToCell(Home));
            if (cell.HasValue && PathTo(cell.Value)) waypoints.Add(Home);
            else { waypoints.Clear(); waypoints.Add(Home); wpIndex = 0; }
        }

        bool PathTo(Vector2Int goal)
        {
            waypoints.Clear();
            wpIndex = 0;
            var start = level.NearestWalkable(level.WorldToCell(body.position));
            if (!start.HasValue) return false;
            var path = GridPathfinder.FindPath(start.Value, goal, level.IsWalkable);
            if (path == null) return false;
            for (int i = path.Count > 1 ? 1 : 0; i < path.Count; i++) waypoints.Add(level.CellToWorld(path[i]));
            return true;
        }

        void RunErrand()
        {
            switch (errand)
            {
                case Errand.ToTeacher:
                    if (asked == null || Time.time > errandUntil || !asked.CanBeDistracted) { GoHome(); return; }
                    Vector2 to = asked.Position - body.position;
                    if (to.magnitude < 1.5f)
                    {
                        facing = to.normalized;
                        float seconds = asked.Distract(TrickKind.ChattyStudent, level.WorldToCell(asked.Position), 5f,
                            "Какой ещё вопрос?", stay: true, focus: body.position);
                        if (seconds <= 0f) { GoHome(); return; }
                        errand = Errand.Talking;
                        errandUntil = Time.time + seconds;
                        return;
                    }
                    if (Time.time >= repathAt)
                    {
                        repathAt = Time.time + 0.5f;
                        var cell = level.NearestWalkable(level.WorldToCell(asked.Position));
                        if (!cell.HasValue || !PathTo(cell.Value)) { GoHome(); return; }
                    }
                    Step(WalkSpeed * 1.3f);
                    break;
                case Errand.Talking:
                    if (Time.time > errandUntil) GoHome();
                    break;
                case Errand.Home:
                    if (Step(WalkSpeed)) FinishErrand();
                    break;
                case Errand.Alarm:
                    if (Time.time > errandUntil) { GoHome(); return; }
                    if (Step(WalkSpeed * 1.3f)) PickCorridorCell();
                    break;
            }
        }

        void PickCorridorCell()
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                var cell = level.WorldToCell(body.position) + new Vector2Int(Random.Range(-10, 11), Random.Range(-10, 11));
                if (LevelMap.At(cell.x, cell.y) == '.' && PathTo(cell)) return;
            }
            // nothing nearby is a corridor (still inside a room): head for the central one
            PathTo(new Vector2Int(30, 30));
        }

        // Follows the path; true when there is nothing left to walk.
        bool Step(float speed)
        {
            Vector2 pos = body.position;
            float reach = Mathf.Max(0.1f, speed * Mathf.Max(Time.fixedDeltaTime, Time.deltaTime));
            while (wpIndex < waypoints.Count && (waypoints[wpIndex] - pos).magnitude <= reach) wpIndex++;
            if (wpIndex >= waypoints.Count) return true;
            facing = (waypoints[wpIndex] - pos).normalized;
            velocity = facing * speed;
            return false;
        }

        // Mostly looks the home way, sometimes glances to a side for a moment.
        void Idle()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;

            if (facing == homeFacing && Random.value < 0.5f)
            {
                var side = new Vector2(-homeFacing.y, homeFacing.x);
                facing = Random.value < 0.5f ? side : -side;
                timer = Random.Range(0.8f, 1.8f);
            }
            else
            {
                facing = homeFacing;
                timer = Random.Range(3f, 8f);
            }
        }

        void Wander()
        {
            if (wpIndex >= waypoints.Count)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f && !PickDestination()) timer = 1f;
                return;
            }

            Vector2 pos = body.position;
            float reach = Mathf.Max(0.1f, WalkSpeed * Mathf.Max(Time.fixedDeltaTime, Time.deltaTime));
            while (wpIndex < waypoints.Count && (waypoints[wpIndex] - pos).magnitude <= reach) wpIndex++;
            if (wpIndex >= waypoints.Count)
            {
                timer = Random.Range(1.5f, 4f);
                return;
            }
            facing = (waypoints[wpIndex] - pos).normalized;
            velocity = facing * WalkSpeed;
        }

        bool PickDestination()
        {
            RectInt area = spawn.Area;
            var goal = new Vector2Int(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
            // only stop on open floor, never in a doorway or on a marker
            if (!LevelMap.IsFloor(LevelMap.At(goal.x, goal.y))) return false;

            var path = GridPathfinder.FindPath(level.WorldToCell(body.position), goal, level.IsWalkable);
            if (path == null || path.Count < 2) return false;

            waypoints.Clear();
            for (int i = 1; i < path.Count; i++) waypoints.Add(level.CellToWorld(path[i]));
            wpIndex = 0;
            return true;
        }
    }
}
