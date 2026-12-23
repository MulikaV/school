using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Top-down player: WASD / arrows to walk, Shift to run, click or tap to walk to a point
    /// along an A* path. Keyboard input cancels the current path. C toggles crouching.
    ///
    /// In a network game there are two of them on every device: the local one reads the controls, the remote
    /// one repeats what the partner's device reports (<see cref="ApplyRemote"/>). Each device decides where
    /// its own player stands; the host decides about catches, items and the box.
    /// </summary>
    public class PlayerController2D : MonoBehaviour
    {
        public const float WalkSpeed = 4f;
        public const float RunSpeed = 6.5f;
        const float NoiseRadius = 4f;
        const float NoiseInterval = 0.4f;
        const float Radius = 0.35f;
        const float WaypointReachDistance = 0.12f;
        const float CrouchSpeedFactor = 0.5f;
        const float BoxSpeedFactor = 0.4f;
        const float RemoteCatchUp = 14f;
        const float RemoteSnapDistance = 3f;

        static readonly List<PlayerController2D> Players = new List<PlayerController2D>();
        /// <summary>Players of the running level: one, or two in a network game.</summary>
        public static IReadOnlyList<PlayerController2D> All => Players;
        /// <summary>The player of this device.</summary>
        public static PlayerController2D Local { get; private set; }

        public static PlayerController2D BySlot(int slot)
        {
            foreach (var p in Players)
                if (p.Slot == slot) return p;
            return null;
        }

        /// <summary>0 = the host or the only player, 1 = the client.</summary>
        public int Slot { get; private set; }
        public Hero Hero { get; private set; }
        public bool IsLocal { get; private set; }
        /// <summary>Caught and waiting in a classroom for the partner.</summary>
        public bool IsDetained { get; private set; }
        /// <summary>Level time when the detention ends by itself.</summary>
        public float DetainedUntil { get; private set; }
        /// <summary>Until this level time teachers do not get suspicious of this player (just freed).</summary>
        public float SafeUntil { get; set; }
        /// <summary>Grows with every teleport by the host, so late position messages are recognised.</summary>
        public byte Epoch { get; private set; }
        public PlayerHiding Hiding => hiding;
        public PlayerItems Items => items;
        public PlayerInteraction Interaction { get; private set; }
        public Vector2 Velocity => IsLocal ? body.linearVelocity : remoteVelocity;

        /// <summary>True while the player moves faster (Shift); running makes noise.</summary>
        public bool IsRunning { get; private set; }
        public bool IsMoving { get; private set; }
        /// <summary>Toggled by C or the HUD button: half speed, no running.</summary>
        public bool IsCrouching { get; private set; }
        /// <summary>True inside a locker or stall (set by <see cref="PlayerHiding"/>): no movement, not seen.</summary>
        public bool IsHidden { get; set; }
        /// <summary>Current world position (interpolated).</summary>
        public Vector2 Position => transform.position;
        public Vector2 Facing { get; private set; } = Vector2.right;

        LevelBuilder2D level;
        PlayerHiding hiding;
        PlayerItems items;
        Vector2 remotePosition;
        Vector2 remoteVelocity;
        Rigidbody2D body;
        CharacterAnimator2D animator;
        Transform marker;
        Camera cam;

        Vector2 desiredVelocity;
        float noiseTimer;
        readonly List<Vector2> waypoints = new List<Vector2>();
        int waypointIndex;

        void OnEnable() => Players.Add(this);

        void OnDisable()
        {
            Players.Remove(this);
            if (Local == this) Local = null;
        }

        void Awake()
        {
            body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.linearDamping = 0f;

            var circle = gameObject.AddComponent<CircleCollider2D>();
            circle.radius = Radius;

            // Marker showing where the player tapped.
            var markerGo = new GameObject("TapMarker");
            var msr = markerGo.AddComponent<SpriteRenderer>();
            msr.sprite = ProceduralSprites.Ring(32, new Color32(255, 255, 255, 220));
            msr.sortingOrder = SortingOrders.TapMarker;
            markerGo.transform.localScale = Vector3.one * 0.6f;
            markerGo.SetActive(false);
            marker = markerGo.transform;
        }

        void OnDestroy()
        {
            if (marker != null) Destroy(marker.gameObject);
        }

        public void Init(LevelBuilder2D builder, int slot, bool local)
        {
            level = builder;
            Slot = slot;
            Hero = GameFlow.HeroOf(slot);
            IsLocal = local;
            if (local) Local = this;
            else body.simulated = false; // moved by messages; two players never push each other
            remotePosition = transform.position;
            marker.SetParent(builder.transform, true);

            // Visual: a drawn schoolkid.
            animator = CharacterAnimator2D.Attach(gameObject, Hero == Hero.Leo ? CharacterLook.Leo : CharacterLook.Zoe);
            animator.SetMotion(Vector2.zero, Vector2.down);

            hiding = gameObject.AddComponent<PlayerHiding>();
            hiding.Init(this, builder);
            items = gameObject.AddComponent<PlayerItems>();
            items.Init(this, builder);
            Interaction = gameObject.AddComponent<PlayerInteraction>();
            Interaction.Init(this, builder);
        }

        public void ToggleCrouch()
        {
            var gm = GameManager2D.Instance;
            if (IsDetained || (gm != null && gm.InputBlocked)) return;
            IsCrouching = !IsCrouching;
        }

        /// <summary>Stops walking and forgets the tap-to-move path.</summary>
        public void Halt()
        {
            CancelPath();
            desiredVelocity = Vector2.zero;
            IsMoving = false;
            IsRunning = false;
            body.linearVelocity = Vector2.zero;
        }

        void Update()
        {
            if (level == null) return;
            if (!IsLocal)
            {
                UpdateRemote();
                return;
            }
            if (cam == null) cam = Camera.main;

            var gm = GameManager2D.Instance;
            if (IsDetained || (gm != null && gm.InputBlocked))
            {
                desiredVelocity = Vector2.zero;
                IsMoving = false;
                IsRunning = false;
                animator.SetMotion(Vector2.zero, Facing);
                return;
            }

            if (GameInput.Crouch) ToggleCrouch();
            if (IsHidden)
            {
                Halt();
                animator.SetMotion(Vector2.zero, Facing);
                return;
            }

            // While an item is armed, presses on the map aim it instead of walking.
            bool armed = items.IsArmed;
            if (armed) items.HandlePointer();

            Vector2 keys = GameInput.Move;
            bool boxed = hiding.WearingBox;
            IsRunning = GameInput.Run && !IsCrouching && !boxed;
            float speed = IsRunning ? RunSpeed : WalkSpeed;
            if (boxed) speed = WalkSpeed * BoxSpeedFactor;
            else if (IsCrouching) speed = WalkSpeed * CrouchSpeedFactor;

            if (keys.sqrMagnitude > 0.01f)
            {
                CancelPath();
                desiredVelocity = keys * speed;
            }
            else
            {
                if (!armed && GameInput.PointerDown && !Hud2D.IsOverUi(GameInput.PointerScreenPosition)) TryStartPath(GameInput.PointerScreenPosition);
                desiredVelocity = FollowPath(speed);
            }

            IsMoving = desiredVelocity.sqrMagnitude > 0.01f;
            if (IsMoving)
            {
                Facing = desiredVelocity.normalized;
            }
            // actual velocity: no walking on the spot when pushing against a wall
            animator.SetMotion(body.linearVelocity, IsMoving ? Facing : Vector2.zero);

            MakeRunningNoise();
        }

        // Running makes noise that teachers can hear; on the client there is nobody to hear it.
        void MakeRunningNoise()
        {
            if (IsRunning && IsMoving)
            {
                noiseTimer -= Time.deltaTime;
                if (noiseTimer <= 0f)
                {
                    noiseTimer = NoiseInterval;
                    if (!NetSession.IsClient) NoiseSystem2D.Emit(Position, NoiseRadius);
                }
            }
            else
            {
                noiseTimer = 0f;
            }
        }

        // ---------------------------------------------------------------- caught and freed

        /// <summary>Back to a place on the map: out of hiding, on their feet, free.</summary>
        public void Respawn(Vector2 position)
        {
            Epoch++;
            IsDetained = false;
            PutAt(position);
        }

        /// <summary>Caught while the partner is still free: sits in a classroom.</summary>
        public void Detain(Vector2 position, float until)
        {
            Epoch++;
            PutAt(position);
            IsDetained = true;
            DetainedUntil = until;
            animator.SetSitting(true);
        }

        public void Release()
        {
            IsDetained = false;
            animator.SetSitting(false);
        }

        void PutAt(Vector2 position)
        {
            IsCrouching = false;
            hiding.ResetForCatch();
            items.CancelArm();
            Interaction.CancelRescue();
            animator.SetSitting(false);
            TeleportTo(position);
        }

        /// <summary>Instantly moves the player (respawn after a catch) and cancels movement and path.</summary>
        public void TeleportTo(Vector2 position)
        {
            CancelPath();
            desiredVelocity = Vector2.zero;
            IsMoving = false;
            IsRunning = false;
            body.position = position;
            transform.position = position;
            if (!IsLocal)
            {
                remotePosition = position;
                remoteVelocity = Vector2.zero;
                return;
            }
            body.linearVelocity = Vector2.zero;
            var follow = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
            if (follow != null) follow.SnapNext();
        }

        // ---------------------------------------------------------------- network

        /// <summary>What this device tells the other one about its own player.</summary>
        public PlayerNetState CaptureOwn() => new PlayerNetState
        {
            Position = IsLocal ? Position : remotePosition,
            Velocity = Velocity,
            Facing = Facing,
            Moving = IsMoving,
            Running = IsRunning,
            Crouching = IsCrouching,
            Detained = IsDetained,
            Boxed = hiding.WearingBox,
            SpotId = hiding.Spot != null ? hiding.Spot.NetId : 0,
            Epoch = Epoch,
            DetainedUntil = DetainedUntil,
            Item0 = items.NetSlot(0),
            Item1 = items.NetSlot(1),
        };

        /// <summary>The partner's own report about where they are and what they do.</summary>
        public void ApplyRemote(PlayerNetState s)
        {
            remotePosition = s.Position;
            remoteVelocity = s.Velocity;
            if (s.Facing.sqrMagnitude > 0.01f) Facing = s.Facing;
            IsMoving = s.Moving;
            IsRunning = s.Running && s.Moving;
            IsCrouching = s.Crouching;
            hiding.SetRemoteSpot(Interactable.ById(s.SpotId) as HideSpot);
            if ((remotePosition - Position).sqrMagnitude > RemoteSnapDistance * RemoteSnapDistance) transform.position = remotePosition;
        }

        /// <summary>On the client: what the host decided about this player (either of the two).</summary>
        public void ApplyHostDecisions(PlayerNetState s)
        {
            if (s.Epoch != Epoch)
            {
                Epoch = s.Epoch;
                PutAt(s.Position);
            }
            if (s.Detained != IsDetained)
            {
                IsDetained = s.Detained;
                if (IsDetained) Halt();
                animator.SetSitting(IsDetained);
            }
            DetainedUntil = s.DetainedUntil;
            hiding.SetBoxFromHost(s.Boxed);
            items.SetFromNet(s.Item0, s.Item1);
        }

        void UpdateRemote()
        {
            var gm = GameManager2D.Instance;
            bool stopped = IsDetained || (gm != null && gm.WorldStopped);
            transform.position = Vector2.Lerp(transform.position, remotePosition, 1f - Mathf.Exp(-RemoteCatchUp * Time.deltaTime));
            animator.SetMotion(stopped ? Vector2.zero : remoteVelocity, Facing);
            if (!stopped) MakeRunningNoise();
        }

        void FixedUpdate()
        {
            if (IsLocal) body.linearVelocity = desiredVelocity;
        }

        // ---------------------------------------------------------------- click / tap to move

        void TryStartPath(Vector2 screenPos)
        {
            if (cam == null) return;
            Vector3 w = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -cam.transform.position.z));
            var goalCell = level.NearestWalkable(level.WorldToCell(new Vector2(w.x, w.y)));
            if (!goalCell.HasValue) return;

            var startCell = level.WorldToCell(body.position);
            var path = GridPathfinder.FindPath(startCell, goalCell.Value, level.IsWalkable);
            if (path == null) return;

            waypoints.Clear();
            for (int i = 0; i < path.Count; i++)
            {
                // The first cell is where we already are; skip it unless it is the only one.
                if (i == 0 && path.Count > 1) continue;
                waypoints.Add(level.CellToWorld(path[i]));
            }
            waypointIndex = 0;

            marker.position = level.CellToWorld(goalCell.Value);
            marker.gameObject.SetActive(true);
        }

        Vector2 FollowPath(float speed)
        {
            if (waypointIndex >= waypoints.Count)
            {
                CancelPath();
                return Vector2.zero;
            }

            Vector2 pos = body.position;
            // Reach threshold grows with speed so a fast step cannot overshoot and orbit the point.
            float reach = Mathf.Max(WaypointReachDistance, speed * Mathf.Max(Time.fixedDeltaTime, Time.deltaTime));
            while (waypointIndex < waypoints.Count && (waypoints[waypointIndex] - pos).magnitude <= reach)
                waypointIndex++;

            if (waypointIndex >= waypoints.Count)
            {
                CancelPath();
                return Vector2.zero;
            }
            return (waypoints[waypointIndex] - pos).normalized * speed;
        }

        void CancelPath()
        {
            waypoints.Clear();
            waypointIndex = 0;
            if (marker != null) marker.gameObject.SetActive(false);
        }
    }
}
