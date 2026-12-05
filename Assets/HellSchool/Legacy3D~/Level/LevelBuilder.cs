using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Builds the whole phase-1 level at runtime out of primitives: main corridor,
    /// Room 104 (Coach Hammond), Room 108 (homeroom), props, 5 prank spots, items,
    /// the coach, students, the player, camera, light and game systems.
    /// Put this component on an empty GameObject in a scene and press Play.
    /// </summary>
    public class LevelBuilder : MonoBehaviour
    {
        [Tooltip("Number of background students (crowd in the corridor, sitting in class).")]
        public int studentsInRoom104 = 10;
        public int studentsInRoom108 = 6;

        Transform root, geo, props;
        Font font;

        // palette
        static readonly Color CorridorWall = new Color(0.96f, 0.88f, 0.68f);
        static readonly Color WallStripe = new Color(0.2f, 0.5f, 0.42f);
        static readonly Color RoomWallA = new Color(0.78f, 0.86f, 0.95f);
        static readonly Color RoomWallB = new Color(0.95f, 0.82f, 0.78f);
        static readonly Color FloorTileA = new Color(0.86f, 0.86f, 0.82f);
        static readonly Color FloorTileB = new Color(0.7f, 0.72f, 0.74f);
        static readonly Color Wood = new Color(0.72f, 0.5f, 0.3f);
        static readonly Color DarkWood = new Color(0.45f, 0.3f, 0.18f);
        static readonly Color LockerBlue = new Color(0.26f, 0.42f, 0.7f);
        static readonly Color LockerRed = new Color(0.72f, 0.24f, 0.22f);
        static readonly Color Metal = new Color(0.62f, 0.66f, 0.7f);
        static readonly Color Gold = new Color(1f, 0.78f, 0.2f);
        static readonly Color Board = new Color(0.16f, 0.32f, 0.24f);
        static readonly Color HintYellow = new Color(1f, 0.85f, 0.15f);

        void Start()
        {
            Build();
        }

        public Transform LevelRoot => root;
        bool restarting;

        public void Restart()
        {
            if (restarting) return;
            restarting = true;
            StartCoroutine(RestartRoutine());
        }

        IEnumerator RestartRoutine()
        {
            if (root != null) Destroy(root.gameObject);
            yield return null; // let Unity finish destroying the old level
            Build();
            restarting = false;
        }

        public void Build()
        {
            Time.timeScale = 1f;
            root = new GameObject("HellSchool Level").transform;
            geo = Group("Geometry");
            props = Group("Props");
            font = LoadFont();

            // systems
            var systems = Group("Systems");
            systems.gameObject.AddComponent<GameClock>();
            var gm = systems.gameObject.AddComponent<GameManager>();
            systems.gameObject.AddComponent<Sfx>();
            systems.gameObject.AddComponent<Hud>();
            gm.Builder = this;

            BuildLighting();
            BuildCorridor();
            BuildRoom104();
            BuildRoom108();
            BuildPrankSpots();
            BuildItems();

            var graph = WaypointGraph.BuildSchool();
            gm.Coach = BuildCoach(graph);
            BuildStudents();
            gm.Player = BuildPlayer(out var cam);
            gm.Cam = cam;
        }

        Transform Group(string name, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent != null ? parent : root, false);
            return t;
        }

        static Material textMat;

        /// <summary>
        /// The default font material draws through walls, so 3D signs use our own
        /// depth-tested text shader (falls back to the font's material).
        /// </summary>
        static Material TextMaterial(Font f)
        {
            if (textMat != null) return textMat;
            var sh = Shader.Find("HellSchool/Text3D");
            if (sh == null || !sh.isSupported || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null) return f.material;
            textMat = new Material(sh) { mainTexture = f.material.mainTexture };
            Font.textureRebuilt += rebuilt => { if (rebuilt == f && textMat != null) textMat.mainTexture = f.material.mainTexture; };
            return textMat;
        }

        static Font LoadFont()
        {
            Font f = null;
            try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { /* older Unity */ }
            if (f == null)
            {
                try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { /* newer Unity */ }
            }
            return f;
        }

        // ---------------- helpers ----------------

        GameObject Box(Transform parent, Vector3 center, Vector3 size, Color c, float outline = ToonMaterials.OutlineThin, bool collider = true, string name = "Box")
        {
            return CharacterVisuals.Prim(PrimitiveType.Cube, parent, center, size, c, outline, collider, name);
        }

        /// <summary>Wall along X at a given z, from x0 to x1, with door gaps (center x, width).</summary>
        void WallX(float z, float x0, float x1, Color c, params Vector2[] doors)
        {
            float x = x0;
            var sorted = new List<Vector2>(doors);
            sorted.Sort((a, b) => a.x.CompareTo(b.x));
            foreach (var d in sorted)
            {
                float g0 = d.x - d.y / 2f, g1 = d.x + d.y / 2f;
                if (g0 > x) Box(geo, new Vector3((x + g0) / 2f, Layout.WallH / 2f, z), new Vector3(g0 - x, Layout.WallH, Layout.WallT), c, name: "Wall");
                Box(geo, new Vector3(d.x, (Layout.DoorH + Layout.WallH) / 2f, z), new Vector3(d.y, Layout.WallH - Layout.DoorH, Layout.WallT), c, name: "Lintel");
                x = g1;
            }
            if (x1 > x) Box(geo, new Vector3((x + x1) / 2f, Layout.WallH / 2f, z), new Vector3(x1 - x, Layout.WallH, Layout.WallT), c, name: "Wall");
        }

        /// <summary>Wall along Z at a given x, from z0 to z1.</summary>
        void WallZ(float x, float z0, float z1, Color c)
        {
            Box(geo, new Vector3(x, Layout.WallH / 2f, (z0 + z1) / 2f), new Vector3(Layout.WallT, Layout.WallH, z1 - z0), c, name: "Wall");
        }

        GameObject Text(Transform parent, string text, Vector3 pos, float yaw, float size, Color color)
        {
            var go = new GameObject("Sign: " + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (font == null) return go;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = size / 10f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = TextMaterial(font);
            return go;
        }

        /// <summary>Poster on a wall facing direction yaw (0 = faces +z).</summary>
        void Poster(Vector3 pos, float yaw, Vector2 size, Color bg, string text, Color fg)
        {
            var t = new GameObject("Poster").transform;
            t.SetParent(props, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Box(t, Vector3.zero, new Vector3(size.x, size.y, 0.02f), bg, 0.006f, false, "PosterBoard");
            // TextMesh faces -z by default (readable when looking along +z), so flip it to face out
            Text(t, text, new Vector3(0f, 0f, 0.02f), 180f, Mathf.Min(size.x, size.y) * 0.18f, fg);
        }

        public static GameObject BuildChair(Transform parent, Vector3 localPos, Color c, float scale, bool collider)
        {
            var chair = new GameObject("Chair");
            chair.transform.SetParent(parent, false);
            chair.transform.localPosition = localPos;
            chair.transform.localScale = Vector3.one * scale;
            var t = chair.transform;
            CharacterVisuals.Prim(PrimitiveType.Cube, t, new Vector3(0f, 0.44f, 0f), new Vector3(0.44f, 0.05f, 0.42f), c, ToonMaterials.OutlineThin, collider, "Seat");
            CharacterVisuals.Prim(PrimitiveType.Cube, t, new Vector3(0f, 0.72f, -0.2f), new Vector3(0.44f, 0.5f, 0.04f), c, ToonMaterials.OutlineThin, false, "Back");
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.18f : 0.18f, z = i < 2 ? -0.17f : 0.17f;
                CharacterVisuals.Prim(PrimitiveType.Cube, t, new Vector3(x, 0.21f, z), new Vector3(0.04f, 0.42f, 0.04f), Metal, 0.006f, false, "Leg");
            }
            return chair;
        }

        void Desk(Transform parent, Vector3 pos, Color top, bool withChair = true)
        {
            var t = new GameObject("Desk").transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            Box(t, new Vector3(0f, 0.72f, 0f), new Vector3(1.0f, 0.06f, 0.6f), top, ToonMaterials.OutlineThin, false, "Top");
            Box(t, new Vector3(0f, 0.36f, 0.05f), new Vector3(0.9f, 0.7f, 0.45f), Metal, ToonMaterials.OutlineThin, true, "Body");
            if (withChair) BuildChair(t, new Vector3(0f, 0f, -0.6f), new Color(0.3f, 0.45f, 0.7f), 1f, false);
        }

        void Locker(Vector3 pos, bool facesPlusZ, Color c, bool hideable)
        {
            var t = new GameObject(hideable ? "Locker (hide)" : "Locker").transform;
            t.SetParent(props, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, facesPlusZ ? 0f : 180f, 0f);
            Box(t, new Vector3(0f, 0.95f, 0f), new Vector3(0.56f, 1.9f, 0.45f), c, ToonMaterials.OutlineThin, true, "Body");
            Box(t, new Vector3(0f, 1.6f, 0.23f), new Vector3(0.34f, 0.18f, 0.02f), c * 0.6f, 0f, false, "Vents");
            Box(t, new Vector3(0.18f, 1.0f, 0.235f), new Vector3(0.04f, 0.14f, 0.03f), Metal, 0f, false, "Handle");
            if (hideable)
            {
                // a gold star sticker marks lockers you can hide in
                CharacterVisuals.Prim(PrimitiveType.Sphere, t, new Vector3(0f, 1.25f, 0.235f), new Vector3(0.16f, 0.16f, 0.02f), Gold, 0.006f);
                var spot = t.gameObject.AddComponent<HideSpot>();
                spot.facing = facesPlusZ ? Vector3.forward : Vector3.back;
                spot.radius = 1.4f;
            }
        }

        // ---------------- lighting & camera ----------------

        void BuildLighting()
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && !l.transform.IsChildOf(root)) l.enabled = false;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(58f, -32f, 0f);
            sun.intensity = 1.15f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.58f, 0.58f, 0.66f);
            RenderSettings.fog = false;
        }

        // ---------------- corridor ----------------

        void BuildCorridor()
        {
            var floor = Group("Corridor Floor", geo);
            for (int i = 0; i < 22; i++)
            {
                float x = Layout.CorrMinX + 1f + i * 2f;
                Box(floor, new Vector3(x, -0.05f, 0f), new Vector3(2f, 0.1f, 6f), i % 2 == 0 ? FloorTileA : FloorTileB, 0f, true, "Tile");
            }

            // walls: south, north (with doors), ends
            WallX(Layout.CorrMinZ - Layout.WallT / 2f, Layout.CorrMinX - Layout.WallT, Layout.CorrMaxX + Layout.WallT, CorridorWall);
            WallX(Layout.CorrMaxZ, Layout.CorrMinX - Layout.WallT, Layout.CorrMaxX + Layout.WallT, CorridorWall,
                new Vector2(Layout.ADoorX, Layout.DoorW), new Vector2(Layout.BDoorX, Layout.DoorW));
            WallZ(Layout.CorrMinX - Layout.WallT / 2f, Layout.CorrMinZ, Layout.CorrMaxZ, CorridorWall);
            WallZ(Layout.CorrMaxX + Layout.WallT / 2f, Layout.CorrMinZ, Layout.CorrMaxZ, CorridorWall);
            // painted stripe along the south wall
            Box(geo, new Vector3(0f, 0.5f, Layout.CorrMinZ + 0.005f), new Vector3(44f, 1f, 0.01f), WallStripe, 0f, false, "Stripe");

            // lockers
            var exclude = new List<Vector2> { new Vector2(-17.1f, -14.9f), new Vector2(1.3f, 2.7f), new Vector2(17.6f, 19.4f) };
            var south = new List<float>();
            for (float x = -21.4f; x <= 21.4f; x += 0.6f)
            {
                bool skip = false;
                foreach (var e in exclude) if (x > e.x - 0.3f && x < e.y + 0.3f) skip = true;
                if (!skip) south.Add(x);
            }
            var hide = new HashSet<int>();
            foreach (float hx in Layout.HideLockersX)
            {
                int best = 0;
                for (int i = 1; i < south.Count; i++) if (Mathf.Abs(south[i] - hx) < Mathf.Abs(south[best] - hx)) best = i;
                hide.Add(best);
            }
            for (int i = 0; i < south.Count; i++)
                Locker(new Vector3(south[i], 0f, Layout.CorrMinZ + 0.23f), true, i % 7 == 3 ? LockerRed : LockerBlue, hide.Contains(i));

            float nz = Layout.CorrMaxZ - Layout.WallT / 2f - 0.23f;
            foreach (var seg in new[] { new Vector2(-21.4f, -11.4f), new Vector2(-8.6f, 8.6f), new Vector2(11.4f, 21.4f) })
                for (float x = seg.x; x <= seg.y + 0.01f; x += 0.6f)
                    Locker(new Vector3(x, 0f, nz), false, Mathf.RoundToInt(x * 10f) % 9 == 0 ? LockerRed : LockerBlue, false);

            // trophy case
            var tc = Group("Trophy Case", props);
            tc.localPosition = Layout.TrophyCase;
            Box(tc, new Vector3(0f, 0.45f, 0f), new Vector3(1.8f, 0.9f, 0.5f), DarkWood, ToonMaterials.OutlineThin, true, "Base");
            Box(tc, new Vector3(0f, 1.5f, -0.2f), new Vector3(1.8f, 1.2f, 0.08f), new Color(0.3f, 0.12f, 0.15f), 0f, false, "Back");
            Box(tc, new Vector3(0f, 2.13f, 0f), new Vector3(1.8f, 0.06f, 0.5f), DarkWood, ToonMaterials.OutlineThin, false, "Top");
            Box(tc, new Vector3(-0.88f, 1.5f, 0f), new Vector3(0.05f, 1.2f, 0.5f), DarkWood, 0f, false, "SideL");
            Box(tc, new Vector3(0.88f, 1.5f, 0f), new Vector3(0.05f, 1.2f, 0.5f), DarkWood, 0f, false, "SideR");
            Text(tc, "STATE CHAMPIONS 1998", new Vector3(0f, 2.35f, 0.1f), 180f, 0.22f, Gold);

            // water fountain
            var wf = Group("Water Fountain", props);
            wf.localPosition = Layout.Fountain;
            Box(wf, new Vector3(0f, 0.45f, 0f), new Vector3(0.6f, 0.9f, 0.45f), Metal, ToonMaterials.OutlineThin, true, "Body");
            Box(wf, new Vector3(0f, 0.93f, 0.05f), new Vector3(0.5f, 0.06f, 0.35f), new Color(0.8f, 0.85f, 0.9f), ToonMaterials.OutlineThin, false, "Bowl");
            Text(wf, "WATER", new Vector3(0f, 1.4f, 0f), 180f, 0.14f, new Color(0.1f, 0.3f, 0.6f));

            // janitor cart
            var jc = Group("Janitor Cart", props);
            jc.localPosition = Layout.JanitorCart;
            Box(jc, new Vector3(0f, 0.45f, 0f), new Vector3(0.9f, 0.7f, 0.5f), new Color(0.95f, 0.75f, 0.1f), ToonMaterials.OutlineThin, true, "Cart");
            CharacterVisuals.Prim(PrimitiveType.Cylinder, jc, new Vector3(-0.25f, 0.95f, 0f), new Vector3(0.32f, 0.15f, 0.32f), new Color(0.3f, 0.5f, 0.85f), ToonMaterials.OutlineThin);
            CharacterVisuals.Prim(PrimitiveType.Cylinder, jc, new Vector3(0.38f, 1.2f, 0f), new Vector3(0.04f, 0.75f, 0.04f), DarkWood, 0.006f);

            // bake sale table
            var bs = Group("Bake Sale", props);
            bs.localPosition = Layout.BakeSale;
            Box(bs, new Vector3(0f, 0.37f, 0f), new Vector3(1.6f, 0.74f, 0.7f), new Color(0.95f, 0.95f, 0.95f), ToonMaterials.OutlineThin, true, "Table");
            for (int i = 0; i < 5; i++)
                CharacterVisuals.Prim(PrimitiveType.Sphere, bs, new Vector3(-0.6f + i * 0.22f, 0.82f, -0.12f), new Vector3(0.14f, 0.12f, 0.14f), i % 2 == 0 ? new Color(1f, 0.6f, 0.75f) : new Color(0.55f, 0.35f, 0.2f), 0.008f);
            Text(bs, "BAKE SALE", new Vector3(0f, 1.25f, 0f), 180f, 0.2f, new Color(0.9f, 0.3f, 0.5f));

            // teachers' lounge door at the east end
            Box(props, Layout.LoungeDoor + new Vector3(-0.02f, 1.1f, 0f), new Vector3(0.06f, 2.2f, 1.2f), DarkWood, ToonMaterials.OutlineThin, false, "Lounge Door");
            Text(props, "TEACHERS' LOUNGE", Layout.LoungeDoor + new Vector3(-0.1f, 2.5f, 0f), 90f, 0.18f, new Color(0.25f, 0.15f, 0.1f));

            // posters & signs
            Poster(new Vector3(-6f, 1.8f, Layout.CorrMinZ + 0.01f), 0f, new Vector2(1.2f, 0.8f), new Color(0.9f, 0.25f, 0.2f), "ZERO FUN\nPOLICY", Color.white);
            Poster(new Vector3(9f, 1.8f, Layout.CorrMinZ + 0.01f), 0f, new Vector2(1.4f, 0.8f), new Color(0.98f, 0.85f, 0.3f), "GO HORNETS!", new Color(0.2f, 0.15f, 0.1f));
            Poster(new Vector3(-21.89f, 1.8f, 0f), 90f, new Vector2(1.8f, 1f), new Color(0.15f, 0.25f, 0.5f), "HELMSWORTH HIGH\nHome of the Hornets", Gold);
            Poster(new Vector3(0f, 2.2f, Layout.CorrMaxZ - Layout.WallT / 2f - 0.01f), 180f, new Vector2(1.6f, 0.6f), new Color(0.9f, 0.9f, 0.85f), "NO RUNNING\nIN THE HALLS", new Color(0.7f, 0.1f, 0.1f));
            Text(props, "ROOM 104 · HEALTH & P.E.\nCOACH HAMMOND", new Vector3(Layout.ADoorX, 2.7f, Layout.CorrMaxZ - Layout.WallT / 2f - 0.02f), 0f, 0.16f, new Color(0.15f, 0.1f, 0.1f));
            Text(props, "ROOM 108 · HOMEROOM", new Vector3(Layout.BDoorX, 2.7f, Layout.CorrMaxZ - Layout.WallT / 2f - 0.02f), 0f, 0.16f, new Color(0.15f, 0.1f, 0.1f));
        }

        // ---------------- rooms ----------------

        void RoomShell(float minX, float maxX, Color wall, Color floorColor, string name)
        {
            float cx = (minX + maxX) / 2f, cz = (Layout.RoomMinZ + Layout.RoomMaxZ) / 2f;
            Box(geo, new Vector3(cx, -0.05f, cz), new Vector3(maxX - minX, 0.1f, Layout.RoomMaxZ - Layout.RoomMinZ), floorColor, 0f, true, name + " Floor");
            WallZ(minX - Layout.WallT / 2f, Layout.RoomMinZ, Layout.RoomMaxZ + Layout.WallT, wall);
            WallZ(maxX + Layout.WallT / 2f, Layout.RoomMinZ, Layout.RoomMaxZ + Layout.WallT, wall);
            WallX(Layout.RoomMaxZ + Layout.WallT / 2f, minX - Layout.WallT, maxX + Layout.WallT, wall);
            // inner face of the corridor wall, painted in the room colour
            Box(geo, new Vector3(cx, 2.7f, Layout.RoomMinZ + Layout.WallT / 2f + 0.005f), new Vector3(maxX - minX, 0.6f, 0.01f), wall, 0f, false, "Trim");
        }

        void BuildRoom104()
        {
            RoomShell(Layout.AMinX, Layout.AMaxX, RoomWallA, Wood, "Room 104");
            var r = Group("Room 104", props);
            foreach (float z in Layout.DeskRowsZ)
                foreach (float x in Layout.DeskColsA)
                    Desk(r, new Vector3(x, 0f, z), new Color(0.85f, 0.7f, 0.45f));

            // board
            Box(r, Layout.BoardA + new Vector3(0f, 1.6f, -0.05f), new Vector3(4.4f, 1.5f, 0.06f), Board, ToonMaterials.OutlineThin, false, "Board");
            Text(r, "PUSH-UPS = LOVE\nCARDIO IS LIFE", Layout.BoardA + new Vector3(0f, 1.65f, -0.1f), 0f, 0.24f, Color.white);

            // coach desk (the shaker and chair are prank spots, built later)
            Box(r, Layout.CoachDesk + new Vector3(0f, 0.38f, 0f), new Vector3(2f, 0.76f, 0.8f), DarkWood, ToonMaterials.OutlineThin, true, "Coach Desk");

            // mirror corner with dumbbells
            Box(r, Layout.Mirror + new Vector3(0.02f, 0f, 0f), new Vector3(0.04f, 1.7f, 1.1f), Gold, ToonMaterials.OutlineThin, false, "Mirror Frame");
            Box(r, Layout.Mirror + new Vector3(0.05f, 0f, 0f), new Vector3(0.02f, 1.55f, 0.95f), new Color(0.75f, 0.9f, 1f), 0f, false, "Mirror Glass");
            Text(r, "LOOKIN' GOOD, COACH", Layout.Mirror + new Vector3(0.08f, 1.0f, 0f), -90f, 0.12f, Gold);
            Box(r, new Vector3(-17.4f, 0.15f, 13.5f), new Vector3(0.6f, 0.3f, 0.9f), new Color(0.2f, 0.2f, 0.25f), ToonMaterials.OutlineThin, true, "Dumbbell Rack");
            for (int i = 0; i < 3; i++)
                CharacterVisuals.Prim(PrimitiveType.Cylinder, r, new Vector3(-17.4f, 0.38f, 13.2f + i * 0.3f), new Vector3(0.14f, 0.2f, 0.14f), new Color(0.15f, 0.15f, 0.18f), 0.008f, euler: new Vector3(0f, 0f, 90f));

            Poster(new Vector3(-2.11f, 1.8f, 9f), -90f, new Vector2(1.4f, 1f), new Color(0.2f, 0.35f, 0.7f), "NO PAIN\nNO GAIN", Color.white);
            Poster(new Vector3(-14f, 1.9f, Layout.RoomMaxZ - 0.01f), 180f, new Vector2(1.2f, 0.9f), new Color(0.9f, 0.5f, 0.15f), "HORNETS\n1998", Color.white);
        }

        void BuildRoom108()
        {
            RoomShell(Layout.BMinX, Layout.BMaxX, RoomWallB, new Color(0.6f, 0.62f, 0.7f), "Room 108");
            var r = Group("Room 108", props);
            foreach (float z in Layout.DeskRowsZ)
                foreach (float x in Layout.DeskColsB)
                {
                    bool mine = Mathf.Approximately(x, Layout.PlayerSeat.x) && Mathf.Approximately(z, Layout.DeskRowsZ[1]);
                    Desk(r, new Vector3(x, 0f, z), mine ? new Color(0.35f, 0.75f, 0.95f) : new Color(0.85f, 0.7f, 0.45f));
                }
            Text(r, "YOUR DESK", new Vector3(Layout.PlayerSeat.x, 1.2f, Layout.DeskRowsZ[1] + 0.3f), 0f, 0.12f, new Color(0.1f, 0.3f, 0.6f));

            Box(r, Layout.BoardB + new Vector3(0f, 1.6f, -0.05f), new Vector3(4.4f, 1.5f, 0.06f), Board, ToonMaterials.OutlineThin, false, "Board");
            Text(r, "SUBSTITUTE TEACHER\nIS LATE. READ CH. 4", Layout.BoardB + new Vector3(0f, 1.65f, -0.1f), 0f, 0.2f, Color.white);
            Box(r, Layout.TeacherDeskB + new Vector3(0f, 0.38f, 0f), new Vector3(2f, 0.76f, 0.8f), DarkWood, ToonMaterials.OutlineThin, true, "Teacher Desk");

            // art shelf (superglue) and lost & found box (rubber duck)
            Box(r, Layout.ShelfB + new Vector3(0f, 0.6f, 0f), new Vector3(0.5f, 1.2f, 1.6f), Wood, ToonMaterials.OutlineThin, true, "Art Shelf");
            for (int i = 0; i < 4; i++)
                Box(r, Layout.ShelfB + new Vector3(0f, 1.3f, -0.6f + i * 0.4f), new Vector3(0.3f, 0.2f, 0.25f), new Color(0.3f + i * 0.15f, 0.5f, 0.8f - i * 0.1f), 0.008f, false, "Supplies");
            Box(r, Layout.LostAndFound + new Vector3(0f, 0.3f, 0f), new Vector3(0.8f, 0.6f, 0.6f), new Color(0.75f, 0.6f, 0.4f), ToonMaterials.OutlineThin, true, "Lost & Found");
            Text(r, "LOST & FOUND", Layout.LostAndFound + new Vector3(0f, 0.3f, -0.31f), 0f, 0.09f, new Color(0.2f, 0.1f, 0.05f));

            Poster(new Vector3(2.11f, 1.8f, 9f), 90f, new Vector2(1.4f, 1f), new Color(0.35f, 0.7f, 0.45f), "READING IS\nCOOL (REALLY)", Color.white);

            // the space between the two rooms is a closed janitor's closet: roof it over
            Box(geo, new Vector3(0f, Layout.WallH + 0.05f, 9f), new Vector3(4f, 0.1f, 12.2f), new Color(0.35f, 0.33f, 0.38f), 0f, false, "Closet Roof");
        }

        // ---------------- pranks & items ----------------

        GameObject Hint(Transform parent, Vector3 localPos, float size = 0.7f)
        {
            var h = CharacterVisuals.Prim(PrimitiveType.Cylinder, parent, localPos, new Vector3(size, 0.01f, size), HintYellow, 0f, false, "Hint");
            h.SetActive(false);
            return h;
        }

        PrankSpot Spot(string name, Vector3 pos, string title, string verb, ItemType item, CoachAction trigger, string node,
            PrankReaction reaction, string line, string feed)
        {
            var go = new GameObject("Prank: " + title);
            go.transform.SetParent(props, false);
            go.transform.localPosition = pos;
            go.layer = Layout.CharacterLayer;
            var s = go.AddComponent<PrankSpot>();
            s.title = title; s.armVerb = verb; s.required = item; s.trigger = trigger; s.node = node;
            s.reaction = reaction; s.reactionLine = line; s.feedText = feed; s.damage = 20f;
            s.radius = 1.6f;
            return s;
        }

        void BuildPrankSpots()
        {
            // 1. Mirror of truth: draw a bald spot on the coach's mirror
            var mirror = Spot("mirror", Layout.Mirror + new Vector3(0.6f, -0.6f, 0f), "Зеркало правды", "нарисовать маркером лысину на зеркале",
                ItemType.Marker, CoachAction.AdmireMirror, "aMirror", PrankReaction.BaldMirror,
                "ЧТО?! Где мои волосы?! Я ЛЫСЕЮ?!", "Тренер 10 минут щупал голову у зеркала. Лысина нарисована маркером :)");
            var scribble = new GameObject("Scribble").transform;
            scribble.SetParent(mirror.transform, false);
            scribble.localPosition = new Vector3(-0.53f, 0.75f, 0f);
            CharacterVisuals.Prim(PrimitiveType.Sphere, scribble, Vector3.zero, new Vector3(0.01f, 0.32f, 0.42f), new Color(0.95f, 0.85f, 0.75f), 0f);
            CharacterVisuals.Prim(PrimitiveType.Cube, scribble, new Vector3(0f, 0.17f, 0f), new Vector3(0.012f, 0.03f, 0.36f), CharacterVisuals.Ink, 0f);
            CharacterVisuals.Prim(PrimitiveType.Cube, scribble, new Vector3(0f, -0.25f, 0f), new Vector3(0.012f, 0.02f, 0.3f), CharacterVisuals.Ink, 0f);
            scribble.gameObject.SetActive(false);
            mirror.armedVisual = scribble.gameObject;
            mirror.hintVisual = Hint(mirror.transform, new Vector3(0f, -0.94f, 0f), 1f);

            // 2. Hot shake: hot sauce in the protein shaker
            var shake = Spot("shake", Layout.Shaker, "Острый коктейль", "вылить острый соус в протеиновый шейкер",
                ItemType.HotSauce, CoachAction.DrinkShake, "aChair", PrankReaction.HotShake,
                "А-А-А! ГОРИТ! ВОДЫ-Ы-Ы!", "Тренер выпил протеин с острым соусом и побил рекорд школы в беге до фонтанчика.");
            CharacterVisuals.Prim(PrimitiveType.Cylinder, shake.transform, new Vector3(0f, 0.12f, 0f), new Vector3(0.12f, 0.12f, 0.12f), new Color(0.3f, 0.6f, 0.95f), 0.008f, name: "Shaker");
            var sauce = CharacterVisuals.Prim(PrimitiveType.Cylinder, shake.transform, new Vector3(0f, 0.26f, 0f), new Vector3(0.125f, 0.03f, 0.125f), Items.Tint(ItemType.HotSauce), 0.008f, name: "Sauce Lid");
            sauce.SetActive(false);
            shake.armedVisual = sauce;
            shake.hintVisual = Hint(shake.transform, new Vector3(0f, 0.005f, 0f), 0.4f);

            // 3. Sticky throne: superglue on the coach's chair
            var chair = Spot("chair", Layout.CoachChair, "Липкий трон", "намазать суперклеем стул тренера",
                ItemType.Superglue, CoachAction.Sit, "aChair", PrankReaction.StuckChair,
                "Э-э... Я ПРИЛИП! Кто это сделал?!", "Тренер полурока ходил со стулом на штанах. #прилип");
            var chairModel = BuildChair(chair.transform, Vector3.zero, new Color(0.25f, 0.35f, 0.75f), 1.1f, false);
            chairModel.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var glue = CharacterVisuals.Prim(PrimitiveType.Cylinder, chairModel.transform, new Vector3(0f, 0.475f, 0f), new Vector3(0.3f, 0.005f, 0.3f), Items.Tint(ItemType.Superglue), 0f, name: "Glue");
            glue.SetActive(false);
            chair.armedVisual = glue;
            chair.consumeOnFire = chairModel;
            chair.hintVisual = Hint(chair.transform, new Vector3(0f, 0.01f, 0f), 0.9f);

            // 4. Slippery fountain: soap on the floor by the water fountain
            var fountainPos = new Vector3(Layout.Fountain.x, 0f, -1.95f);
            var soap = Spot("fountain", fountainPos, "Скользкий фонтанчик", "разлить мыло на пол у фонтанчика",
                ItemType.Soap, CoachAction.DrinkFountain, "fFount", PrankReaction.Slip,
                "У-У-О-О-О! *БУМ* ...Кто намылил пол?!", "Тренер исполнил тройной тулуп у фонтанчика. Судьи ставят 10/10.");
            var puddle = new GameObject("Soap Puddle");
            puddle.transform.SetParent(soap.transform, false);
            CharacterVisuals.Prim(PrimitiveType.Cylinder, puddle.transform, new Vector3(0f, 0.01f, 0f), new Vector3(1.3f, 0.005f, 1f), new Color(0.75f, 0.95f, 1f), 0f);
            for (int i = 0; i < 6; i++)
                CharacterVisuals.Prim(PrimitiveType.Sphere, puddle.transform, new Vector3(Mathf.Cos(i) * 0.4f, 0.04f, Mathf.Sin(i * 1.7f) * 0.3f), Vector3.one * (0.06f + 0.02f * (i % 3)), Color.white, 0.004f);
            puddle.SetActive(false);
            soap.armedVisual = puddle;
            soap.consumeOnFire = puddle;
            soap.hintVisual = Hint(soap.transform, new Vector3(0f, 0.008f, 0f), 1.2f);

            // 5. Duck of champions: swap the 1998 trophy for a rubber duck
            var trophyPos = Layout.TrophyCase + new Vector3(0f, 0.9f, 0.05f);
            var trophy = Spot("trophy", trophyPos, "Кубок-утёнок", "подменить кубок 1998 года резиновой уточкой",
                ItemType.RubberDuck, CoachAction.AdmireTrophy, "tTrophy", PrankReaction.DuckTrophy,
                "Мой кубок... превратился в УТКУ?!", "Кубок чемпионов 1998 года превратился в уточку. Тренер в шоке.");
            var cup = new GameObject("Trophy");
            cup.transform.SetParent(trophy.transform, false);
            CharacterVisuals.Prim(PrimitiveType.Cylinder, cup.transform, new Vector3(0f, 0.05f, 0f), new Vector3(0.3f, 0.05f, 0.3f), DarkWood, 0.008f);
            CharacterVisuals.Prim(PrimitiveType.Cylinder, cup.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.07f, 0.15f, 0.07f), Gold, 0.008f);
            CharacterVisuals.Prim(PrimitiveType.Sphere, cup.transform, new Vector3(0f, 0.52f, 0f), new Vector3(0.34f, 0.3f, 0.34f), Gold, 0.01f);
            CharacterVisuals.Prim(PrimitiveType.Cylinder, cup.transform, new Vector3(-0.2f, 0.55f, 0f), new Vector3(0.12f, 0.02f, 0.12f), Gold, 0.006f, euler: new Vector3(0f, 0f, 90f));
            CharacterVisuals.Prim(PrimitiveType.Cylinder, cup.transform, new Vector3(0.2f, 0.55f, 0f), new Vector3(0.12f, 0.02f, 0.12f), Gold, 0.006f, euler: new Vector3(0f, 0f, 90f));
            var duck = CharacterVisuals.BuildItemVisual(ItemType.RubberDuck, trophy.transform, 3f);
            duck.SetActive(false);
            trophy.normalVisual = cup;
            trophy.armedVisual = duck;
            trophy.hintVisual = Hint(trophy.transform, new Vector3(0f, 0.005f, 0f), 0.5f);
        }

        void Pickup(ItemType type, Vector3 pos)
        {
            var go = new GameObject("Item: " + Items.Name(type));
            go.transform.SetParent(props, false);
            go.transform.localPosition = pos;
            go.layer = Layout.CharacterLayer;
            var p = go.AddComponent<ItemPickup>();
            p.type = type;
            p.radius = 1.6f;
            CharacterVisuals.BuildItemVisual(type, go.transform, 1.5f);
        }

        void BuildItems()
        {
            Pickup(ItemType.Marker, Layout.TeacherDeskB + new Vector3(-0.6f, 0.8f, 0f));
            Pickup(ItemType.HallPass, Layout.TeacherDeskB + new Vector3(0.6f, 0.8f, 0f));
            Pickup(ItemType.Superglue, Layout.ShelfB + new Vector3(0f, 1.25f, 0f) + new Vector3(-0.1f, 0f, 0.65f));
            Pickup(ItemType.RubberDuck, Layout.LostAndFound + new Vector3(0f, 0.65f, 0f));
            Pickup(ItemType.HotSauce, Layout.BakeSale + new Vector3(0.55f, 0.76f, 0.05f));
            Pickup(ItemType.Soap, Layout.JanitorCart + new Vector3(0.1f, 0.82f, 0f));
        }

        // ---------------- characters ----------------

        CoachAI BuildCoach(WaypointGraph graph)
        {
            var go = new GameObject("Coach Hammond");
            go.transform.SetParent(root, false);
            go.layer = Layout.CharacterLayer;
            go.transform.position = graph.Pos("tTrophy");
            go.transform.rotation = Quaternion.LookRotation(Vector3.back);
            var coach = go.AddComponent<CoachAI>();
            coach.Init(graph);
            return coach;
        }

        void BuildStudents()
        {
            var g = Group("Students");
            int seed = 0;
            var seatsA = new List<Vector3>();
            foreach (float z in Layout.DeskRowsZ) foreach (float x in Layout.DeskColsA) seatsA.Add(new Vector3(x, 0f, z));
            var seatsB = new List<Vector3>();
            foreach (float z in Layout.DeskRowsZ)
                foreach (float x in Layout.DeskColsB)
                    if (!(Mathf.Approximately(x, Layout.PlayerSeat.x) && Mathf.Approximately(z, Layout.DeskRowsZ[1])))
                        seatsB.Add(new Vector3(x, 0f, z));

            void Make(Vector3 desk, float doorX)
            {
                var go = new GameObject("Student " + seed);
                go.transform.SetParent(g, false);
                go.layer = Layout.CharacterLayer;
                var s = go.AddComponent<Student>();
                s.seed = seed++;
                float walkZ = desk.z - 1.15f;
                s.seatPath = new List<Vector3>
                {
                    new Vector3(doorX, 0f, 0f),
                    new Vector3(doorX, 0f, 3.0f),
                    new Vector3(doorX, 0f, 4.3f),
                    new Vector3(doorX, 0f, walkZ),
                    new Vector3(desk.x, 0f, walkZ),
                    new Vector3(desk.x, 0f, desk.z - 0.6f),
                };
                s.PlaceInCorridor();
            }

            for (int i = 0; i < Mathf.Min(studentsInRoom104, seatsA.Count); i++) Make(seatsA[i], Layout.ADoorX);
            for (int i = 0; i < Mathf.Min(studentsInRoom108, seatsB.Count); i++) Make(seatsB[(i * 5) % seatsB.Count], Layout.BDoorX);
        }

        PlayerController BuildPlayer(out ThirdPersonCamera cam)
        {
            var go = new GameObject("Player");
            go.transform.SetParent(root, false);
            go.layer = Layout.CharacterLayer;
            go.transform.SetPositionAndRotation(new Vector3(12f, 0.02f, -0.8f), Quaternion.LookRotation(Vector3.left));
            go.AddComponent<CharacterController>();
            var player = go.AddComponent<PlayerController>();

            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(root, false);
            var camera = camGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 200f;
            camGo.AddComponent<AudioListener>();
            cam = camGo.AddComponent<ThirdPersonCamera>();
            cam.target = player;
            cam.yaw = -90f;
            player.cameraTransform = camGo.transform;

            // show Leo in the menu background until a hero is chosen
            player.SetHero(Hero.Leo);
            return player;
        }
    }
}
