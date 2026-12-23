using System;
using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Part B of the teacher: traits, distractions, traps, the desk, speech bubbles and habituation.
    /// </summary>
    public partial class TeacherAI
    {
        const float BubbleSeconds = 1.5f;
        const float BubbleHeight = 1.75f;
        const float WhistleRange = 15f;
        const float WhistleCooldown = 6f;
        const float RadioCooldown = 8f;
        /// <summary>Suspicion from noises and traps alone never starts a chase.</summary>
        const float MaxHeardSuspicion = 0.95f;
        /// <summary>Each repeat of a trick on the same teacher lasts 30% less.</summary>
        const float HabituationFactor = 0.7f;
        /// <summary>The third repeat (fourth time) is ignored.</summary>
        const int IgnoredRepeat = 3;

        /// <summary>How often each trick was used on this teacher. Lives as long as the level:
        /// a catch does not clear it, a restart creates new teachers.</summary>
        readonly Dictionary<TrickKind, int> trickCounts = new Dictionary<TrickKind, int>();

        // distraction
        Vector2Int distractCell;
        Vector2? distractFocus;
        float distractTimer;
        float distractLength;
        bool distractArrived;
        bool distractTimed;
        Func<TeacherAI, bool> distractOnArrive;

        // taking away a trap
        Vector2Int confiscateCell;
        Func<bool> confiscateStillThere;
        Action confiscateTake;

        // trap, leaving, desk
        float stunTimer;
        bool stuckOnChair;
        bool wasChasing;
        float goneTimer;
        float sitTimer;
        float sitLeft;
        bool seated;
        /// <summary>Soaked and walking out: nothing else matters.</summary>
        bool leaving;

        float glanceTimer;
        float glanceAngle;
        float whistleAt;
        float radioAt;

        // visuals
        MeshRenderer coneRenderer;
        bool fallen;
        bool shown = true;
        TextMesh bubbleText;
        Transform bubbleBack;
        Sprite bubbleSprite;
        float bubbleUntil;

        // ---------------------------------------------------------------- traits

        public bool Has(TeacherTrait trait) => config != null && (config.traits & trait) != 0;

        float WalkSpeed => Has(TeacherTrait.Strict) ? config.walkSpeed * 0.8f : config.walkSpeed;
        /// <summary>Speed towards something suspicious; a strict teacher never hurries.</summary>
        float HurrySpeed => Has(TeacherTrait.Strict) ? WalkSpeed : WalkSpeed * InvestigateSpeedFactor;
        float ChaseSpeed => Has(TeacherTrait.Strict) ? WalkSpeed * 1.2f : config.chaseSpeed;

        float VisionAngle => Has(TeacherTrait.ReadsOnTheGo) && velocity.sqrMagnitude > 0.01f
            ? config.walkingVisionAngle : config.visionAngle;

        bool Leashed => Has(TeacherTrait.Leashed);
        Vector2 Post => level.CellToWorld(config.spawnCell);
        bool OutOfLeash(Vector2 point) => Leashed && (point - Post).magnitude > config.leashRadius;
        bool AtLeashEnd(Vector2 pos) => (pos - Post).magnitude >= config.leashRadius - 1.5f;

        /// <summary>The cell itself, or for the guard the closest one he may go to.</summary>
        Vector2Int ClampToLeash(Vector2Int cell)
        {
            Vector2 target = level.CellToWorld(cell);
            if (!OutOfLeash(target)) return cell;
            Vector2 clamped = Post + Vector2.ClampMagnitude(target - Post, config.leashRadius - 0.5f);
            var walkable = level.NearestWalkable(level.WorldToCell(clamped));
            return walkable ?? config.spawnCell;
        }

        /// <summary>Whether the teacher would go to this cell (the guard: only near the post).</summary>
        public bool CanReach(Vector2Int cell) => !OutOfLeash(level.CellToWorld(cell));

        // ---------------------------------------------------------------- state queries

        /// <summary>Not chasing, not pulling someone out of a locker, not lying on the floor or away.</summary>
        public bool CanBeDistracted =>
            !leaving && CurrentState != State.Chase && CurrentState != State.Stunned && CurrentState != State.Gone &&
            !(CurrentState == State.Inspect && inspectCertain);

        public bool CanBeTrapped => !leaving && CurrentState != State.Stunned && CurrentState != State.Gone;
        /// <summary>Sitting on the desk chair right now.</summary>
        public bool IsSeated => seated;
        /// <summary>On the way to a distraction: a trap now is a combo.</summary>
        public bool WalkingToDistraction => CurrentState == State.Distracted && !distractArrived;

        bool IsBlind => leaving || CurrentState == State.Gone || (CurrentState == State.Stunned && !stuckOnChair);

        // ---------------------------------------------------------------- habituation

        /// <summary>
        /// Counts one more use of a trick and returns how strongly it still works: 1, 0.7, 0.49,
        /// then 0 (the teacher says «Уже не смешно» and ignores it).
        /// </summary>
        float Habituate(TrickKind kind)
        {
            trickCounts.TryGetValue(kind, out int used);
            trickCounts[kind] = used + 1;
            if (used >= IgnoredRepeat)
            {
                Say("Уже не смешно");
                return 0f;
            }
            return Mathf.Pow(HabituationFactor, used);
        }

        float DurationMultiplier(TrickKind kind)
        {
            bool mess = kind == TrickKind.Water || kind == TrickKind.Tray;
            if (mess && Has(TeacherTrait.Messy)) return 2f;
            if (kind == TrickKind.ChattyStudent && Has(TeacherTrait.LongTalker)) return 2f;
            return 1f;
        }

        // ---------------------------------------------------------------- distractions

        /// <summary>
        /// Something draws the teacher away: walk to <paramref name="cell"/> (unless <paramref name="stay"/>)
        /// and spend <paramref name="seconds"/> there, then return to the route.
        /// </summary>
        /// <param name="onArrive">Called on arrival; false = nothing left to see, look only briefly.</param>
        /// <param name="timed">The time runs from now, not from the arrival (fire alarm).</param>
        /// <returns>Seconds the teacher will be busy; 0 = ignored; -1 = too busy to notice.</returns>
        public float Distract(TrickKind kind, Vector2Int cell, float seconds, string bubble, bool stay = false,
            Vector2? focus = null, Func<TeacherAI, bool> onArrive = null, bool timed = false)
        {
            if (!CanBeDistracted) return -1f;

            bool toy = kind == TrickKind.Ball || kind == TrickKind.Coin || kind == TrickKind.Phone;
            if (toy && Has(TeacherTrait.Strict))
            {
                LookAt(level.CellToWorld(cell));
                Suspicion = Mathf.Min(MaxHeardSuspicion, Suspicion + 0.3f);
                Say("Хм. Детские шалости.");
                return 0f;
            }

            var walkable = level.NearestWalkable(stay ? level.WorldToCell(body.position) : cell);
            if (!walkable.HasValue) return -1f;

            // counted only now: the distraction really takes effect
            float factor = Habituate(kind);
            if (factor <= 0f) return 0f;
            seconds *= factor * DurationMultiplier(kind);

            LeaveChair();
            ClearPath();
            glanceTimer = 0f;
            CurrentState = State.Distracted;
            distractCell = ClampToLeash(walkable.Value);
            distractFocus = focus;
            distractTimer = distractLength = seconds;
            distractArrived = stay;
            distractTimed = timed;
            distractOnArrive = onArrive;
            Say(bubble);
            return seconds;
        }

        void UpdateDistracted(float dt)
        {
            if (distractTimed)
            {
                distractTimer -= dt;
                if (distractTimer <= 0f) { BeginReturn(); return; }
            }

            if (!distractArrived)
            {
                bool reachable = hasPath || StartPathTo(distractCell);
                if (reachable && !Follow(HurrySpeed)) return;
                distractArrived = true;
                var arrive = distractOnArrive;
                distractOnArrive = null;
                if (arrive != null && !arrive(this)) distractTimer = distractLength = Mathf.Min(distractTimer, 2f);
                lookBase = facingAngle;
                // the callback may have sent the teacher away (soaked)
                return;
            }

            if (distractFocus.HasValue)
            {
                Vector2 to = distractFocus.Value - body.position;
                if (to.sqrMagnitude > 0.0001f) desiredAngle = AngleOf(to);
            }
            else
            {
                desiredAngle = lookBase + Mathf.Sin((distractLength - distractTimer) * 2.5f) * 80f;
            }

            if (!distractTimed)
            {
                distractTimer -= dt;
                if (distractTimer <= 0f) BeginReturn();
            }
        }

        void LookAt(Vector2 point)
        {
            Vector2 to = point - body.position;
            if (to.sqrMagnitude < 0.0001f) return;
            glanceAngle = AngleOf(to);
            glanceTimer = 1.5f;
        }

        // ---------------------------------------------------------------- traps

        /// <summary>The teacher stepped into a trap (or sat on a glued chair). False = saw through it.</summary>
        public bool SpringTrap(TrickKind kind)
        {
            if (!CanBeTrapped) return false;
            float factor = Habituate(kind);
            if (factor <= 0f) return false;

            if (WalkingToDistraction && gm != null) gm.AddCombo();
            float shorter = Has(TeacherTrait.Strict) ? 0.5f : 1f;

            if (kind == TrickKind.Bucket)
            {
                Leave(15f * factor * shorter);
                return true;
            }

            float seconds = kind == TrickKind.Glue ? 12f
                : kind == TrickKind.Puddle && Has(TeacherTrait.Messy) ? 9f : 6f;

            wasChasing = CurrentState == State.Chase;
            if (wasChasing) Suspicion = 0.5f;
            chased = null;
            stuckOnChair = kind == TrickKind.Glue;
            CurrentState = State.Stunned;
            stunTimer = seconds * factor * shorter;
            velocity = Vector2.zero;
            glanceTimer = 0f;
            inspected = null;
            inspectCertain = false;
            ClearPath();

            if (stuckOnChair)
            {
                Say("Я приклеилась!");
            }
            else
            {
                Say("Ай!");
                LeaveChair();
                SetFallen(true);
            }
            return true;
        }

        // Lying or stuck: no movement, no turning, no chase. The glued one still sees ahead.
        void UpdateStunned(float dt, Vector2 pos)
        {
            velocity = Vector2.zero;
            foreach (var player in PlayerController2D.All)
            {
                bool sees = !gm.SuspicionGrace && CanSeePlayer(pos, player);
                float value = suspicions[player.Slot];
                suspicions[player.Slot] = sees ? Mathf.Min(MaxHeardSuspicion, value + dt / 1.5f) : Mathf.Max(0f, value - SuspicionDecay * dt);
            }

            stunTimer -= dt;
            if (stunTimer <= 0f)
            {
                SetFallen(false);
                LeaveChair();
                stuckOnChair = false;
                if (wasChasing) BeginInvestigate(level.WorldToCell(lastSeen));
                else BeginReturn();
            }
            ApplyVisuals();
        }

        void SetFallen(bool value)
        {
            fallen = value;
            var sprite = transform.Find("Body");
            if (sprite != null) sprite.localRotation = Quaternion.Euler(0f, 0f, fallen ? 90f : 0f);
        }

        // Soaked: walks to the teachers' room and is out of the level for a while.
        void Leave(float seconds)
        {
            LeaveChair();
            ClearPath();
            Suspicion = 0f;
            inspected = null;
            inspectCertain = false;
            goneTimer = seconds;
            var room = level.NearestWalkable(new Vector2Int(58, 30));
            CurrentState = State.Distracted;
            distractCell = room ?? config.spawnCell;
            distractFocus = null;
            distractTimer = distractLength = 1f;
            distractArrived = false;
            distractTimed = false;
            distractOnArrive = teacher =>
            {
                teacher.leaving = false;
                CurrentState = State.Gone;
                SetShown(false);
                return true;
            };
            leaving = true;
            Say("Я весь мокрый!");
        }

        void UpdateGone(float dt)
        {
            velocity = Vector2.zero;
            Suspicion = 0f;
            goneTimer -= dt;
            if (goneTimer > 0f) return;
            SetShown(true);
            BeginReturn();
            ApplyVisuals();
        }

        void SetShown(bool value)
        {
            shown = value;
            var sprite = transform.Find("Body");
            if (sprite != null) sprite.GetComponent<SpriteRenderer>().enabled = shown;
            var shadow = transform.Find("Shadow");
            if (shadow != null) shadow.gameObject.SetActive(shown);
            if (coneRenderer != null) coneRenderer.enabled = shown;
            if (shown) return;
            if (markerText != null) markerText.text = "";
            if (barBackground != null) barBackground.SetActive(false);
            if (barFill != null) barFill.gameObject.SetActive(false);
            HideBubble();
        }

        /// <summary>This teacher saw a trap being set: will walk around it and gets more suspicious.</summary>
        public void NoticeTrap()
        {
            Suspicion = Mathf.Min(MaxHeardSuspicion, Suspicion + 0.5f);
            Say("Я всё видел" + (Has(TeacherTrait.PhoneInRoom) || Has(TeacherTrait.Strict) ? "а!" : "!"));
            // re-path around the trap; an inspection keeps its path (it cannot rebuild it)
            if (CurrentState != State.Chase && CurrentState != State.Inspect) ClearPath();
        }

        // ---------------------------------------------------------------- confiscating a trap

        /// <summary>On the route, at the post or at the desk: may go and take a trap away.</summary>
        public bool IsFreeToConfiscate =>
            !leaving && (CurrentState == State.Patrol || CurrentState == State.Post ||
                         CurrentState == State.Return || CurrentState == State.Sit);

        public bool IsConfiscating(Vector2Int cell) => CurrentState == State.Confiscate && confiscateCell == cell;

        /// <summary>Walk to a noticed trap and take it away. False when there is no way there.</summary>
        /// <param name="stillThere">False once the trap is gone by other means.</param>
        /// <param name="take">Removes the trap.</param>
        public bool Confiscate(Vector2Int cell, Func<bool> stillThere, Action take)
        {
            if (!CanReach(cell) || !StartPathTo(cell)) return false;
            LeaveChair();
            CurrentState = State.Confiscate;
            confiscateCell = cell;
            confiscateStillThere = stillThere;
            confiscateTake = take;
            return true;
        }

        void UpdateConfiscate()
        {
            if (confiscateStillThere == null || !confiscateStillThere()) { BeginReturn(); return; }
            if (!hasPath && !StartPathTo(confiscateCell)) { BeginReturn(); return; }
            if (!Follow(WalkSpeed)) return;
            Say(TrickSystem.ConfiscateLine);
            confiscateTake();
            BeginReturn();
        }

        bool Avoids(Vector2Int cell) => TrickSystem.Instance != null && TrickSystem.Instance.IsAvoided(this, cell);
        bool KnowsTraps => TrickSystem.Instance != null && TrickSystem.Instance.KnowsAny(this);

        Vector2Int SafeCell(Vector2Int goal)
        {
            if (!Avoids(goal)) return goal;
            foreach (var step in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                if (level.IsWalkable(goal + step) && !Avoids(goal + step)) return goal + step;
            return goal;
        }

        // ---------------------------------------------------------------- the desk

        // Post teachers with a desk sit down now and then. True while heading there.
        bool UpdateSitSchedule(float dt)
        {
            if (config.sitEvery <= 0f) return false;
            sitTimer -= dt;
            if (sitTimer > 0f) return false;
            sitTimer = config.sitEvery;
            if (Avoids(config.sitCell) || !StartPathTo(config.sitCell)) return false;
            CurrentState = State.Sit;
            sitLeft = config.sitSeconds;
            return true;
        }

        void UpdateSit(float dt)
        {
            if (!seated)
            {
                // a cleared path is not an arrival: find the way to the chair again, or give up
                if (!hasPath && (level.CellToWorld(config.sitCell) - body.position).sqrMagnitude > 0.09f &&
                    (Avoids(config.sitCell) || !StartPathTo(config.sitCell)))
                {
                    BeginReturn();
                    return;
                }
                if (hasPath && !Follow(WalkSpeed)) return;
                seated = true;
                animator.SetSitting(true);
                return;
            }

            if (config.sitFacing.sqrMagnitude > 0.0001f) desiredAngle = AngleOf(config.sitFacing);
            sitLeft -= dt;
            if (sitLeft > 0f) return;
            LeaveChair();
            BeginReturn();
        }

        void LeaveChair()
        {
            if (!seated) return;
            seated = false;
            animator.SetSitting(false);
        }

        // ---------------------------------------------------------------- whistle and radio

        void BlowWhistle(Vector2Int cell)
        {
            if (Time.time < whistleAt) return;
            TeacherAI nearest = null;
            float best = WhistleRange;
            foreach (var other in Teachers)
            {
                if (other == this || !other.CanBeDistracted) continue;
                float d = Vector2.Distance(other.Position, Position);
                if (d <= best) { best = d; nearest = other; }
            }
            whistleAt = Time.time + WhistleCooldown;
            Say("ФЬЮ-ИТЬ!");
            if (nearest != null) nearest.Investigate(cell);
        }

        void Radio(Vector2 playerPos)
        {
            if (!Has(TeacherTrait.Strict) || Time.time < radioAt) return;
            radioAt = Time.time + RadioCooldown;
            Say("Всем постам: он здесь!");
            var cell = level.WorldToCell(playerPos);
            foreach (var other in Teachers)
                if (other != this) other.Investigate(cell);
        }

        // ---------------------------------------------------------------- reset

        void ResetTrickState()
        {
            LeaveChair();
            SetFallen(false);
            SetShown(true);
            stuckOnChair = false;
            leaving = false;
            wasChasing = false;
            stunTimer = 0f;
            goneTimer = 0f;
            glanceTimer = 0f;
            distractOnArrive = null;
            confiscateStillThere = null;
            confiscateTake = null;
            sitTimer = config.sitEvery;
            whistleAt = 0f;
            radioAt = 0f;
            HideBubble();
        }

        // ---------------------------------------------------------------- speech bubble

        /// <summary>A short remark above the head, on both screens of a network game.</summary>
        public void Say(string text)
        {
            NetSession.SendTeacherLine(this, text);
            ShowBubble(text);
        }

        public void ShowBubble(string text)
        {
            if (bubbleText == null || string.IsNullOrEmpty(text)) return;
            bubbleText.text = text;
            bubbleBack.localScale = new Vector3(text.Length * 0.17f + 0.3f, 0.42f, 1f);
            bubbleText.gameObject.SetActive(true);
            bubbleBack.gameObject.SetActive(true);
            bubbleUntil = Time.time + BubbleSeconds;
        }

        void BuildBubble(Font font)
        {
            var back = new GameObject("BubbleBack");
            back.transform.SetParent(transform, false);
            back.transform.localPosition = new Vector3(0f, BubbleHeight, 0f);
            bubbleBack = back.transform;
            var sr = back.AddComponent<SpriteRenderer>();
            bubbleSprite = ProceduralSprites.Make(4, (x, y) => new Color32(255, 255, 255, 255));
            sr.sprite = bubbleSprite;
            sr.color = new Color(1f, 1f, 1f, 0.92f);
            sr.sortingOrder = SortingOrders.Bubble;

            var go = new GameObject("BubbleText");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, BubbleHeight, 0f);
            bubbleText = go.AddComponent<TextMesh>();
            bubbleText.font = font;
            bubbleText.fontSize = 64;
            bubbleText.characterSize = 0.045f;
            bubbleText.fontStyle = FontStyle.Bold;
            bubbleText.anchor = TextAnchor.MiddleCenter;
            bubbleText.alignment = TextAlignment.Center;
            bubbleText.color = new Color(0.12f, 0.08f, 0.18f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = SortingOrders.Bubble + 1;
            HideBubble();
        }

        void UpdateBubble()
        {
            if (bubbleText != null && bubbleText.gameObject.activeSelf && Time.time >= bubbleUntil) HideBubble();
        }

        void HideBubble()
        {
            if (bubbleText == null) return;
            bubbleText.gameObject.SetActive(false);
            bubbleBack.gameObject.SetActive(false);
        }
    }
}
