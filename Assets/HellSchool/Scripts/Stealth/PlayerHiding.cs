using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// The player's hiding state: inside a locker / stall, partial cover, crowd, cardboard box.
    /// Also draws it: hidden or dimmed sprite, the box, the small "not seen" icon.
    ///
    /// Rules (see <see cref="CanBeSeenBy"/>):
    ///  - locker / stall: never seen;
    ///  - desk or table in a side-neighbour cell, standing still: not seen from further than 2 cells;
    ///  - potted plant in any of the 8 neighbour cells, standing still: not seen from further than 2 cells
    ///    by a teacher on the plant's side (angle player->teacher vs player->plant at most 60 degrees);
    ///  - coat rack in a side-neighbour cell, not running: not seen from further than 2 cells;
    ///  - 3+ students within 1.5 cells, not running: not seen by a calm teacher (suspicion 0, not chasing);
    ///  - cardboard box: not seen, except by a chasing teacher.
    /// </summary>
    public class PlayerHiding : MonoBehaviour
    {
        const float PartialCoverRange = 2f;
        const float PlantSideAngle = 60f;
        const float CrowdRadius = 1.5f;
        const int CrowdSize = 3;
        const float BoxMoveSpeed = 0.1f;

        static readonly Color DimColor = new Color(0.62f, 0.66f, 0.85f, 0.75f);
        static readonly Vector2Int[] Sides = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        /// <summary>Locker or stall the player is inside, or null.</summary>
        public HideSpot Spot { get; private set; }
        public bool WearingBox { get; private set; }
        /// <summary>The box is worn and actually moving.</summary>
        public bool BoxMoving => WearingBox && player.Velocity.magnitude > BoxMoveSpeed;

        PlayerController2D player;
        LevelBuilder2D level;
        BoxPickup box;
        SpriteRenderer bodyRenderer;
        GameObject shadow;
        SpriteRenderer boxRenderer;
        SpriteRenderer iconRenderer;
        GameManager2D gm;

        public void Init(PlayerController2D controller, LevelBuilder2D builder)
        {
            player = controller;
            level = builder;
            bodyRenderer = transform.Find("Body").GetComponent<SpriteRenderer>();
            var shadowTransform = transform.Find("Shadow");
            shadow = shadowTransform != null ? shadowTransform.gameObject : null;

            boxRenderer = NewChild("Box", new Vector3(0f, 0.25f, 0f), StealthSprites.Box);
            boxRenderer.transform.localScale = new Vector3(1.05f, 1.15f, 1f);
            iconRenderer = NewChild("HiddenIcon", new Vector3(0f, 1.15f, 0f), StealthSprites.CrossedEye);
            iconRenderer.sortingOrder = SortingOrders.Marker;

            gm = GameManager2D.Instance;
        }

        SpriteRenderer NewChild(string childName, Vector3 offset, Sprite sprite)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = offset;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.enabled = false;
            return sr;
        }

        // ---------------------------------------------------------------- full spots and box

        public void Enter(HideSpot spot)
        {
            if (Spot != null || WearingBox || spot == null || !spot.IsFull || spot.IsOccupied) return;

            // Who watches the player go in? Ask before the player disappears.
            var witnesses = new System.Collections.Generic.List<TeacherAI>();
            if (gm != null && !gm.SuspicionGrace && !NetSession.IsClient)
                foreach (var t in TeacherAI.All)
                    if (t.SeesPlayerNow(player)) witnesses.Add(t);

            Spot = spot;
            player.IsHidden = true;
            player.Halt();
            var items = GetComponent<PlayerItems>();
            if (items != null) items.CancelArm();

            foreach (var t in witnesses) t.InspectSpot(spot, true);
        }

        public void Exit()
        {
            Spot = null;
            player.IsHidden = false;
        }

        /// <summary>The partner's device says where they hide; on the host teachers may have seen it.</summary>
        public void SetRemoteSpot(HideSpot spot)
        {
            if (spot == Spot) return;
            if (Spot != null) Exit();
            // both went for the same locker: the host was first
            if (spot != null && NetSession.IsClient && spot.Occupant != null) spot.Occupant.Hiding.Exit();
            if (spot != null) Enter(spot);
        }

        /// <summary>Who wears the box is decided by the host; the box itself is shown and hidden by its own state.</summary>
        public void SetBoxFromHost(bool worn) => WearingBox = worn;

        public void WearBox(BoxPickup pickup)
        {
            if (Spot != null || WearingBox || pickup == null || !pickup.isActiveAndEnabled) return;
            box = pickup;
            WearingBox = true;
            box.gameObject.SetActive(false);
        }

        /// <summary>Takes the box off and leaves it where the player stands.</summary>
        public void RemoveBox()
        {
            if (!WearingBox) return;
            WearingBox = false;
            if (box == null) return;
            box.transform.position = player.Position;
            box.gameObject.SetActive(true);
            box = null; // the partner may wear it next
        }

        /// <summary>After a catch: out of any spot, box back to its own place.</summary>
        public void ResetForCatch()
        {
            Exit();
            WearingBox = false;
            if (box != null && !NetSession.IsClient)
            {
                box.Respawn();
                box = null;
            }
        }

        // ---------------------------------------------------------------- cover

        bool Running => player.IsRunning && player.IsMoving;

        Vector2Int Cell => level.WorldToCell(player.Position);

        bool SideNeighbourIs(HideKind kind)
        {
            Vector2Int cell = Cell;
            foreach (var side in Sides)
            {
                var spot = HideSpot.At(cell + side);
                if (spot != null && spot.Kind == kind) return true;
            }
            return false;
        }

        bool AtDesk => !player.IsMoving && SideNeighbourIs(HideKind.UnderDesk);
        bool AtRack => !Running && SideNeighbourIs(HideKind.CoatRack);
        bool InCrowd => !Running && StudentNPC.IsNear(player.Position, CrowdRadius) >= CrowdSize;

        /// <summary>A still player next to a plant; with <paramref name="from"/> set, only plants on that side count.</summary>
        bool BehindPlant(Vector2? from)
        {
            if (player.IsMoving) return false;
            Vector2Int cell = Cell;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    var spot = HideSpot.At(cell + new Vector2Int(dx, dy));
                    if (spot == null || spot.Kind != HideKind.PlantCover) continue;
                    if (!from.HasValue) return true;
                    Vector2 toPlant = spot.Position - player.Position;
                    Vector2 toTeacher = from.Value - player.Position;
                    if (Vector2.Angle(toPlant, toTeacher) <= PlantSideAngle) return true;
                }
            return false;
        }

        /// <summary>The cover that is active right now, or null.</summary>
        public HideKind? ActiveCover
        {
            get
            {
                if (level == null || player.IsDetained) return null;
                if (Spot != null) return Spot.Kind;
                if (WearingBox) return HideKind.CardboardBox;
                if (AtDesk) return HideKind.UnderDesk;
                if (BehindPlant(null)) return HideKind.PlantCover;
                if (AtRack) return HideKind.CoatRack;
                if (InCrowd) return HideKind.Crowd;
                return null;
            }
        }

        public bool IsConcealed => ActiveCover.HasValue;

        public bool CanBeSeenBy(TeacherAI teacher, float distance, Vector2 teacherPos)
        {
            if (level == null) return true;
            if (Spot != null || player.IsDetained) return false;
            bool chasing = teacher.CurrentState == TeacherAI.State.Chase;
            if (WearingBox) return chasing;
            if (InCrowd && !chasing && teacher.SuspicionOf(player) <= 0.001f) return false;
            if (distance <= PartialCoverRange) return true;
            return !(AtDesk || AtRack || BehindPlant(teacherPos));
        }

        // ---------------------------------------------------------------- visuals

        void LateUpdate()
        {
            if (level == null) return;
            var cover = ActiveCover;
            bool inside = Spot != null;

            bodyRenderer.enabled = !inside;
            if (shadow != null) shadow.SetActive(!inside);
            bodyRenderer.color = cover.HasValue ? DimColor : Color.white;

            // crouching: a squashed sprite
            bool low = player.IsCrouching;
            bodyRenderer.transform.localScale = new Vector3(1f, low ? 0.82f : 1f, 1f);
            bodyRenderer.transform.localPosition = new Vector3(0f, low ? -0.06f : 0f, 0f);

            boxRenderer.enabled = WearingBox;
            boxRenderer.sortingOrder = SortingOrders.Character(transform.position.y) + 1;
            iconRenderer.enabled = cover.HasValue && !inside;
        }
    }
}
