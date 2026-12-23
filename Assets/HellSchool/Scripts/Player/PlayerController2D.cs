using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Top-down player: WASD / arrows to walk, Shift to run, click or tap to walk to a point
    /// along an A* path. Keyboard input cancels the current path. C toggles crouching.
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
        GameManager2D subscribed;
        Rigidbody2D body;
        CharacterAnimator2D animator;
        Transform marker;
        Camera cam;

        Vector2 desiredVelocity;
        float noiseTimer;
        readonly List<Vector2> waypoints = new List<Vector2>();
        int waypointIndex;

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

            // Visual: a drawn schoolkid.
            animator = CharacterAnimator2D.Attach(gameObject, CharacterLook.Leo);
            animator.SetMotion(Vector2.zero, Vector2.down);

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
            if (subscribed != null) subscribed.PlayerCaught -= StandUp;
            if (marker != null) Destroy(marker.gameObject);
        }

        public void Init(LevelBuilder2D builder)
        {
            level = builder;
            marker.SetParent(builder.transform, true);

            hiding = gameObject.AddComponent<PlayerHiding>();
            hiding.Init(this, builder);
            items = gameObject.AddComponent<PlayerItems>();
            items.Init(this, builder);
            gameObject.AddComponent<PlayerInteraction>().Init(hiding, items, builder);

            subscribed = GameManager2D.Instance;
            if (subscribed != null) subscribed.PlayerCaught += StandUp;
        }

        public void ToggleCrouch()
        {
            var gm = GameManager2D.Instance;
            if (gm != null && gm.InputBlocked) return;
            IsCrouching = !IsCrouching;
        }

        void StandUp() => IsCrouching = false;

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
            if (cam == null) cam = Camera.main;

            var gm = GameManager2D.Instance;
            if (gm != null && gm.InputBlocked)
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

            // Running makes noise that teachers can hear.
            if (IsRunning && IsMoving)
            {
                noiseTimer -= Time.deltaTime;
                if (noiseTimer <= 0f)
                {
                    noiseTimer = NoiseInterval;
                    NoiseSystem2D.Emit(body.position, NoiseRadius);
                }
            }
            else
            {
                noiseTimer = 0f;
            }

            CheckZones();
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
            body.linearVelocity = Vector2.zero;
        }

        void FixedUpdate()
        {
            body.linearVelocity = desiredVelocity;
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

        // ---------------------------------------------------------------- checkpoints and exit

        void CheckZones()
        {
            var gm = GameManager2D.Instance;
            if (gm == null) return;
            var cell = level.WorldToCell(body.position);

            if (level.IsExit(cell))
            {
                gm.Win();
                desiredVelocity = Vector2.zero;
                body.linearVelocity = Vector2.zero;
                CancelPath();
            }
            else if (level.TryGetCheckpoint(cell, out int order, out Vector2 checkpoint))
            {
                gm.SetCheckpoint(order, checkpoint);
            }
        }
    }
}
