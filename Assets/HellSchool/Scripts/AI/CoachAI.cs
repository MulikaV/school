using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Coach Hammond: follows his routine by the bell, sees with a cone of vision,
    /// hears running and gadgets, reacts to pranks, catches the player.
    /// </summary>
    public class CoachAI : MonoBehaviour
    {
        public enum Mode { Routine, Investigate, Summoned, Reaction, Catching, Breakdown }

        [Header("Movement")]
        public float walkSpeed = 2.3f;
        public float hurrySpeed = 4.6f;
        public float turnSpeed = 8f;

        [Header("Senses")]
        public float viewRange = 10f;
        public float crouchViewRange = 6f;
        public float viewHalfAngle = 55f;
        public float closeSense = 1.6f;
        public float eyeHeight = 1.9f;

        public Mode CurrentMode { get; private set; } = Mode.Routine;
        public float Suspicion { get; private set; }
        public bool SeesPlayer { get; private set; }
        public string Bubble { get; private set; }
        public Activity CurrentActivity => act;
        public bool Watching => SeesPlayer && Suspicion > 0.3f &&
                                (CurrentMode == Mode.Routine || CurrentMode == Mode.Investigate || CurrentMode == Mode.Summoned);

        WaypointGraph graph;
        List<Activity> block;
        int actIndex = -1;
        Activity act;
        bool acting, arrived, hurry, moving, shouted;
        float actTimer, lookTimer, reactionTimer, catchTimer, catchCooldown, bubbleTimer, animT, stuckChairTimer;
        readonly Queue<Activity> forced = new Queue<Activity>();
        List<Vector3> path = new List<Vector3>();
        int pathIdx;
        PrankReaction reaction;
        Transform visual, backSocket;
        GameObject stuckChair;

        PlayerController Player => GameManager.I != null ? GameManager.I.Player : null;

        public void Init(WaypointGraph g)
        {
            graph = g;
            visual = CharacterVisuals.BuildCoach(transform, out backSocket);
        }

        void OnEnable() { NoiseSystem.OnNoise += OnNoise; }
        void OnDisable() { NoiseSystem.OnNoise -= OnNoise; }

        void Start()
        {
            if (GameClock.I != null) GameClock.I.OnPeriodChanged += OnPeriodChanged;
        }

        void OnDestroy()
        {
            if (GameClock.I != null) GameClock.I.OnPeriodChanged -= OnPeriodChanged;
        }

        // ---------------- routine ----------------

        void OnPeriodChanged(Period p)
        {
            block = CoachRoutine.For(p.kind);
            actIndex = -1;
            // a busy coach (investigating, reacting...) picks up the new period's list when he resumes;
            // queued forced steps (the panic run to the fountain) are kept
            if (CurrentMode != Mode.Routine) act = null;
            if (p.kind == PeriodKind.Class && GameClock.I.CurrentIndex > 0) Say("Звонок! Все по местам!", 2.5f);
            else if (p.kind == PeriodKind.Passing) Say("Перемена! Шагом, не бегом!", 2.5f);
            if (CurrentMode == Mode.Routine) NextActivity();
        }

        void NextActivity()
        {
            if (forced.Count > 0) act = forced.Dequeue();
            else if (block != null && block.Count > 0)
            {
                actIndex = (actIndex + 1) % block.Count;
                act = block[actIndex];
            }
            else act = null;
            if (act != null) StartActivity();
        }

        void StartActivity()
        {
            acting = false;
            hurry = act.hurry;
            SetPath(graph.PathFrom(transform.position, act.node));
        }

        void ResumeRoutine()
        {
            CurrentMode = Mode.Routine;
            if (act == null) NextActivity();
            else StartActivity();
        }

        void SetPath(List<Vector3> p)
        {
            path = p ?? new List<Vector3>();
            pathIdx = 0;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || graph == null) return;
            float dt = Time.deltaTime;
            animT += dt;

            if (bubbleTimer > 0f)
            {
                bubbleTimer -= dt;
                if (bubbleTimer <= 0f) Bubble = null;
            }
            if (stuckChair != null)
            {
                stuckChairTimer -= dt;
                if (stuckChairTimer <= 0f) { Destroy(stuckChair); stuckChair = null; }
            }

            if (gm.State == GameState.Playing)
            {
                Perceive(dt);
                switch (CurrentMode)
                {
                    case Mode.Routine: UpdateRoutine(dt); break;
                    case Mode.Investigate:
                    case Mode.Summoned: UpdateInvestigate(dt); break;
                    case Mode.Reaction: UpdateReaction(dt); break;
                    case Mode.Catching:
                        catchTimer -= dt;
                        if (catchTimer <= 0f) ResumeRoutine();
                        break;
                }
            }
            Animate(dt);
        }

        void UpdateRoutine(float dt)
        {
            if (act == null)
            {
                NextActivity();
                if (act == null) return;
            }
            if (Watching) { Face(Player.transform.position, dt); return; }
            if (!acting)
            {
                if (FollowPath(dt)) BeginAction();
                return;
            }
            Face(act.look, dt);
            actTimer -= dt;
            if (actTimer <= 0f) NextActivity();
        }

        void BeginAction()
        {
            acting = true;
            actTimer = act.duration;
            if (!string.IsNullOrEmpty(act.line)) Say(act.line, Mathf.Min(act.duration, 4f) + 0.5f);
            var spot = PrankSpot.TryFire(act.node, act.action);
            if (spot != null) StartReaction(spot);
        }

        // ---------------- pranks ----------------

        static float ReactionTime(PrankReaction r)
        {
            switch (r)
            {
                case PrankReaction.HotShake: return 2.5f;
                case PrankReaction.StuckChair: return 4f;
                case PrankReaction.Slip: return 4f;
                default: return 5f;
            }
        }

        void StartReaction(PrankSpot spot)
        {
            CurrentMode = Mode.Reaction;
            reaction = spot.reaction;
            reactionTimer = ReactionTime(reaction);
            Say(spot.reactionLine, reactionTimer + 1f);
            Sfx.Prank();
            switch (reaction)
            {
                case PrankReaction.HotShake:
                    forced.Enqueue(CoachRoutine.PanicDrink());
                    break;
                case PrankReaction.StuckChair:
                    if (stuckChair != null) Destroy(stuckChair);
                    stuckChair = LevelBuilder.BuildChair(backSocket, Vector3.zero, new Color(0.25f, 0.35f, 0.75f), 1.1f, false);
                    stuckChair.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    stuckChairTimer = 40f;
                    break;
            }
            if (spot.consumeOnFire != null) spot.consumeOnFire.SetActive(false);
            GameManager.I.ApplyPrank(spot); // may end the game -> Breakdown
        }

        void UpdateReaction(float dt)
        {
            reactionTimer -= dt;
            if (reactionTimer > 0f) return;
            CurrentMode = Mode.Routine;
            NextActivity();
        }

        public void Breakdown()
        {
            CurrentMode = Mode.Breakdown;
            Suspicion = 0f;
            Say("Всё... С меня хватит! Ухожу преподавать шахматы!", 9999f);
        }

        // ---------------- investigating ----------------

        void OnNoise(Vector3 pos, float radius, NoiseKind kind)
        {
            var gm = GameManager.I;
            if (gm == null || gm.State != GameState.Playing || graph == null) return;
            if (CurrentMode != Mode.Routine && CurrentMode != Mode.Investigate) return;
            if (kind == NoiseKind.Footsteps && GameClock.I != null && GameClock.I.IsPassingTime && !Layout.InRoomA(pos))
                return; // the corridor is noisy between classes anyway
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            bool blocked = Physics.Linecast(eye, pos + Vector3.up * 0.5f, Layout.SightMask, QueryTriggerInteraction.Ignore);
            float effective = blocked ? radius * 0.5f : radius;
            if (Vector3.Distance(transform.position, pos) > effective) return;
            StartInvestigate(pos, kind == NoiseKind.Gadget ? "Что это там жужжит?!" : "Кто тут топает?!");
        }

        void StartInvestigate(Vector3 p, string line)
        {
            bool already = CurrentMode == Mode.Investigate;
            CurrentMode = Mode.Investigate;
            lookTimer = 4f;
            arrived = false;
            hurry = false;
            SetPath(graph.PathTo(transform.position, p));
            if (!already) Say(line, 2.5f);
        }

        /// <summary>Zoe's trick: the "principal" calls the coach to the lounge.</summary>
        public bool Summon()
        {
            if (CurrentMode == Mode.Reaction || CurrentMode == Mode.Catching || CurrentMode == Mode.Breakdown) return false;
            CurrentMode = Mode.Summoned;
            lookTimer = 8f;
            arrived = false;
            hurry = true;
            SetPath(graph.PathFrom(transform.position, "cE"));
            Say("Директор Крейн? Уже бегу!", 3f);
            return true;
        }

        void UpdateInvestigate(float dt)
        {
            if (Watching) { Face(Player.transform.position, dt); return; }
            if (!arrived)
            {
                if (FollowPath(dt))
                {
                    arrived = true;
                    Say(CurrentMode == Mode.Summoned ? "Директор? Эй! ...Меня что, разыграли?" : "Хм... Никого.", 3f);
                }
                return;
            }
            lookTimer -= dt;
            transform.Rotate(0f, Mathf.Sin(animT * 1.3f) * 70f * dt, 0f);
            if (lookTimer <= 0f) ResumeRoutine();
        }

        // ---------------- senses ----------------

        public bool CanSeePlayerNow() => CanSeePlayer(out _, out _);

        bool CanSeePlayer(out float dist, out float range)
        {
            var p = Player;
            dist = float.MaxValue;
            range = viewRange;
            if (p == null || p.Hidden || CurrentMode == Mode.Breakdown) return false;
            if (CurrentMode == Mode.Reaction && reaction == PrankReaction.Slip) return false; // lying on his back
            range = p.Crouching ? crouchViewRange : viewRange;
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 to = p.ChestPoint - eye;
            dist = to.magnitude;
            if (dist > range) return false;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            bool inCone = Vector3.Angle(transform.forward, flat) <= viewHalfAngle;
            if (!inCone && dist > closeSense) return false;
            return !Physics.Raycast(eye, to / dist, dist - 0.25f, Layout.SightMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>How suspicious it is that the player is here right now (0 = not at all).</summary>
        float SuspicionRate(PlayerController p)
        {
            var clock = GameClock.I;
            float r = 0f;
            if (p.InRoomA) r = Mathf.Max(r, 1.3f);
            if (clock != null && clock.IsClassTime && !p.InRoomB) r = Mathf.Max(r, p.HasHallPass ? 0.25f : 1.6f);
            if (p.Running && clock != null && !clock.IsClassTime) r = Mathf.Max(r, 0.45f);
            if (CurrentMode == Mode.Reaction) r *= 0.4f;
            return r;
        }

        void Perceive(float dt)
        {
            var p = Player;
            catchCooldown -= dt;
            SeesPlayer = false;
            if (p == null || CurrentMode == Mode.Breakdown || CurrentMode == Mode.Catching)
            {
                Suspicion = Mathf.Max(0f, Suspicion - 0.5f * dt);
                return;
            }
            bool sees = CanSeePlayer(out float dist, out float range);
            SeesPlayer = sees;
            float rate = sees ? SuspicionRate(p) : 0f;
            if (rate > 0f)
            {
                float closeness = Mathf.Clamp01(1.25f - dist / range);
                Suspicion = Mathf.Min(1f, Suspicion + rate * (0.35f + closeness) * dt);
                if (Suspicion > 0.3f && !shouted)
                {
                    shouted = true;
                    Say(p.InRoomA ? "Эй! Что ты делаешь в моём классе?!" : "Эй, ты! А ну стой!", 2f);
                }
            }
            else
            {
                Suspicion = Mathf.Max(0f, Suspicion - 0.25f * dt);
                if (Suspicion < 0.1f) shouted = false;
            }
            if (Suspicion >= 1f && catchCooldown <= 0f)
            {
                var clock = GameClock.I;
                string reason = p.InRoomA ? "Тренер поймал тебя в своём классе."
                    : clock != null && clock.IsClassTime ? "Прогуливаешь урок? Тренер отвёл тебя обратно в класс."
                    : "«Не бегать по коридору!» Тренер отвёл тебя в класс.";
                CatchPlayer(reason);
            }
        }

        /// <summary>Whistle, grab the player, report to GameManager.</summary>
        public void CatchPlayer(string reason)
        {
            if (CurrentMode == Mode.Breakdown) return;
            var p = Player;
            CurrentMode = Mode.Catching;
            catchTimer = 2.5f;
            catchCooldown = 6f;
            Suspicion = 0f;
            shouted = false;
            Sfx.Whistle();
            Say("*ФРРРИТ!* Попался, умник!", 2.5f);
            if (p != null)
            {
                Vector3 d = p.transform.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
            }
            GameManager.I?.PlayerCaught(reason);
        }

        // ---------------- movement & animation ----------------

        bool FollowPath(float dt)
        {
            if (pathIdx >= path.Count) return true;
            Vector3 target = path[pathIdx];
            target.y = transform.position.y;
            Vector3 to = target - transform.position;
            float dist = to.magnitude;
            float speed = hurry ? hurrySpeed : walkSpeed;
            if (stuckChair != null) speed *= 0.6f;
            if (dist <= speed * dt + 0.02f)
            {
                transform.position = target;
                pathIdx++;
                return pathIdx >= path.Count;
            }
            Vector3 dir = to / dist;
            transform.position += dir * speed * dt;
            Turn(dir, dt);
            moving = true;
            return false;
        }

        void Turn(Vector3 dir, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * dt);
        }

        void Face(Vector3 point, float dt) => Turn(point - transform.position, dt);

        public void Say(string text, float seconds)
        {
            Bubble = text;
            bubbleTimer = seconds;
        }

        void Animate(float dt)
        {
            if (visual == null) return;
            Vector3 pos = Vector3.zero, rot = Vector3.zero;
            float f = hurry ? 14f : 9f;
            if (moving)
            {
                pos.y = Mathf.Abs(Mathf.Sin(animT * f)) * 0.06f;
                rot.z = Mathf.Sin(animT * f) * 3f;
            }
            if (CurrentMode == Mode.Routine && acting && act != null)
            {
                if (act.action == CoachAction.Sit) pos.y = -0.35f;
                else if (act.action == CoachAction.AdmireMirror) rot.z = Mathf.Sin(animT * 3f) * 6f;
                else if (act.action == CoachAction.DrinkFountain || act.action == CoachAction.DrinkShake) rot.x = 20f;
            }
            if (CurrentMode == Mode.Reaction)
            {
                switch (reaction)
                {
                    case PrankReaction.BaldMirror: rot.z = Mathf.Sin(animT * 10f) * 8f; break;
                    case PrankReaction.HotShake: pos.y = Mathf.Abs(Mathf.Sin(animT * 18f)) * 0.3f; break;
                    case PrankReaction.StuckChair: rot.z = Mathf.Sin(animT * 6f) * 12f; break;
                    case PrankReaction.Slip: rot.x = -82f; pos.y = 0.25f; break;
                    case PrankReaction.DuckTrophy: pos.x = Mathf.Sin(animT * 45f) * 0.05f; break;
                }
            }
            if (CurrentMode == Mode.Catching) pos.y = Mathf.Abs(Mathf.Sin(animT * 12f)) * 0.1f;
            if (CurrentMode == Mode.Breakdown) { pos.y = -0.55f; rot.x = 12f; rot.z = Mathf.Sin(animT * 2f) * 4f; }
            float k = 1f - Mathf.Exp(-12f * dt);
            visual.localPosition = Vector3.Lerp(visual.localPosition, pos, k);
            visual.localRotation = Quaternion.Slerp(visual.localRotation, Quaternion.Euler(rot), k);
            moving = false;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 l = Quaternion.Euler(0f, -viewHalfAngle, 0f) * transform.forward * viewRange;
            Vector3 r = Quaternion.Euler(0f, viewHalfAngle, 0f) * transform.forward * viewRange;
            Gizmos.DrawLine(eye, eye + l);
            Gizmos.DrawLine(eye, eye + r);
        }
    }
}
