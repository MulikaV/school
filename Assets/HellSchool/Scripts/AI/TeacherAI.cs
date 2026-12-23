using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Teacher: patrols a route or stands on a post, sees the player inside a vision cone
    /// (blocked by walls), hears running, gets suspicious (?), then chases (!) and catches.
    /// Moved with a kinematic Rigidbody2D (MovePosition) and has no collider, so it never
    /// pushes the player or jams corridors; catching is a distance check.
    /// What counts as "seeing" is decided by <see cref="PlayerVisibility"/>.
    /// </summary>
    public partial class TeacherAI : MonoBehaviour
    {
        public enum State { Patrol, Post, Investigate, Chase, Return, Inspect, Distracted, Stunned, Gone, Sit, Confiscate }

        const float SuspicionDecay = 0.35f;
        const float HidingDecayFactor = 2f;
        const float OpenSpotSeconds = 0.7f;
        const float BoxAlertInterval = 0.5f;
        const float LoseSightSeconds = 3f;
        const float CatchDistance = 0.6f;
        const float RepathInterval = 0.3f;
        const float LookAroundSeconds = 2.5f;
        const float InvestigateSpeedFactor = 1.4f;
        const float TurnSpeed = 240f;
        const float ChaseTurnSpeed = 600f;
        const int ConeRays = 24;
        const float BarWidth = 0.8f;
        // above the head of the drawn person
        const float BarHeight = 0.98f;
        const float MarkerHeight = 1.3f;

        public State CurrentState { get; private set; }
        /// <summary>
        /// 0..1; &gt;0 shows "?", 1 starts a chase. Every player has their own, this is the highest one.
        /// Setting a lower value calms the teacher about everybody, a higher one adds to the main suspect.
        /// </summary>
        public float Suspicion
        {
            get => suspicions[MainSuspect];
            private set
            {
                int main = MainSuspect;
                if (value > suspicions[main]) suspicions[main] = value;
                else
                    for (int i = 0; i < suspicions.Length; i++) suspicions[i] = Mathf.Min(suspicions[i], value);
            }
        }
        int MainSuspect => suspicions[1] > suspicions[0] ? 1 : 0;
        public float SuspicionOf(PlayerController2D player) => suspicions[player.Slot];
        readonly float[] suspicions = new float[2];
        public string TeacherName => config != null ? config.name : name;
        public TeacherConfig Config => config;
        public Vector2 Position => body.position;

        static readonly List<TeacherAI> Teachers = new List<TeacherAI>();
        /// <summary>Teachers of the running level.</summary>
        public static IReadOnlyList<TeacherAI> All => Teachers;

        TeacherConfig config;
        LevelBuilder2D level;
        /// <summary>The player being chased.</summary>
        PlayerController2D chased;
        GameManager2D gm;
        GameObject wallObject;
        GameObject furnitureObject;
        Rigidbody2D body;

        // movement
        Vector2 velocity;
        readonly List<Vector2> waypoints = new List<Vector2>();
        int wpIndex;
        bool hasPath;
        float facingAngle;   // degrees, 0 = +X
        float desiredAngle;

        // behaviour
        float waitTimer;
        int patrolTarget;
        int patrolDir;
        int postIndex;
        float postTimer;
        Vector2 lastSeen;
        float lostTimer;
        float repathTimer;
        Vector2Int investigateCell;
        bool looking;
        float lookTimer;
        float lookBase;

        // hiding spots
        HideSpot inspected;
        bool inspectCertain;
        float openTimer;
        float knockTimer;
        float boxAlertAt;
        readonly HashSet<HideSpot> passedSpots = new HashSet<HideSpot>();

        // vision
        readonly RaycastHit2D[] hitBuffer = new RaycastHit2D[8];
        ContactFilter2D filter;

        // visuals
        CharacterAnimator2D animator;
        Mesh coneMesh;
        Material coneMaterial;
        Vector3[] coneVerts;
        Color[] coneColors;
        TextMesh markerText;
        Transform barFill;
        SpriteRenderer barFillRenderer;
        GameObject barBackground;

        static readonly Color CalmColor = new Color(1f, 0.97f, 0.65f);
        static readonly Color SuspiciousColor = new Color(1f, 0.6f, 0.15f);
        static readonly Color ChaseColor = new Color(1f, 0.2f, 0.2f);

        // ---------------------------------------------------------------- lifecycle

        void Awake()
        {
            body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;

            filter = new ContactFilter2D();
            filter.NoFilter();
        }

        void OnEnable()
        {
            Teachers.Add(this);
            NoiseSystem2D.Noise += OnNoise;
        }

        void OnDisable()
        {
            Teachers.Remove(this);
            NoiseSystem2D.Noise -= OnNoise;
        }

        void OnDestroy()
        {
            if (gm != null) gm.LevelReset -= ResetToSpawn;
            if (coneMesh != null) Destroy(coneMesh);
            if (coneMaterial != null) Destroy(coneMaterial);
            if (bubbleSprite != null) Destroy(bubbleSprite);
        }

        public void Init(TeacherConfig cfg, LevelBuilder2D builder)
        {
            config = cfg;
            level = builder;
            wallObject = builder.WallMap.gameObject;
            furnitureObject = builder.FurnitureMap != null ? builder.FurnitureMap.gameObject : null;
            gm = GameManager2D.Instance;
            if (gm != null) gm.LevelReset += ResetToSpawn;
            BuildVisuals();
            ResetToSpawn();
            if (NetSession.IsClient) body.simulated = false; // moved by the host's messages
        }

        /// <summary>Back to the spawn cell, calm, route restarted. Also used after a catch.</summary>
        public void ResetToSpawn()
        {
            if (config == null || level == null) return;
            Vector2 p = level.CellToWorld(config.spawnCell);
            body.position = p;
            transform.position = p;
            velocity = Vector2.zero;

            ResetTrickState();
            ClearPath();
            Suspicion = 0f;
            chased = null;
            lostTimer = 0f;
            looking = false;
            waitTimer = config.mode == TeacherMode.Patrol ? config.waitSeconds : 0f;
            inspected = null;
            inspectCertain = false;
            knockTimer = config.knockSeconds;
            passedSpots.Clear();

            bool hasRoute = config.waypoints != null && config.waypoints.Length > 1;
            patrolDir = 1;
            patrolTarget = hasRoute && config.waypoints[0] == config.spawnCell ? 1 : 0;

            postIndex = 0;
            postTimer = PostSeconds(0);

            CurrentState = config.mode == TeacherMode.Patrol ? State.Patrol : State.Post;

            if (config.facings != null && config.facings.Length > 0 && config.facings[0].sqrMagnitude > 0.0001f)
                facingAngle = AngleOf(config.facings[0]);
            else if (config.mode == TeacherMode.Patrol && hasRoute)
                facingAngle = AngleOf(level.CellToWorld(config.waypoints[patrolTarget]) - p);
            else
                facingAngle = 0f;
            desiredAngle = facingAngle;
            ApplyVisuals();
        }

        // ---------------------------------------------------------------- update

        void Update()
        {
            if (config == null || level == null) return;
            if (gm == null) gm = GameManager2D.Instance;
            if (gm == null) return;

            if (NetSession.IsClient)
            {
                UpdatePuppet();
                return;
            }

            if (gm.WorldStopped)
            {
                velocity = Vector2.zero;
                ApplyVisuals();
                return;
            }

            float dt = Time.deltaTime;
            Vector2 pos = body.position;

            // Out of the game for a moment: gone to dry off, slipped or stuck.
            if (CurrentState == State.Gone) { UpdateGone(dt); return; }
            if (CurrentState == State.Stunned) { UpdateStunned(dt, pos); return; }

            // The chased one may be gone: caught by a colleague or left the network game.
            if (CurrentState == State.Chase && (chased == null || chased.IsDetained)) StopChase();

            var noticed = UpdateSuspicions(dt, pos);
            bool canSee = false;
            if (CurrentState == State.Chase)
            {
                canSee = CanSeePlayer(pos, chased);
                if (!canSee && noticed != null && SuspicionOf(noticed) >= 1f)
                {
                    // lost one, but the other one is right here
                    chased = noticed;
                    canSee = true;
                }
                suspicions[chased.Slot] = 1f;
                if (canSee) { lastSeen = chased.Position; lostTimer = 0f; }
                else lostTimer += dt;
            }
            else if (noticed != null && SuspicionOf(noticed) >= 1f)
            {
                // the guard does not start a chase he is not allowed to finish
                if (OutOfLeash(noticed.Position)) Suspicion = 0.9f;
                else EnterChase(noticed);
            }

            WatchBox();
            bool growing = noticed != null && CurrentState != State.Chase;
            if (!growing) UpdateHabits(dt, pos);

            velocity = Vector2.zero;
            if (CurrentState == State.Chase)
            {
                if (!UpdateChase(dt, pos, canSee)) return; // caught: everything was reset
            }
            else if (growing)
            {
                // Something suspicious in view: stop and stare at it.
                Vector2 to = noticed.Position - pos;
                if (to.sqrMagnitude > 0.0001f) desiredAngle = AngleOf(to);
            }
            else if (glanceTimer > 0f)
            {
                // heard something not worth walking to: just look that way
                glanceTimer -= dt;
                desiredAngle = glanceAngle;
            }
            else
            {
                switch (CurrentState)
                {
                    case State.Patrol: UpdatePatrol(dt); break;
                    case State.Post: UpdatePost(dt); break;
                    case State.Investigate: UpdateInvestigate(dt); break;
                    case State.Return: UpdateReturn(); break;
                    case State.Inspect: UpdateInspect(dt); break;
                    case State.Distracted: UpdateDistracted(dt); break;
                    case State.Sit: UpdateSit(dt); break;
                    case State.Confiscate: UpdateConfiscate(); break;
                }
            }

            float turn = CurrentState == State.Chase ? ChaseTurnSpeed : TurnSpeed;
            facingAngle = Mathf.MoveTowardsAngle(facingAngle, desiredAngle, turn * dt);
            ApplyVisuals();
        }

        void FixedUpdate()
        {
            if (velocity.sqrMagnitude > 0.0001f)
                body.MovePosition(body.position + velocity * Time.fixedDeltaTime);
        }

        /// <summary>
        /// Raises or lowers the suspicion about every player; returns the visible one that looks worst
        /// (the chased player is handled by the chase itself), or null.
        /// </summary>
        PlayerController2D UpdateSuspicions(float dt, Vector2 pos)
        {
            PlayerController2D worst = null;
            foreach (var player in PlayerController2D.All)
            {
                if (CurrentState == State.Chase && player == chased) continue;
                float value = suspicions[player.Slot];
                if (!gm.SuspicionGrace && gm.Elapsed >= player.SafeUntil && CanSeePlayer(pos, player))
                {
                    float t = Mathf.Clamp01(Vector2.Distance(pos, player.Position) / Mathf.Max(0.1f, config.visionRange));
                    suspicions[player.Slot] = Mathf.Min(1f, value + dt / Mathf.Lerp(1f, 2f, t));
                    if (worst == null || SuspicionOf(player) > SuspicionOf(worst)) worst = player;
                }
                else
                {
                    float decay = PlayerVisibility.IsHiding(player) ? SuspicionDecay * HidingDecayFactor : SuspicionDecay;
                    suspicions[player.Slot] = Mathf.Max(0f, value - decay * dt);
                }
            }
            for (int slot = PlayerController2D.All.Count; slot < suspicions.Length; slot++) suspicions[slot] = 0f; // left the game
            return worst;
        }

        void StopChase()
        {
            chased = null;
            BeginReturn();
        }

        /// <summary>This player was caught by somebody: no reason to look for them any more.</summary>
        public void Forget(PlayerController2D player)
        {
            suspicions[player.Slot] = 0f;
            if (CurrentState == State.Chase && chased == player) StopChase();
        }

        // ---------------------------------------------------------------- states

        void UpdatePatrol(float dt)
        {
            if (config.waypoints == null || config.waypoints.Length < 2) return;
            if (waitTimer > 0f)
            {
                waitTimer -= dt;
                return;
            }
            if (!hasPath && !StartPathTo(config.waypoints[patrolTarget]))
            {
                waitTimer = 1f;
                return;
            }
            if (Follow(WalkSpeed))
            {
                waitTimer = config.waitSeconds;
                AdvancePatrol();
            }
        }

        void AdvancePatrol()
        {
            int n = config.waypoints.Length;
            if (config.loop)
            {
                patrolTarget = (patrolTarget + 1) % n;
                return;
            }
            int next = patrolTarget + patrolDir;
            if (next < 0 || next >= n)
            {
                patrolDir = -patrolDir;
                next = patrolTarget + patrolDir;
            }
            patrolTarget = Mathf.Clamp(next, 0, n - 1);
        }

        void UpdatePost(float dt)
        {
            if (UpdateSitSchedule(dt)) return;
            if (config.facings == null || config.facings.Length == 0) return;
            Vector2 f = config.facings[postIndex];
            if (f.sqrMagnitude > 0.0001f) desiredAngle = AngleOf(f);
            if (config.facings.Length < 2) return;

            postTimer -= dt;
            if (postTimer <= 0f)
            {
                postIndex = (postIndex + 1) % config.facings.Length;
                postTimer = PostSeconds(postIndex);
            }
        }

        float PostSeconds(int index)
        {
            if (config.facingSeconds != null && index < config.facingSeconds.Length && config.facingSeconds[index] > 0f)
                return config.facingSeconds[index];
            return config.turnSeconds;
        }

        void BeginInvestigate(Vector2Int cell)
        {
            LeaveChair();
            CurrentState = State.Investigate;
            investigateCell = ClampToLeash(cell);
            looking = false;
            ClearPath();
        }

        void UpdateInvestigate(float dt)
        {
            if (!looking)
            {
                bool reachable = hasPath || StartPathTo(investigateCell);
                if (!reachable || Follow(HurrySpeed))
                {
                    looking = true;
                    lookTimer = LookAroundSeconds;
                    lookBase = facingAngle;
                }
                return;
            }

            lookTimer -= dt;
            float t = LookAroundSeconds - lookTimer;
            desiredAngle = lookBase + Mathf.Sin(t * 2.5f) * 80f;
            if (lookTimer <= 0f) BeginReturn();
        }

        /// <summary>Goes to check a cell (noise, a suspicious box, distractions of part B). Ignored while
        /// chasing or while pulling someone out of a hiding spot.</summary>
        public void Investigate(Vector2Int cell)
        {
            if (!CanBeDistracted) return;
            var walkable = level.NearestWalkable(cell);
            if (walkable.HasValue) BeginInvestigate(walkable.Value);
        }

        // ---------------------------------------------------------------- hiding spots

        /// <summary>
        /// Walk to a locker or stall, open it and catch the player if inside. <paramref name="certain"/> =
        /// the teacher saw the player go in (also interrupts a chase and cannot be distracted by noise).
        /// Returns false when the teacher is busy or there is no way to the spot.
        /// </summary>
        public bool InspectSpot(HideSpot spot, bool certain)
        {
            if (spot == null || !spot.IsFull) return false;
            if (CurrentState == State.Stunned || CurrentState == State.Gone) return false;
            if (OutOfLeash(spot.Position)) return false;
            if (!certain && (CurrentState == State.Chase || CurrentState == State.Inspect)) return false;

            // the free cell next to the spot that is closest to the teacher
            Vector2Int? approach = null;
            float best = float.MaxValue;
            foreach (var side in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                var cell = spot.Cell + side;
                if (!level.IsWalkable(cell)) continue;
                float d = (level.CellToWorld(cell) - body.position).sqrMagnitude;
                if (d < best) { best = d; approach = cell; }
            }
            if (!approach.HasValue || !StartPathTo(approach.Value)) return false;

            LeaveChair();
            CurrentState = State.Inspect;
            inspected = spot;
            inspectCertain = certain;
            openTimer = OpenSpotSeconds;
            looking = false;
            // below 1, otherwise a former chase would restart at once
            Suspicion = Mathf.Min(Suspicion, 0.9f);
            return true;
        }

        void UpdateInspect(float dt)
        {
            if (inspected == null) { BeginReturn(); return; }
            if (hasPath && !Follow(HurrySpeed)) return;

            Vector2 to = inspected.Position - body.position;
            if (to.sqrMagnitude > 0.0001f) desiredAngle = AngleOf(to);
            openTimer -= dt;
            if (openTimer > 0f) return;

            var hidden = inspected.Occupant;
            if (hidden != null)
            {
                gm.Caught(TeacherName, hidden);
                if (CurrentState != State.Inspect) return; // everybody was caught: every teacher is back in place
            }
            inspected = null;
            BeginReturn();
        }

        // Teacher habits from the config: opening spots on the way, knocking on lockers near the post.
        void UpdateHabits(float dt, Vector2 pos)
        {
            if (CurrentState != State.Patrol && CurrentState != State.Post) return;

            if (config.inspectRadius > 0f)
            {
                foreach (var spot in HideSpot.FullSpots)
                {
                    if ((spot.Position - pos).magnitude > config.inspectRadius) { passedSpots.Remove(spot); continue; }
                    // one roll per pass, and never through a wall
                    if (!passedSpots.Add(spot) || !HasClearView(pos, spot.Position)) continue;
                    if (Random.value < config.inspectChance && InspectSpot(spot, false)) return;
                }
            }

            if (config.knockRadius <= 0f) return;
            knockTimer -= dt;
            if (knockTimer > 0f) return;
            knockTimer = config.knockSeconds;

            var near = new List<HideSpot>();
            Vector2 post = level.CellToWorld(config.spawnCell);
            foreach (var spot in HideSpot.FullSpots)
                if (spot.Kind == HideKind.Locker && (spot.Position - post).magnitude <= config.knockRadius) near.Add(spot);
            if (near.Count == 0) return;

            var knocked = near[Random.Range(0, near.Count)];
            foreach (var spot in near)
                if (spot.IsOccupied) knocked = spot;
            NetSession.SendKnock(knocked.Position);
            ShowKnock(transform.parent, knocked.Position);
            if (knocked.IsOccupied) InspectSpot(knocked, false);
        }

        // True when no wall is in the way; the spot itself is a wall-like tile, so stop just short of it.
        bool HasClearView(Vector2 from, Vector2 spot)
        {
            Vector2 to = spot - from;
            float dist = to.magnitude - 0.75f;
            return dist <= 0f || WallDistance(from, to.normalized, dist) >= dist - 0.01f;
        }

        public static void ShowKnock(Transform parent, Vector2 position)
        {
            var go = new GameObject("Knock");
            go.transform.SetParent(parent, false);
            go.transform.position = position + Vector2.up * 0.6f;
            var text = go.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            text.fontSize = 64;
            text.characterSize = 0.07f;
            text.fontStyle = FontStyle.Bold;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.text = "тук-тук";
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = SortingOrders.Marker;
            Destroy(go, 1.2f);
        }

        // A box that walks inside the cone is worth a look.
        void WatchBox()
        {
            if (gm.SuspicionGrace || Time.time < boxAlertAt || CurrentState == State.Chase) return;
            foreach (var player in PlayerController2D.All)
            {
                if (!player.Hiding.BoxMoving || !IsInViewCone(player.Position)) continue;
                boxAlertAt = Time.time + BoxAlertInterval;
                Investigate(level.WorldToCell(player.Position));
                return;
            }
        }

        void BeginReturn()
        {
            CurrentState = State.Return;
            ClearPath();
        }

        void UpdateReturn()
        {
            Vector2Int home = config.spawnCell;
            if (config.mode == TeacherMode.Patrol && config.waypoints != null && config.waypoints.Length > 0)
                home = config.waypoints[Mathf.Clamp(patrolTarget, 0, config.waypoints.Length - 1)];

            bool reachable = hasPath || StartPathTo(home);
            if (reachable && !Follow(WalkSpeed)) return;

            // Back on the route: resume.
            ClearPath();
            if (config.mode == TeacherMode.Patrol)
            {
                CurrentState = State.Patrol;
                waitTimer = 0f;
            }
            else
            {
                CurrentState = State.Post;
                postIndex = 0;
                postTimer = PostSeconds(0);
            }
        }

        void EnterChase(PlayerController2D player)
        {
            LeaveChair();
            glanceTimer = 0f;
            Radio(player.Position);
            CurrentState = State.Chase;
            chased = player;
            suspicions[player.Slot] = 1f;
            lastSeen = player.Position;
            lostTimer = 0f;
            repathTimer = 0f;
            looking = false;
            ClearPath();
            if (gm != null) gm.NotifySpotted();
        }

        /// <summary>Returns false when the player was caught and the teacher was reset.</summary>
        bool UpdateChase(float dt, Vector2 pos, bool canSee)
        {
            Vector2 playerPos = chased.Position;
            if (!chased.IsHidden && Vector2.Distance(pos, playerPos) < CatchDistance && gm.CanCatch)
            {
                gm.Caught(TeacherName, chased);
                return false;
            }

            if (!canSee && lostTimer >= LoseSightSeconds)
            {
                BeginInvestigate(level.WorldToCell(lastSeen));
                Suspicion = 0.5f;
                return true;
            }

            if (OutOfLeash(playerPos) && (AtLeashEnd(pos) || !hasPath))
            {
                Say("Пост не брошу!");
                Suspicion = 0.5f;
                BeginReturn();
                return true;
            }

            if (canSee && !OutOfLeash(playerPos) && StraightLineClear(pos, playerPos))
            {
                // Straight line to the player, no wall or furniture in between
                // (sight passes over low furniture, but the body cannot).
                waypoints.Clear();
                waypoints.Add(playerPos);
                wpIndex = 0;
                hasPath = true;
            }
            else
            {
                repathTimer -= dt;
                if (!hasPath || repathTimer <= 0f)
                {
                    repathTimer = RepathInterval;
                    StartPathTo(ClampToLeash(level.WorldToCell(lastSeen)));
                }
            }

            if (hasPath) Follow(ChaseSpeed);
            return true;
        }

        // ---------------------------------------------------------------- noise

        void OnNoise(Vector2 position, float radius)
        {
            if (config == null || level == null || body == null || NetSession.IsClient) return;
            if (!CanBeDistracted) return;
            if (gm != null && (gm.WorldStopped || gm.SuspicionGrace)) return;
            if (Vector2.Distance(body.position, position) > radius) return;

            var cell = level.NearestWalkable(level.WorldToCell(position));
            if (!cell.HasValue) return;
            BeginInvestigate(cell.Value);
            Vector2 to = position - body.position;
            if (to.sqrMagnitude > 0.0001f) desiredAngle = AngleOf(to);
            if (Has(TeacherTrait.Whistle)) BlowWhistle(cell.Value);
        }

        // ---------------------------------------------------------------- vision

        /// <summary>True if this teacher sees the player right now (cone, walls and hiding rules).</summary>
        public bool SeesPlayerNow(PlayerController2D player) => CanSeePlayer(body.position, player);

        /// <summary>Geometry only: the point is inside the cone and no wall is in the way.</summary>
        public bool IsInViewCone(Vector2 target) => InCone(body.position, target);

        bool CanSeePlayer(Vector2 pos, PlayerController2D player) =>
            InCone(pos, player.Position) && PlayerVisibility.CanBeSeenBy(player, this, Vector2.Distance(pos, player.Position), pos);

        bool InCone(Vector2 pos, Vector2 target)
        {
            if (IsBlind) return false;
            Vector2 to = target - pos;
            float dist = to.magnitude;
            if (dist > config.visionRange) return false;
            if (dist < 0.05f) return true;

            bool closeInChase = CurrentState == State.Chase && dist < 1.2f;
            if (!closeInChase)
            {
                float off = Mathf.Abs(Mathf.DeltaAngle(facingAngle, AngleOf(to)));
                if (off > VisionAngle * 0.5f) return false;
            }
            return WallDistance(pos, to / dist, dist) >= dist - 0.01f;
        }

        /// <summary>Distance along the ray to the first wall (only the Walls tilemap collider counts), or maxDist.</summary>
        float WallDistance(Vector2 origin, Vector2 dir, float maxDist)
        {
            int n = Physics2D.Raycast(origin, dir, filter, hitBuffer, maxDist);
            float best = maxDist;
            for (int i = 0; i < n; i++)
            {
                Collider2D c = hitBuffer[i].collider;
                if (c == null || c.gameObject != wallObject) continue;
                if (hitBuffer[i].distance < best) best = hitBuffer[i].distance;
            }
            return best;
        }

        /// <summary>True if a teacher-sized circle can move straight from a to b without hitting walls or furniture.</summary>
        bool StraightLineClear(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float dist = d.magnitude;
            if (dist < 0.01f) return true;
            int n = Physics2D.CircleCast(a, BodyCastRadius, d / dist, filter, hitBuffer, dist);
            for (int i = 0; i < n; i++)
            {
                Collider2D c = hitBuffer[i].collider;
                if (c == null) continue;
                if (c.gameObject == wallObject || (furnitureObject != null && c.gameObject == furnitureObject)) return false;
            }
            return true;
        }

        const float BodyCastRadius = 0.3f;

        // ---------------------------------------------------------------- pathing

        void ClearPath()
        {
            waypoints.Clear();
            wpIndex = 0;
            hasPath = false;
        }

        bool StartPathTo(Vector2Int goal)
        {
            ClearPath();
            Vector2Int start = level.WorldToCell(body.position);
            if (!level.IsWalkable(start))
            {
                var near = level.NearestWalkable(start);
                if (!near.HasValue) return false;
                start = near.Value;
            }
            List<Vector2Int> path = null;
            if (KnowsTraps)
            {
                // go around traps this teacher saw being set
                Vector2Int safeGoal = SafeCell(goal);
                path = GridPathfinder.FindPath(start, safeGoal, c => level.IsWalkable(c) && (c == start || !Avoids(c)));
            }
            // no way around: walk through (the teacher knows the trap and steps over it)
            if (path == null) path = GridPathfinder.FindPath(start, goal, level.IsWalkable);
            if (path == null) return false;

            for (int i = 0; i < path.Count; i++)
            {
                if (i == 0 && path.Count > 1) continue; // we are already in the first cell
                waypoints.Add(level.CellToWorld(path[i]));
            }
            wpIndex = 0;
            hasPath = true;
            return true;
        }

        /// <summary>Moves towards the next waypoint; returns true when the path is finished.</summary>
        bool Follow(float speed)
        {
            Vector2 pos = body.position;
            float reach = Mathf.Max(0.1f, speed * Mathf.Max(Time.fixedDeltaTime, Time.deltaTime));
            while (wpIndex < waypoints.Count && (waypoints[wpIndex] - pos).magnitude <= reach) wpIndex++;
            if (wpIndex >= waypoints.Count)
            {
                hasPath = false;
                return true;
            }
            Vector2 dir = (waypoints[wpIndex] - pos).normalized;
            velocity = dir * speed;
            desiredAngle = AngleOf(dir);
            return false;
        }

        static float AngleOf(Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;

        // ---------------------------------------------------------------- visuals

        void BuildVisuals()
        {
            animator = CharacterAnimator2D.Attach(gameObject, config.look);

            // Vision cone mesh.
            var coneGo = new GameObject("VisionCone");
            coneGo.transform.SetParent(transform, false);
            var mf = coneGo.AddComponent<MeshFilter>();
            var mr = coneGo.AddComponent<MeshRenderer>();
            coneRenderer = mr;
            coneMaterial = new Material(Shader.Find("Sprites/Default"));
            mr.sharedMaterial = coneMaterial;
            mr.sortingOrder = SortingOrders.VisionCone;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            coneMesh = new Mesh { name = "VisionCone" };
            coneMesh.MarkDynamic();
            coneVerts = new Vector3[ConeRays + 2];
            coneColors = new Color[ConeRays + 2];
            var tris = new int[ConeRays * 3];
            for (int i = 0; i < ConeRays; i++)
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i + 2;
                tris[i * 3 + 2] = i + 1;
            }
            coneMesh.vertices = coneVerts;
            coneMesh.colors = coneColors;
            coneMesh.triangles = tris;
            mf.sharedMesh = coneMesh;

            // "?" / "!" marker above the head.
            var markerGo = new GameObject("Marker");
            markerGo.transform.SetParent(transform, false);
            markerGo.transform.localPosition = new Vector3(0f, MarkerHeight, 0f);
            markerText = markerGo.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            markerText.font = font;
            markerText.fontSize = 64;
            markerText.characterSize = 0.1f;
            markerText.fontStyle = FontStyle.Bold;
            markerText.anchor = TextAnchor.MiddleCenter;
            markerText.alignment = TextAlignment.Center;
            markerText.text = "";
            var markerRenderer = markerGo.GetComponent<MeshRenderer>();
            markerRenderer.sharedMaterial = font.material;
            markerRenderer.sortingOrder = SortingOrders.Marker;

            BuildBubble(font);

            // Suspicion bar: dark background and a fill that grows left to right.
            barBackground = new GameObject("BarBackground");
            barBackground.transform.SetParent(transform, false);
            barBackground.transform.localPosition = new Vector3(0f, BarHeight, 0f);
            barBackground.transform.localScale = new Vector3(BarWidth + 0.06f, 0.14f, 1f);
            var bgRenderer = barBackground.AddComponent<SpriteRenderer>();
            bgRenderer.sprite = ProceduralSprites.Make(4, (x, y) => new Color32(255, 255, 255, 255));
            bgRenderer.color = new Color(0f, 0f, 0f, 0.65f);
            bgRenderer.sortingOrder = SortingOrders.BarBackground;

            var fillGo = new GameObject("BarFill");
            fillGo.transform.SetParent(transform, false);
            barFill = fillGo.transform;
            barFillRenderer = fillGo.AddComponent<SpriteRenderer>();
            barFillRenderer.sprite = bgRenderer.sprite;
            barFillRenderer.sortingOrder = SortingOrders.BarFill;
        }

        void ApplyVisuals()
        {
            if (animator == null) return;
            float radians = facingAngle * Mathf.Deg2Rad;
            animator.SetMotion(velocity, new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)));

            bool chasing = CurrentState == State.Chase;
            Color tint = chasing ? ChaseColor : (Suspicion > 0.001f ? SuspiciousColor : CalmColor);
            UpdateCone(tint);
            UpdateBubble();

            // Marker and bar.
            if (chasing || Suspicion >= 1f)
            {
                markerText.text = "!";
                markerText.color = ChaseColor;
            }
            else if (Suspicion > 0.001f)
            {
                markerText.text = "?";
                markerText.color = SuspiciousColor;
            }
            else
            {
                markerText.text = "";
            }

            bool showBar = Suspicion > 0.001f;
            barBackground.SetActive(showBar);
            barFill.gameObject.SetActive(showBar);
            if (showBar)
            {
                float w = BarWidth * Mathf.Clamp01(Suspicion);
                barFill.localPosition = new Vector3(-BarWidth * 0.5f + w * 0.5f, BarHeight, 0f);
                barFill.localScale = new Vector3(Mathf.Max(0.001f, w), 0.08f, 1f);
                barFillRenderer.color = Color.Lerp(SuspiciousColor, ChaseColor, Suspicion);
            }
        }

        void UpdateCone(Color tint)
        {
            Vector2 origin = transform.position;
            float angle = VisionAngle;
            float half = angle * 0.5f;
            Color centre = new Color(tint.r, tint.g, tint.b, 0.5f);
            Color rim = new Color(tint.r, tint.g, tint.b, 0.18f);

            coneVerts[0] = Vector3.zero;
            coneColors[0] = centre;
            for (int i = 0; i <= ConeRays; i++)
            {
                float a = (facingAngle - half + angle * i / ConeRays) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float d = WallDistance(origin, dir, config.visionRange);
                coneVerts[i + 1] = new Vector3(dir.x * d, dir.y * d, 0f);
                coneColors[i + 1] = rim;
            }
            coneMesh.vertices = coneVerts;
            coneMesh.colors = coneColors;
            coneMesh.RecalculateBounds();
        }
    }
}