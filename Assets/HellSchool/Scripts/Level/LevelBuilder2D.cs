using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace HellSchool
{
    /// <summary>
    /// Shows the menu or builds the level chosen in <see cref="GameFlow"/> from <see cref="LevelMap"/>: a Grid with "Floor", "Walls"
    /// (walls and tall props) and "Furniture" (low props) Tilemaps (tiles and sprites are generated at runtime), the players, the camera rig and the HUD.
    /// Also answers walkability queries for pathfinding.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class LevelBuilder2D : MonoBehaviour
    {
        const int TexSize = 16; // tile texture size in pixels; pixelsPerUnit = TexSize -> 1 cell = 1 unit

        public static LevelBuilder2D Instance { get; private set; }

        [Tooltip("Orthographic camera size (half of the visible height in world units).")]
        public float cameraSize = 6f;

        // ---- Public level info ----
        public int Width => LevelMap.Width;
        public int Height => LevelMap.Height;
        /// <summary>World-space rectangle covered by the map (cell size is 1, origin at 0,0).</summary>
        public Rect WorldBounds => new Rect(0f, 0f, Width, Height);
        public Vector2 StartPosition { get; private set; }
        /// <summary>Centre of the exit zone.</summary>
        public Vector2 ExitPosition { get; private set; }
        /// <summary>One position per checkpoint zone, ordered by checkpoint number.</summary>
        public IReadOnlyList<Vector2> CheckpointPositions => checkpointPositions;
        /// <summary>The player of this device.</summary>
        public Transform Player { get; private set; }
        /// <summary>Teachers of this level in spawn order.</summary>
        public IReadOnlyList<TeacherConfig> Teachers { get; private set; }
        public Tilemap FloorMap { get; private set; }
        public Tilemap WallMap { get; private set; }
        public Tilemap FurnitureMap { get; private set; }

        readonly List<Vector2> checkpointPositions = new List<Vector2>();
        readonly List<int> checkpointOrders = new List<int>();
        readonly Dictionary<Vector2Int, int> checkpointByCell = new Dictionary<Vector2Int, int>();
        readonly HashSet<Vector2Int> exitCells = new HashSet<Vector2Int>();

        GameObject root;
        readonly Dictionary<string, Tile> tileCache = new Dictionary<string, Tile>();

        // ---------------------------------------------------------------- queries

        /// <summary>True when the cell is inside the map and not a wall or a prop.</summary>
        public bool IsWalkable(Vector2Int cell)
        {
            if (cell.x < 0 || cell.y < 0 || cell.x >= Width || cell.y >= Height) return false;
            return !IsBlocking(LevelMap.At(cell.x, cell.y));
        }

        static bool IsBlocking(char c) => LevelMap.IsTall(c) || LevelMap.IsLow(c);

        /// <summary>World position of the centre of a cell.</summary>
        public Vector2 CellToWorld(Vector2Int cell) => new Vector2(cell.x + 0.5f, cell.y + 0.5f);

        public Vector2Int WorldToCell(Vector2 world) =>
            new Vector2Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y));

        public bool IsExit(Vector2Int cell) => exitCells.Contains(cell);

        /// <summary>If the cell belongs to a checkpoint zone, returns true, its order number and its respawn position.</summary>
        public bool TryGetCheckpoint(Vector2Int cell, out int order, out Vector2 position)
        {
            if (checkpointByCell.TryGetValue(cell, out int index))
            {
                order = checkpointOrders[index];
                position = checkpointPositions[index];
                return true;
            }
            order = 0;
            position = default;
            return false;
        }

        /// <summary>Closest walkable cell to <paramref name="cell"/> within <paramref name="maxRadius"/> cells, or null.</summary>
        public Vector2Int? NearestWalkable(Vector2Int cell, int maxRadius = 3)
        {
            if (IsWalkable(cell)) return cell;
            Vector2Int? best = null;
            float bestDist = float.MaxValue;
            for (int dx = -maxRadius; dx <= maxRadius; dx++)
                for (int dy = -maxRadius; dy <= maxRadius; dy++)
                {
                    var c = new Vector2Int(cell.x + dx, cell.y + dy);
                    if (!IsWalkable(c)) continue;
                    float d = dx * dx + dy * dy;
                    if (d < bestDist) { bestDist = d; best = c; }
                }
            return best;
        }

        /// <summary>Like <see cref="NearestWalkable"/>, but only cells with no wall between them and <paramref name="from"/>.</summary>
        public Vector2Int? NearestWalkableInSight(Vector2Int cell, Vector2 from, int maxRadius = 3)
        {
            Vector2Int? best = null;
            float bestDist = float.MaxValue;
            for (int dx = -maxRadius; dx <= maxRadius; dx++)
                for (int dy = -maxRadius; dy <= maxRadius; dy++)
                {
                    var c = new Vector2Int(cell.x + dx, cell.y + dy);
                    float d = dx * dx + dy * dy;
                    if (d >= bestDist || !IsWalkable(c) || !HasLineOfSight(from, CellToWorld(c))) continue;
                    bestDist = d;
                    best = c;
                }
            return best;
        }

        // ---------------------------------------------------------------- walls

        readonly RaycastHit2D[] wallHits = new RaycastHit2D[8];

        /// <summary>Distance along the ray to the first wall (only the Walls tilemap collider counts), or maxDist.</summary>
        public float WallDistance(Vector2 origin, Vector2 dir, float maxDist)
        {
            var filter = new ContactFilter2D();
            filter.NoFilter();
            int n = Physics2D.Raycast(origin, dir, filter, wallHits, maxDist);
            float best = maxDist;
            for (int i = 0; i < n; i++)
            {
                Collider2D c = wallHits[i].collider;
                if (c == null || c.gameObject != WallMap.gameObject) continue;
                if (wallHits[i].distance < best) best = wallHits[i].distance;
            }
            return best;
        }

        public bool HasLineOfSight(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            float dist = d.magnitude;
            return dist < 0.01f || WallDistance(from, d / dist, dist) >= dist - 0.01f;
        }

        // ---------------------------------------------------------------- lifecycle

        void Awake()
        {
            Instance = this;
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // map coordinates are world coordinates
            GameFlow.RebuildDone();
            Build();
        }

        void Update()
        {
            if (GameFlow.RebuildPending) Rebuild();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Throws the old level (or menu) away and builds what <see cref="GameFlow"/> asks for.</summary>
        void Rebuild()
        {
            GameFlow.RebuildDone();
            if (root != null)
            {
                root.SetActive(false);
                Destroy(root);
            }
            Build();
        }

        void Build()
        {
            Time.timeScale = 1f;
            checkpointPositions.Clear();
            checkpointOrders.Clear();
            checkpointByCell.Clear();
            exitCells.Clear();
            Interactable.ForgetNumbers();
            Player = null;
            LevelMap.Load(GameFlow.Level);

            root = new GameObject("Level");
            root.transform.SetParent(transform, false);

            BuildTilemaps();
            BuildRoomLabels();
            FindZones();
            if (GameFlow.InMenu)
            {
                // the empty school is the picture behind the menu
                SetupCamera();
                var menu = new GameObject("Menu").AddComponent<MainMenu>();
                menu.transform.SetParent(root.transform, false);
                return;
            }

            var gm = new GameObject("GameManager").AddComponent<GameManager2D>();
            gm.transform.SetParent(root.transform, false);
            gm.Init(this);

            SpawnInteractables();
            SpawnPlayers();
            SpawnTeachers();
            SpawnStudents();
            new GameObject("Tricks").AddComponent<TrickSystem>().Init(this, root.transform);
            if (LevelMap.Current.BellEvery > 0f)
            {
                var bell = new GameObject("Bell").AddComponent<SchoolBell>();
                bell.transform.SetParent(root.transform, false);
            }
            SetupCamera();

            var hud = new GameObject("HUD").AddComponent<Hud2D>();
            hud.transform.SetParent(root.transform, false);
            hud.Init(this);
        }

        // ---------------------------------------------------------------- tilemaps

        void BuildTilemaps()
        {
            var gridGo = new GameObject("Grid");
            gridGo.transform.SetParent(root.transform, false);
            var grid = gridGo.AddComponent<Grid>();
            grid.cellSize = new Vector3(1f, 1f, 0f);

            FloorMap = CreateTilemap(gridGo.transform, "Floor", SortingOrders.Floor);
            WallMap = CreateTilemap(gridGo.transform, "Walls", SortingOrders.Solid);

            FurnitureMap = CreateTilemap(gridGo.transform, "Furniture", SortingOrders.Solid);

            // One merged static collider per solid tilemap. Teacher sight only hits "Walls".
            AddMergedCollider(WallMap.gameObject);
            AddMergedCollider(FurnitureMap.gameObject);

            char[,] floors = ComputeFloors();
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    char c = LevelMap.At(x, y);
                    var pos = new Vector3Int(x, y, 0);
                    if (c == '#')
                    {
                        // Wall cell with floor-side below it gets the darker "front face" edge.
                        bool face = y > 0 && LevelMap.At(x, y - 1) != '#';
                        WallMap.SetTile(pos, GetTile(face ? "wallFace" : "wall", true));
                        continue;
                    }

                    if (c == 'D') FloorMap.SetTile(pos, GetTile("door", false));
                    else if (c == 'X') FloorMap.SetTile(pos, GetTile("exit", false));
                    else if (char.IsDigit(c)) FloorMap.SetTile(pos, GetTile("checkpoint", false));
                    else FloorMap.SetTile(pos, GetTile("floor" + floors[x, y] + ((x + y) & 1), false));

                    if (LevelMap.IsTall(c)) WallMap.SetTile(pos, GetTile("prop" + c, true));
                    else if (LevelMap.IsLow(c)) FurnitureMap.SetTile(pos, GetTile("prop" + c, true));
                }
            }
        }

        static void AddMergedCollider(GameObject go)
        {
            var tilemapCollider = go.AddComponent<TilemapCollider2D>();
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            var composite = go.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            tilemapCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
        }

        /// <summary>Floor kind of every non-wall cell: props, doors and markers take the nearest floor's kind.</summary>
        char[,] ComputeFloors()
        {
            var floors = new char[Width, Height];
            var queue = new Queue<Vector2Int>();
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    char c = LevelMap.At(x, y);
                    floors[x, y] = '.';
                    if (!LevelMap.IsFloor(c)) continue;
                    floors[x, y] = c;
                    queue.Enqueue(new Vector2Int(x, y));
                }

            var done = new HashSet<Vector2Int>(queue);
            var steps = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                foreach (var step in steps)
                {
                    var n = cur + step;
                    char c = LevelMap.At(n.x, n.y);
                    // do not spread through walls or doors (they separate rooms)
                    if (c == '#' || c == 'D' || LevelMap.IsFloor(c) || !done.Add(n)) continue;
                    floors[n.x, n.y] = floors[cur.x, cur.y];
                    queue.Enqueue(n);
                }
            }
            return floors;
        }

        void BuildRoomLabels()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (var room in LevelMap.Rooms)
            {
                var go = new GameObject("Label_" + room.Text);
                go.transform.SetParent(root.transform, false);
                go.transform.position = CellToWorld(room.Cell);
                var text = go.AddComponent<TextMesh>();
                text.font = font;
                text.fontSize = 64;
                text.characterSize = 0.13f;
                text.fontStyle = FontStyle.Bold;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.color = new Color(0.15f, 0.1f, 0.2f, 0.38f);
                text.text = room.Text;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = font.material;
                renderer.sortingOrder = SortingOrders.Solid;
            }
        }

        static Tilemap CreateTilemap(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var map = go.AddComponent<Tilemap>();
            var renderer = go.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = sortingOrder;
            return map;
        }

        // Tiles are created lazily, one asset per kind.
        Tile GetTile(string key, bool solid)
        {
            if (tileCache.TryGetValue(key, out var cached)) return cached;
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = MakeSprite(key);
            tile.colliderType = solid ? Tile.ColliderType.Grid : Tile.ColliderType.None;
            tileCache[key] = tile;
            return tile;
        }

        static Color32 Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);
        static readonly Color32 Transparent = new Color32(0, 0, 0, 0);

        static bool Inside(int x, int y, int x0, int y0, int x1, int y1) => x >= x0 && x <= x1 && y >= y0 && y <= y1;

        /// <summary>Filled box with a 1px outline on a transparent tile; null outside the box.</summary>
        static Color32? Box(int x, int y, int x0, int y0, int x1, int y1, Color32 fill, Color32 edge)
        {
            if (!Inside(x, y, x0, y0, x1, y1)) return null;
            return x == x0 || x == x1 || y == y0 || y == y1 ? edge : fill;
        }

        // Floor colours per room kind; "parity" alternates two close shades.
        static Sprite MakeFloor(char kind, int parity)
        {
            const int s = TexSize;
            bool odd = parity == 1;
            switch (kind)
            {
                case ',': // classroom: wooden planks
                    return ProceduralSprites.Make(s, (x, y) =>
                        y % 8 == 0 || x == (y < 8 ? 4 : 12) ? Rgb(184, 134, 88) : odd ? Rgb(216, 166, 112) : Rgb(208, 158, 106));
                case ':': // toilets: small blue tiles
                    return ProceduralSprites.Make(s, (x, y) =>
                        x % 8 == 0 || y % 8 == 0 ? Rgb(150, 180, 196) : Rgb(204, 230, 238));
                case ';': // cafeteria: red and cream checker
                    return ProceduralSprites.Make(s, (x, y) =>
                        (x < 8) == (y < 8) ? Rgb(232, 150, 128) : Rgb(246, 228, 204));
                case '~': // office carpet
                    return ProceduralSprites.Make(s, (x, y) =>
                        (x * 3 + y * 5) % 7 == 0 ? Rgb(100, 140, 108) : Rgb(120, 162, 124));
                case '=': // entrance hall: grey stone
                    return ProceduralSprites.Solid(s, odd ? Rgb(188, 196, 212) : Rgb(202, 208, 222), Rgb(166, 174, 192));
                case '-': // cloakroom
                    return ProceduralSprites.Solid(s, odd ? Rgb(178, 162, 186) : Rgb(170, 154, 178), Rgb(154, 138, 164));
                default: // corridor
                    return odd ? ProceduralSprites.Solid(s, Rgb(238, 211, 158), Rgb(230, 201, 146))
                               : ProceduralSprites.Solid(s, Rgb(244, 219, 168), Rgb(236, 208, 154));
            }
        }

        // Friendly cartoon palette. Low props leave transparent pixels so the floor shows through.
        static Sprite MakeSprite(string key)
        {
            const int s = TexSize;
            if (key.StartsWith("floor")) return MakeFloor(key[5], key[6] - '0');
            switch (key)
            {
                case "wall": return ProceduralSprites.Solid(s, new Color32(112, 96, 140, 255), new Color32(104, 88, 130, 255));
                case "wallFace":
                    // Darker bottom edge fakes the front face of the wall (3/4 top-down look).
                    return ProceduralSprites.Make(s, (x, y) =>
                        y < 5 ? new Color32(70, 58, 96, 255)
                      : y == 5 ? new Color32(88, 74, 114, 255)
                      : new Color32(112, 96, 140, 255));
                case "propL":
                    return ProceduralSprites.Make(s, (x, y) =>
                    {
                        if (x == 0 || y == 0 || x == s - 1 || y == s - 1) return new Color32(34, 78, 140, 255);
                        if (x == s / 2 || x == s / 2 - 1) return new Color32(44, 98, 168, 255);       // door seam
                        if (y >= s - 5 && y <= s - 4 && x % 4 >= 1 && x % 4 <= 2) return new Color32(36, 82, 146, 255); // vents
                        if ((x == s / 2 - 3 || x == s / 2 + 2) && y >= 5 && y <= 7) return new Color32(220, 226, 235, 255); // handles
                        return new Color32(66, 135, 220, 255);
                    });
                case "propN": // closed roller shutter
                    return ProceduralSprites.Make(s, (x, y) =>
                        x == 0 || x == s - 1 || y == 0 ? Rgb(70, 74, 88) : y % 3 == 0 ? Rgb(118, 124, 140) : Rgb(158, 164, 180));
                case "propY": // locker with a star
                {
                    var locker = MakeSprite("propL");
                    // rows of the star, top to bottom; '#' = gold pixel
                    string[] star =
                    {
                        "....#....",
                        "...###...",
                        "#########",
                        ".#######.",
                        "..#####..",
                        "..##.##..",
                        ".##...##.",
                    };
                    return ProceduralSprites.Make(s, (x, y) =>
                    {
                        int sx = x - 3, sy = 11 - y;
                        bool gold = sx >= 0 && sx < 9 && sy >= 0 && sy < star.Length && star[sy][sx] == '#';
                        return gold ? Rgb(255, 214, 60) : (Color32)locker.texture.GetPixel(x, y);
                    });
                }
                case "propZ": // toilet stall with a door
                    return ProceduralSprites.Make(s, (x, y) =>
                        x == 10 && y >= 7 && y <= 8 ? Rgb(250, 206, 60)
                        : Box(x, y, 2, 0, 13, 15, Rgb(150, 206, 180), Rgb(60, 100, 90)) ?? Transparent);
                case "propF": // water fountain
                    return ProceduralSprites.Make(s, (x, y) =>
                        Box(x, y, 4, 4, 11, 10, Rgb(110, 200, 236), Rgb(110, 130, 150))
                        ?? Box(x, y, 2, 2, 13, 13, Rgb(170, 190, 206), Rgb(110, 130, 150)) ?? Transparent);
                case "propk": // cloakroom rack with coats
                    return ProceduralSprites.Make(s, (x, y) =>
                    {
                        if (x == 7 || x == 8) return Rgb(90, 70, 60);
                        if (y % 8 >= 1 && y % 8 <= 6 && x >= 2 && x <= 13)
                            return y < 8 ? Rgb(190, 70, 80) : Rgb(70, 110, 160);
                        return Transparent;
                    });
                case "props": // toilet stall partition
                    return ProceduralSprites.Make(s, (x, y) =>
                        Box(x, y, 4, 0, 11, 15, Rgb(120, 170, 150), Rgb(60, 100, 90)) ?? Transparent);
                case "propS": // stairs
                    return ProceduralSprites.Make(s, (x, y) =>
                        y % 4 == 0 ? Rgb(70, 70, 84) : y % 4 == 3 ? Rgb(190, 190, 200) : Rgb(140, 140, 156));
                case "propM": // chalkboard
                    return ProceduralSprites.Make(s, (x, y) =>
                        y < 3 || y > 13 ? Rgb(140, 96, 56) : y == 7 && x % 6 < 3 ? Rgb(230, 240, 230) : Rgb(46, 104, 74));
                case "propG": // trophy case
                    return ProceduralSprites.Make(s, (x, y) =>
                    {
                        if (Inside(x, y, 5, 8, 10, 11) || Inside(x, y, 7, 5, 8, 7) || Inside(x, y, 5, 4, 10, 4))
                            return Rgb(250, 206, 60);
                        return Box(x, y, 0, 1, 15, 14, Rgb(168, 214, 230), Rgb(110, 70, 40)) ?? Transparent;
                    });
                case "propd": // student desk with a book and a chair
                    return ProceduralSprites.Make(s, (x, y) =>
                        Box(x, y, 4, 8, 8, 11, Rgb(90, 140, 220), Rgb(50, 80, 140))
                        ?? Box(x, y, 1, 6, 14, 13, Rgb(176, 112, 62), Rgb(104, 62, 34))
                        ?? Box(x, y, 5, 1, 10, 4, Rgb(120, 130, 150), Rgb(70, 78, 96)) ?? Transparent);
                case "propT": // teacher desk
                    return ProceduralSprites.Make(s, (x, y) =>
                        Box(x, y, 9, 7, 12, 10, Rgb(220, 60, 60), Rgb(130, 30, 30))
                        ?? Box(x, y, 3, 6, 7, 11, Rgb(245, 245, 235), Rgb(160, 160, 150))
                        ?? Box(x, y, 0, 2, 15, 13, Rgb(128, 72, 46), Rgb(74, 40, 26)) ?? Transparent);
                case "propt": // cafeteria table with a plate
                    return ProceduralSprites.Make(s, (x, y) =>
                        Box(x, y, 5, 5, 10, 10, Rgb(240, 150, 60), Rgb(250, 250, 250))
                        ?? Box(x, y, 0, 1, 15, 14, Rgb(222, 228, 232), Rgb(130, 140, 156)) ?? Transparent);
                case "propb": // bench
                    return ProceduralSprites.Make(s, (x, y) =>
                        Inside(x, y, 0, 4, 15, 11) ? (y == 7 || y == 8 ? Rgb(110, 70, 36) : Rgb(194, 136, 76)) : Transparent);
                case "propc": // counter / cupboard
                    return ProceduralSprites.Make(s, (x, y) =>
                        Box(x, y, 0, 0, 15, 15, y > 9 ? Rgb(200, 204, 212) : Rgb(150, 110, 80), Rgb(88, 66, 54)) ?? Transparent);
                case "propw": // sink
                    return ProceduralSprites.Make(s, (x, y) =>
                        Box(x, y, 5, 5, 10, 10, Rgb(130, 200, 236), Rgb(150, 160, 176))
                        ?? Box(x, y, 2, 2, 13, 13, Rgb(248, 250, 252), Rgb(150, 160, 176)) ?? Transparent);
                case "propp": // plant in a pot
                    return ProceduralSprites.Make(s, (x, y) =>
                    {
                        if ((x - 7.5f) * (x - 7.5f) + (y - 9.5f) * (y - 9.5f) <= 30f)
                            return (x + y) % 3 == 0 ? Rgb(110, 190, 90) : Rgb(62, 142, 66);
                        return Box(x, y, 5, 1, 10, 5, Rgb(196, 104, 62), Rgb(128, 60, 34)) ?? Transparent;
                    });
                case "propJ": // janitor cart with bucket and mop
                    return ProceduralSprites.Make(s, (x, y) =>
                    {
                        if (x == y && x >= 6) return Rgb(120, 80, 40);
                        return Box(x, y, 2, 3, 9, 10, Rgb(250, 208, 50), Rgb(150, 116, 20))
                            ?? (Inside(x, y, 2, 1, 3, 2) || Inside(x, y, 8, 1, 9, 2) ? Rgb(40, 40, 46) : Transparent);
                    });
                case "propB": // Lost & Found box
                    return ProceduralSprites.Make(s, (x, y) =>
                        Box(x, y, 4, 10, 8, 14, Rgb(220, 80, 140), Rgb(140, 40, 90))
                        ?? Box(x, y, 2, 2, 13, 11, Rgb(206, 160, 100), Rgb(124, 90, 50)) ?? Transparent);
                case "door":
                    return ProceduralSprites.Make(s, (x, y) =>
                        x < 2 || x >= s - 2 || y < 2 || y >= s - 2 ? new Color32(150, 100, 60, 255) : new Color32(214, 172, 112, 255));
                case "exit":
                    return ProceduralSprites.Make(s, (x, y) =>
                        (x + y) / 3 % 2 == 0 ? new Color32(88, 200, 108, 255) : new Color32(120, 222, 138, 255));
                case "checkpoint":
                    return ProceduralSprites.Make(s, (x, y) =>
                        x == 0 || y == 0 || x == s - 1 || y == s - 1 ? new Color32(222, 170, 40, 255) : new Color32(252, 220, 80, 255));
                default:
                    return ProceduralSprites.Solid(s, Color.magenta, Color.magenta);
            }
        }

        // ---------------------------------------------------------------- zones

        void FindZones()
        {
            var visited = new HashSet<Vector2Int>();
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    char c = LevelMap.At(x, y);
                    if (c == 'P') StartPosition = CellToWorld(cell);
                    else if (c == 'X') exitCells.Add(cell);
                }
            }

            // Exit centre = average of exit cells.
            if (exitCells.Count > 0)
            {
                Vector2 sum = Vector2.zero;
                foreach (var e in exitCells) sum += CellToWorld(e);
                ExitPosition = sum / exitCells.Count;
            }

            // Checkpoints: flood fill adjacent equal digits into zones; the digit is the order number.
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    var start = new Vector2Int(x, y);
                    char digit = LevelMap.At(x, y);
                    if (!char.IsDigit(digit) || visited.Contains(start)) continue;

                    var zone = new List<Vector2Int>();
                    var stack = new Stack<Vector2Int>();
                    stack.Push(start);
                    visited.Add(start);
                    while (stack.Count > 0)
                    {
                        var cur = stack.Pop();
                        zone.Add(cur);
                        foreach (var n in new[] { cur + Vector2Int.right, cur + Vector2Int.left, cur + Vector2Int.up, cur + Vector2Int.down })
                        {
                            if (LevelMap.At(n.x, n.y) == digit && visited.Add(n)) stack.Push(n);
                        }
                    }

                    // Respawn point = the zone cell closest to the zone's centre.
                    Vector2 centre = Vector2.zero;
                    foreach (var z in zone) centre += CellToWorld(z);
                    centre /= zone.Count;
                    Vector2 bestPos = CellToWorld(zone[0]);
                    float bestDist = float.MaxValue;
                    foreach (var z in zone)
                    {
                        float d = (CellToWorld(z) - centre).sqrMagnitude;
                        if (d < bestDist) { bestDist = d; bestPos = CellToWorld(z); }
                    }

                    // Keep the lists sorted by order number.
                    int order = digit - '0';
                    int index = 0;
                    while (index < checkpointOrders.Count && checkpointOrders[index] <= order) index++;
                    foreach (var key in new List<Vector2Int>(checkpointByCell.Keys))
                        if (checkpointByCell[key] >= index) checkpointByCell[key]++;
                    checkpointOrders.Insert(index, order);
                    checkpointPositions.Insert(index, bestPos);
                    foreach (var z in zone) checkpointByCell[z] = index;
                }
            }
        }

        // ---------------------------------------------------------------- hiding spots and pickups

        void SpawnInteractables()
        {
            var parent = new GameObject("Interactables").transform;
            parent.SetParent(root.transform, false);

            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    HideKind kind;
                    switch (LevelMap.At(x, y))
                    {
                        case 'Y': kind = HideKind.Locker; break;
                        case 'Z': kind = HideKind.ToiletStall; break;
                        case 'd': case 't': case 'T': kind = HideKind.UnderDesk; break;
                        case 'p': kind = HideKind.PlantCover; break;
                        case 'k': kind = HideKind.CoatRack; break;
                        case 'O':
                            var boxGo = new GameObject("CardboardBox");
                            boxGo.transform.SetParent(parent, false);
                            boxGo.AddComponent<BoxPickup>().Init(CellToWorld(cell));
                            continue;
                        default: continue;
                    }
                    var go = new GameObject(kind.ToString());
                    go.transform.SetParent(parent, false);
                    go.transform.position = CellToWorld(cell);
                    go.AddComponent<HideSpot>().Init(kind, cell);
                }

            foreach (var item in LevelMap.Current.Items)
                ItemPickup.Spawn(parent, CellToWorld(item.Cell), item.Kind);

            var objective = LevelMap.Current.Objective;
            if (objective != null) ObjectivePickup.Spawn(parent, CellToWorld(objective.Cell), objective);
        }

        // ---------------------------------------------------------------- player & camera

        void SpawnPlayers()
        {
            int localSlot = NetSession.IsClient ? 1 : 0;
            for (int slot = 0; slot < (GameFlow.Coop ? 2 : 1); slot++)
            {
                var go = new GameObject("Player" + slot);
                go.transform.SetParent(root.transform, false);
                // the second one starts next to the first
                var cell = WorldToCell(StartPosition) + new Vector2Int(slot, 0);
                go.transform.position = IsWalkable(cell) ? CellToWorld(cell) : StartPosition;
                var player = go.AddComponent<PlayerController2D>();
                player.Init(this, slot, slot == localSlot);
                if (slot == localSlot) Player = go.transform;
            }
        }

        void SpawnTeachers()
        {
            var teachers = LevelMap.Current.CreateTeachers(GameFlow.Coop ? 2 : 1);
            Teachers = teachers;
            foreach (var config in teachers)
            {
                var go = new GameObject("Teacher_" + config.name);
                go.transform.SetParent(root.transform, false);
                go.transform.position = CellToWorld(config.spawnCell);
                go.AddComponent<TeacherAI>().Init(config, this);
            }
        }

        void SpawnStudents()
        {
            var students = LevelMap.Current.CreateStudents();
            for (int i = 0; i < students.Count; i++)
            {
                var spawn = students[i];
                var go = new GameObject("Student_" + i);
                go.transform.SetParent(root.transform, false);
                go.transform.position = CellToWorld(spawn.Cell) + spawn.Offset;
                go.AddComponent<StudentNPC>().Init(spawn, SchoolStudents.Look(i), this);
                if (spawn.Role == StudentRole.Chatting) go.AddComponent<StudentAsk>();
            }
        }

        void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.orthographic = true;
            cam.orthographicSize = cameraSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(40, 34, 58, 255);
            cam.transform.rotation = Quaternion.identity;
            var camPos = cam.transform.position;
            cam.transform.position = new Vector3(camPos.x, camPos.y, -10f);

            var follow = cam.GetComponent<CameraFollow2D>();
            if (follow == null) follow = cam.gameObject.AddComponent<CameraFollow2D>();
            follow.baseSize = cameraSize;
            follow.Init(Player, WorldBounds);
            if (Player == null) cam.transform.position = new Vector3(Width * 0.5f, Height * 0.5f, -10f);
        }
    }
}
