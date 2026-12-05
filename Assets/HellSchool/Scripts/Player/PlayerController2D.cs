using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Top-down player: WASD / arrows to walk, Shift to run, click or tap to walk to a point
    /// along an A* path. Keyboard input cancels the current path.
    /// </summary>
    public class PlayerController2D : MonoBehaviour
    {
        public const float WalkSpeed = 4f;
        public const float RunSpeed = 6.5f;
        const float NoiseRadius = 4f;
        const float NoiseInterval = 0.4f;
        const float Radius = 0.35f;
        const float WaypointReachDistance = 0.12f;

        /// <summary>True while the player moves faster (Shift); running makes noise.</summary>
        public bool IsRunning { get; private set; }
        public bool IsMoving { get; private set; }
        /// <summary>True while hiding (lockers come in stage 3); teachers cannot see a hidden player.</summary>
        public bool IsHidden { get; set; }
        /// <summary>Current world position (interpolated).</summary>
        public Vector2 Position => transform.position;
        public Vector2 Facing { get; private set; } = Vector2.right;

        LevelBuilder2D level;
        Rigidbody2D body;
        Transform visual;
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

            // Visual: generated circle with a nose, rotated towards the facing direction.
            var visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(transform, false);
            var sr = visualGo.AddComponent<SpriteRenderer>();
            sr.sprite = ProceduralSprites.CircleWithNose(32,
                new Color32(255, 140, 66, 255), new Color32(150, 70, 20, 255), new Color32(255, 235, 200, 255));
            sr.sortingOrder = 10;
            visual = visualGo.transform;

            // Marker showing where the player tapped.
            var markerGo = new GameObject("TapMarker");
            var msr = markerGo.AddComponent<SpriteRenderer>();
            msr.sprite = ProceduralSprites.Ring(32, new Color32(255, 255, 255, 220));
            msr.sortingOrder = 5;
            markerGo.transform.localScale = Vector3.one * 0.6f;
            markerGo.SetActive(false);
            marker = markerGo.transform;
        }

        void OnDestroy()
        {
            if (marker != null) Destroy(marker.gameObject);
        }

        public void Init(LevelBuilder2D builder)
        {
            level = builder;
            marker.SetParent(builder.transform, true);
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
                return;
            }

            Vector2 keys = GameInput.Move;
            IsRunning = GameInput.Run;
            float speed = IsRunning ? RunSpeed : WalkSpeed;

            if (keys.sqrMagnitude > 0.01f)
            {
                CancelPath();
                desiredVelocity = keys * speed;
            }
            else
            {
                if (GameInput.PointerDown && !Hud2D.IsOverUi(GameInput.PointerScreenPosition)) TryStartPath(GameInput.PointerScreenPosition);
                desiredVelocity = FollowPath(speed);
            }

            IsMoving = desiredVelocity.sqrMagnitude > 0.01f;
            if (IsMoving)
            {
                Facing = desiredVelocity.normalized;
                visual.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(Facing.y, Facing.x) * Mathf.Rad2Deg);
            }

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
            else if (level.TryGetCheckpoint(cell, out Vector2 checkpoint))
            {
                gm.SetCheckpoint(checkpoint);
            }
        }
    }
}
