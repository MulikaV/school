using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Two inventory slots, arming one of them and aiming: an arc from the player to the pointer
    /// (at most <see cref="MaxRange"/> cells) and the noise circle at the target.
    /// Press on the map and release to use the item. Kept after a catch.
    /// </summary>
    public class PlayerItems : MonoBehaviour
    {
        public const int SlotCount = 2;
        public const float MaxRange = 6f;
        const float WallMargin = 0.3f;
        const int ArcPoints = 17;
        const int CirclePoints = 48;

        readonly ItemKind?[] slots = new ItemKind?[SlotCount];
        /// <summary>Armed slot index, or -1.</summary>
        public int Armed { get; private set; } = -1;
        public bool IsArmed => Armed >= 0;

        PlayerController2D player;
        LevelBuilder2D level;
        GameManager2D gm;
        LineRenderer arc, circle;
        Material lineMaterial;
        bool pressing;

        public ItemKind? Slot(int index) => slots[index];

        public void Init(PlayerController2D controller, LevelBuilder2D builder)
        {
            player = controller;
            level = builder;
            lineMaterial = new Material(Shader.Find("Sprites/Default"));
            arc = NewLine("AimArc", ArcPoints, false, 0.08f);
            circle = NewLine("AimNoise", CirclePoints, true, 0.05f);
            gm = GameManager2D.Instance;
            if (gm != null) gm.PlayerCaught += CancelArm;
        }

        void OnDestroy()
        {
            if (gm != null) gm.PlayerCaught -= CancelArm;
            if (arc != null) Destroy(arc.gameObject);
            if (circle != null) Destroy(circle.gameObject);
            if (lineMaterial != null) Destroy(lineMaterial);
        }

        LineRenderer NewLine(string lineName, int points, bool loop, float width)
        {
            var go = new GameObject(lineName);
            go.transform.SetParent(level.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.useWorldSpace = true;
            line.loop = loop;
            line.positionCount = points;
            line.startWidth = line.endWidth = width;
            line.startColor = line.endColor = new Color(1f, 1f, 1f, 0.75f);
            line.sortingOrder = SortingOrders.Aim;
            line.enabled = false;
            return line;
        }

        public bool TryAdd(ItemKind kind)
        {
            for (int i = 0; i < SlotCount; i++)
                if (!slots[i].HasValue)
                {
                    slots[i] = kind;
                    return true;
                }
            return false;
        }

        public bool Has(ItemKind kind) => System.Array.IndexOf(slots, kind) >= 0;

        /// <summary>Removes one item of the kind (used by the Action button); false if there is none.</summary>
        public bool Consume(ItemKind kind)
        {
            int i = System.Array.IndexOf(slots, kind);
            if (i < 0) return false;
            slots[i] = null;
            if (Armed == i) CancelArm();
            return true;
        }

        /// <summary>Arms a filled slot; the same slot again cancels.</summary>
        public void ToggleArm(int index)
        {
            if (gm != null && gm.InputBlocked) return;
            pressing = false;
            if (index == Armed || !slots[index].HasValue || player.IsHidden) Armed = -1;
            else Armed = index;
        }

        public void CancelArm()
        {
            Armed = -1;
            pressing = false;
        }

        /// <summary>Called by the player controller while armed, instead of tap-to-move.</summary>
        public void HandlePointer()
        {
            if (!IsArmed) return;
            if (GameInput.PointerDown && !Hud2D.IsOverUi(GameInput.PointerScreenPosition)) pressing = true;
            if (!pressing || !GameInput.PointerUp) return;

            pressing = false;
            if (Hud2D.IsOverUi(GameInput.PointerScreenPosition)) return; // released over a button: no throw
            var kind = slots[Armed].Value;
            var cell = level.WorldToCell(AimPoint());
            if (ItemUse.TryUse(kind, cell, player))
            {
                slots[Armed] = null;
                Armed = -1;
            }
            else
            {
                var interaction = GetComponent<PlayerInteraction>();
                if (interaction != null) interaction.Say(ItemUse.Refusal ?? "Здесь это не сработает");
                Armed = -1;
            }
        }

        // Stops the aim just before the first wall between the player and the point. A tall prop that is
        // aimed at itself (the trophy case) stays a valid target.
        Vector2 ClampToWalls(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.01f) return to;
            Vector2 dir = d / dist;
            float wall = level.WallDistance(from, dir, dist);
            if (wall >= dist) return to;
            Vector2Int target = level.WorldToCell(to);
            if (LevelMap.At(target.x, target.y) != '#' && level.WorldToCell(from + dir * (wall + 0.01f)) == target) return to;
            return from + dir * Mathf.Max(0f, wall - WallMargin);
        }

        // World point under the pointer, clamped to the range and by walls. Without a pointer (touch screen, no finger) ahead of the player.
        Vector2 AimPoint()
        {
            Vector2 from = player.Position;
            var cam = Camera.main;
            Vector2 offset = player.Facing * 3f;
            if (cam != null && GameInput.HasPointer)
            {
                Vector2 screen = GameInput.PointerScreenPosition;
                if (!Hud2D.IsOverUi(screen))
                {
                    Vector3 w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
                    offset = new Vector2(w.x, w.y) - from;
                }
            }
            float range = IsArmed ? ItemDefinition.Get(slots[Armed].Value).UseRange : MaxRange;
            return ClampToWalls(from, from + Vector2.ClampMagnitude(offset, range));
        }

        void Update()
        {
            if (level == null || (gm != null && gm.InputBlocked)) return;
            if (GameInput.Slot1) ToggleArm(0);
            if (GameInput.Slot2) ToggleArm(1);
            if (IsArmed && GameInput.SecondaryDown) CancelArm();
        }

        void LateUpdate()
        {
            if (arc == null) return;
            bool show = IsArmed;
            float radius = show ? ItemDefinition.Get(slots[Armed].Value).NoiseRadius : 0f;
            arc.enabled = show;
            circle.enabled = show && radius > 0f;
            if (!show) return;

            Vector2 from = player.Position;
            Vector2 to = AimPoint();
            float height = Mathf.Min(1.2f, Vector2.Distance(from, to) * 0.25f);
            for (int i = 0; i < ArcPoints; i++)
            {
                float t = i / (float)(ArcPoints - 1);
                Vector2 p = Vector2.Lerp(from, to, t) + Vector2.up * (4f * height * t * (1f - t));
                arc.SetPosition(i, p);
            }
            for (int i = 0; i < CirclePoints; i++)
            {
                float a = i * Mathf.PI * 2f / CirclePoints;
                circle.SetPosition(i, to + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
        }
    }
}
