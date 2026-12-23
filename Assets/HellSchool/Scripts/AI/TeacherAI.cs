using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Teacher: patrols a route or stands on a post, sees the player inside a vision cone
    /// (blocked by walls), hears running, gets suspicious (?), then chases (!) and catches.
    /// Moved with a kinematic Rigidbody2D (MovePosition) and has no collider, so it never
    /// pushes the player or jams corridors; catching is a distance check.
    /// </summary>
    public class TeacherAI : MonoBehaviour
    {
        public enum State { Patrol, Post, Investigate, Chase, Return }

        const float SuspicionDecay = 0.35f;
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
        /// <summary>0..1; &gt;0 shows "?", 1 starts a chase.</summary>
        public float Suspicion { get; private set; }
        public string TeacherName => config != null ? config.name : name;

        TeacherConfig config;
        LevelBuilder2D level;
        PlayerController2D player;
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
            NoiseSystem2D.Noise += OnNoise;
        }

        void OnDisable()
        {
            NoiseSystem2D.Noise -= OnNoise;
        }

        void OnDestroy()
        {
            if (gm != null) gm.TeachersReset -= ResetToSpawn;
            if (coneMesh != null) Destroy(coneMesh);
            if (coneMaterial != null) Destroy(coneMaterial);
        }

        public void Init(TeacherConfig cfg, LevelBuilder2D builder, PlayerController2D playerController)
        {
            config = cfg;
            level = builder;
            player = playerController;
            wallObject = builder.WallMap.gameObject;
            furnitureObject = builder.FurnitureMap != null ? builder.FurnitureMap.gameObject : null;
            gm = GameManager2D.Instance;
            if (gm != null) gm.TeachersReset += ResetToSpawn;
            BuildVisuals();
            ResetToSpawn();
        }

        /// <summary>Back to the spawn cell, calm, route restarted. Also used after a catch.</summary>
        public void ResetToSpawn()
        {
            if (config == null || level == null) return;
            Vector2 p = level.CellToWorld(config.spawnCell);
            body.position = p;
            transform.position = p;
            velocity = Vector2.zero;

            ClearPath();
            Suspicion = 0f;
            lostTimer = 0f;
            looking = false;
            waitTimer = config.mode == TeacherMode.Patrol ? config.waitSeconds : 0f;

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
            if (config == null || level == null || player == null) return;
            if (gm == null) gm = GameManager2D.Instance;
            if (gm == null) return;

            if (gm.InputBlocked)
            {
                velocity = Vector2.zero;
                ApplyVisuals();
                return;
            }

            float dt = Time.deltaTime;
            Vector2 pos = body.position;
            Vector2 playerPos = player.Position;

            bool canSee = CanSeePlayer(pos, playerPos);
            bool growing = canSee && !gm.SuspicionGrace && CurrentState != State.Chase;

            if (growing)
            {
                float t = Mathf.Clamp01(Vector2.Distance(pos, playerPos) / Mathf.Max(0.1f, config.visionRange));
                float secondsToFull = Mathf.Lerp(1f, 2f, t);
                Suspicion = Mathf.Min(1f, Suspicion + dt / secondsToFull);
            }
            else if (CurrentState != State.Chase)
            {
                Suspicion = Mathf.Max(0f, Suspicion - SuspicionDecay * dt);
            }

            if (CurrentState == State.Chase)
            {
                Suspicion = 1f;
                if (canSee) { lastSeen = playerPos; lostTimer = 0f; }
                else lostTimer += dt;
            }
            else if (Suspicion >= 1f)
            {
                EnterChase(playerPos);
            }

            velocity = Vector2.zero;
            if (CurrentState == State.Chase)
            {
                if (!UpdateChase(dt, pos, playerPos, canSee)) return; // caught: everything was reset
            }
            else if (growing)
            {
                // Something suspicious in view: stop and stare at it.
                Vector2 to = playerPos - pos;
                if (to.sqrMagnitude > 0.0001f) desiredAngle = AngleOf(to);
            }
            else
            {
                switch (CurrentState)
                {
                    case State.Patrol: UpdatePatrol(dt); break;
                    case State.Post: UpdatePost(dt); break;
                    case State.Investigate: UpdateInvestigate(dt); break;
                    case State.Return: UpdateReturn(); break;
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
            if (Follow(config.walkSpeed))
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
            CurrentState = State.Investigate;
            investigateCell = cell;
            looking = false;
            ClearPath();
        }

        void UpdateInvestigate(float dt)
        {
            if (!looking)
            {
                bool reachable = hasPath || StartPathTo(investigateCell);
                if (!reachable || Follow(config.walkSpeed * InvestigateSpeedFactor))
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
            if (reachable && !Follow(config.walkSpeed)) return;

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

        void EnterChase(Vector2 playerPos)
        {
            CurrentState = State.Chase;
            Suspicion = 1f;
            lastSeen = playerPos;
            lostTimer = 0f;
            repathTimer = 0f;
            looking = false;
            ClearPath();
            if (gm != null) gm.NotifySpotted();
        }

        /// <summary>Returns false when the player was caught and the teacher was reset.</summary>
        bool UpdateChase(float dt, Vector2 pos, Vector2 playerPos, bool canSee)
        {
            if (Vector2.Distance(pos, playerPos) < CatchDistance && gm.CanCatch)
            {
                gm.Caught(TeacherName);
                return false;
            }

            if (!canSee && lostTimer >= LoseSightSeconds)
            {
                BeginInvestigate(level.WorldToCell(lastSeen));
                Suspicion = 0.5f;
                return true;
            }

            if (canSee && StraightLineClear(pos, playerPos))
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
                    StartPathTo(level.WorldToCell(lastSeen));
                }
            }

            if (hasPath) Follow(config.chaseSpeed);
            return true;
        }

        // ---------------------------------------------------------------- noise

        void OnNoise(Vector2 position, float radius)
        {
            if (config == null || level == null || body == null) return;
            if (CurrentState == State.Chase) return;
            if (gm != null && (gm.InputBlocked || gm.SuspicionGrace)) return;
            if (Vector2.Distance(body.position, position) > radius) return;

            var cell = level.NearestWalkable(level.WorldToCell(position));
            if (!cell.HasValue) return;
            BeginInvestigate(cell.Value);
            Vector2 to = position - body.position;
            if (to.sqrMagnitude > 0.0001f) desiredAngle = AngleOf(to);
        }

        // ---------------------------------------------------------------- vision

        bool CanSeePlayer(Vector2 pos, Vector2 target)
        {
            if (player.IsHidden) return false;
            Vector2 to = target - pos;
            float dist = to.magnitude;
            if (dist > config.visionRange) return false;
            if (dist < 0.05f) return true;

            bool closeInChase = CurrentState == State.Chase && dist < 1.2f;
            if (!closeInChase)
            {
                float off = Mathf.Abs(Mathf.DeltaAngle(facingAngle, AngleOf(to)));
                if (off > config.visionAngle * 0.5f) return false;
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
            var path = GridPathfinder.FindPath(start, goal, level.IsWalkable);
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
            float half = config.visionAngle * 0.5f;
            Color centre = new Color(tint.r, tint.g, tint.b, 0.5f);
            Color rim = new Color(tint.r, tint.g, tint.b, 0.18f);

            coneVerts[0] = Vector3.zero;
            coneColors[0] = centre;
            for (int i = 0; i <= ConeRays; i++)
            {
                float a = (facingAngle - half + config.visionAngle * i / ConeRays) * Mathf.Deg2Rad;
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
