using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace HellSchool
{
    /// <summary>
    /// Builds level 1 from <see cref="LevelMap"/> at startup: a Grid with "Floor" and "Walls"
    /// Tilemaps (tiles and sprites are generated at runtime), the player, the camera rig and the HUD.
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
        /// <summary>One position per checkpoint zone, ordered left to right.</summary>
        public IReadOnlyList<Vector2> CheckpointPositions => checkpointPositions;
        public Transform Player { get; private set; }
        public Tilemap FloorMap { get; private set; }
        public Tilemap WallMap { get; private set; }

        readonly List<Vector2> checkpointPositions = new List<Vector2>();
        readonly Dictionary<Vector2Int, int> checkpointByCell = new Dictionary<Vector2Int, int>();
        readonly HashSet<Vector2Int> exitCells = new HashSet<Vector2Int>();

        GameObject root;
        readonly Dictionary<string, Tile> tileCache = new Dictionary<string, Tile>();

        // ---------------------------------------------------------------- queries

        /// <summary>True when the cell is inside the map and not a wall, locker or fountain.</summary>
        public bool IsWalkable(Vector2Int cell)
        {
            if (cell.x < 0 || cell.y < 0 || cell.x >= Width || cell.y >= Height) return false;
            return !IsBlocking(LevelMap.At(cell.x, cell.y));
        }

        static bool IsBlocking(char c) => c == '#' || c == 'L' || c == 'F';

        /// <summary>World position of the centre of a cell.</summary>
        public Vector2 CellToWorld(Vector2Int cell) => new Vector2(cell.x + 0.5f, cell.y + 0.5f);

        public Vector2Int WorldToCell(Vector2 world) =>
            new Vector2Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y));

        public bool IsExit(Vector2Int cell) => exitCells.Contains(cell);

        /// <summary>If the cell belongs to a checkpoint zone, returns true and that checkpoint's respawn position.</summary>
        public bool TryGetCheckpoint(Vector2Int cell, out Vector2 position)
        {
            if (checkpointByCell.TryGetValue(cell, out int index))
            {
                position = checkpointPositions[index];
                return true;
            }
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

        // ---------------------------------------------------------------- lifecycle

        void Awake()
        {
            Instance = this;
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // map coordinates are world coordinates
            Build();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Destroys and recreates everything (used when the scene itself cannot be reloaded).</summary>
        public void Rebuild()
        {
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
            checkpointByCell.Clear();
            exitCells.Clear();

            root = new GameObject("Level");
            root.transform.SetParent(transform, false);

            var gm = new GameObject("GameManager").AddComponent<GameManager2D>();
            gm.transform.SetParent(root.transform, false);
            gm.FallbackRestart = Rebuild;

            BuildTilemaps();
            FindZones();
            SpawnPlayer();
            SpawnTeachers();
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

            FloorMap = CreateTilemap(gridGo.transform, "Floor", 0);
            WallMap = CreateTilemap(gridGo.transform, "Walls", 1);

            // Walls: one merged static collider for the whole tilemap.
            var wallGo = WallMap.gameObject;
            var tilemapCollider = wallGo.AddComponent<TilemapCollider2D>();
            var body = wallGo.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            var composite = wallGo.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            tilemapCollider.compositeOperation = Collider2D.CompositeOperation.Merge;

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    char c = LevelMap.At(x, y);
                    var pos = new Vector3Int(x, y, 0);
                    switch (c)
                    {
                        case '#':
                            // Wall cell with floor-side below it gets the darker "front face" edge.
                            bool face = !IsBlocking(LevelMap.At(x, y - 1));
                            WallMap.SetTile(pos, GetTile(face ? "wallFace" : "wall", true));
                            break;
                        case 'L':
                            WallMap.SetTile(pos, GetTile("locker", true));
                            break;
                        case 'F':
                            FloorMap.SetTile(pos, GetTile("floor" + ((x + y) & 1), false));
                            WallMap.SetTile(pos, GetTile("fountain", true));
                            break;
                        case 'D':
                            FloorMap.SetTile(pos, GetTile("door", false));
                            break;
                        case 'X':
                            FloorMap.SetTile(pos, GetTile("exit", false));
                            break;
                        case 'C':
                            FloorMap.SetTile(pos, GetTile("checkpoint", false));
                            break;
                        default: // '.', 'P'
                            FloorMap.SetTile(pos, GetTile("floor" + ((x + y) & 1), false));
                            break;
                    }
                }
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

        // Friendly cartoon palette.
        static Sprite MakeSprite(string key)
        {
            const int s = TexSize;
            switch (key)
            {
                case "floor0": return ProceduralSprites.Solid(s, new Color32(244, 219, 168, 255), new Color32(236, 208, 154, 255));
                case "floor1": return ProceduralSprites.Solid(s, new Color32(238, 211, 158, 255), new Color32(230, 201, 146, 255));
                case "wall": return ProceduralSprites.Solid(s, new Color32(112, 96, 140, 255), new Color32(104, 88, 130, 255));
                case "wallFace":
                    // Darker bottom edge fakes the front face of the wall (3/4 top-down look).
                    return ProceduralSprites.Make(s, (x, y) =>
                        y < 5 ? new Color32(70, 58, 96, 255)
                      : y == 5 ? new Color32(88, 74, 114, 255)
                      : new Color32(112, 96, 140, 255));
                case "locker":
                    return ProceduralSprites.Make(s, (x, y) =>
                    {
                        if (x == 0 || y == 0 || x == s - 1 || y == s - 1) return new Color32(34, 78, 140, 255);
                        if (x == s / 2 || x == s / 2 - 1) return new Color32(44, 98, 168, 255);       // door seam
                        if (y >= s - 5 && y <= s - 4 && x % 4 >= 1 && x % 4 <= 2) return new Color32(36, 82, 146, 255); // vents
                        if ((x == s / 2 - 3 || x == s / 2 + 2) && y >= 5 && y <= 7) return new Color32(220, 226, 235, 255); // handles
                        return new Color32(66, 135, 220, 255);
                    });
                case "fountain":
                    return ProceduralSprites.Make(s, (x, y) =>
                    {
                        bool basin = x >= 2 && x <= s - 3 && y >= 2 && y <= s - 3;
                        if (!basin) return new Color32(238, 211, 158, 255);
                        bool water = x >= 4 && x <= s - 5 && y >= 4 && y <= s - 6;
                        return water ? new Color32(110, 200, 236, 255) : new Color32(170, 190, 206, 255);
                    });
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

            // Checkpoints: flood fill adjacent 'C' cells into zones, scanning left to right.
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    var start = new Vector2Int(x, y);
                    if (LevelMap.At(x, y) != 'C' || visited.Contains(start)) continue;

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
                            if (LevelMap.At(n.x, n.y) == 'C' && visited.Add(n)) stack.Push(n);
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

                    int index = checkpointPositions.Count;
                    checkpointPositions.Add(bestPos);
                    foreach (var z in zone) checkpointByCell[z] = index;
                }
            }
        }

        // ---------------------------------------------------------------- player & camera

        void SpawnPlayer()
        {
            var go = new GameObject("Player");
            go.transform.SetParent(root.transform, false);
            go.transform.position = StartPosition;
            var player = go.AddComponent<PlayerController2D>();
            player.Init(this);
            Player = go.transform;
        }

        void SpawnTeachers()
        {
            var playerController = Player.GetComponent<PlayerController2D>();
            foreach (var config in Level1Teachers.All)
            {
                var go = new GameObject("Teacher_" + config.name);
                go.transform.SetParent(root.transform, false);
                go.transform.position = CellToWorld(config.spawnCell);
                var ai = go.AddComponent<TeacherAI>();
                ai.Init(config, this, playerController);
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
        }
    }
}
