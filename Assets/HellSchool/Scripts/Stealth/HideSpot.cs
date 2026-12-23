using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    public enum HideKind
    {
        // full: the player goes inside
        Locker,
        ToiletStall,
        // partial: automatic when standing next to the prop
        UnderDesk,
        PlantCover,
        CoatRack,
        // moving
        Crowd,
        CardboardBox,
    }

    /// <summary>
    /// A hiding place on a map cell. Full ones (locker, stall) are used with the Action button;
    /// partial ones (desk, plant, coat rack) are only looked up by <see cref="PlayerHiding"/>.
    /// Crowd and cardboard box are player states, not map objects.
    /// </summary>
    public class HideSpot : Interactable
    {
        static readonly Dictionary<Vector2Int, HideSpot> ByCell = new Dictionary<Vector2Int, HideSpot>();
        static readonly List<HideSpot> Full = new List<HideSpot>();

        public HideKind Kind { get; private set; }
        public Vector2Int Cell { get; private set; }
        public bool IsFull => Kind == HideKind.Locker || Kind == HideKind.ToiletStall;
        /// <summary>The player inside (full spots only), or null.</summary>
        public PlayerController2D Occupant
        {
            get
            {
                foreach (var player in PlayerController2D.All)
                    if (player.Hiding != null && player.Hiding.Spot == this) return player;
                return null;
            }
        }
        public bool IsOccupied => Occupant != null;
        /// <summary>Everybody hides on their own device; the other one only hears about it.</summary>
        public override bool RunsOnClient => true;

        /// <summary>Lockers and stalls of the level (the ones teachers can inspect).</summary>
        public static IReadOnlyList<HideSpot> FullSpots => Full;

        public static HideSpot At(Vector2Int cell) => ByCell.TryGetValue(cell, out var spot) ? spot : null;

        public void Init(HideKind kind, Vector2Int cell)
        {
            Kind = kind;
            Cell = cell;
            ByCell[cell] = this;
            if (IsFull) Full.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (ByCell.TryGetValue(Cell, out var spot) && spot == this) ByCell.Remove(Cell);
            Full.Remove(this);
        }

        public override bool CanInteract(PlayerInteraction who) => IsFull && !IsOccupied;

        public override string ActionLabel => "Спрятаться";

        public override string HintId => Kind.ToString();

        public override string HintText(string key) => HintFor(Kind, key);

        public static string HintFor(HideKind kind, string key)
        {
            switch (kind)
            {
                case HideKind.Locker: return key + " — спрятаться в шкафчике";
                case HideKind.ToiletStall: return key + " — закрыться в кабинке";
                case HideKind.UnderDesk: return "Встань у парты и замри — тебя не видно";
                case HideKind.PlantCover: return "Замри за цветком: он прикрывает только со своей стороны";
                case HideKind.CoatRack: return "У вешалок тебя не видно, пока не бежишь";
                case HideKind.Crowd: return "Иди шагом в толпе — тебя не заметят";
                default: return key + " — надеть коробку";
            }
        }

        public override void Interact(PlayerInteraction who)
        {
            if (IsFull) who.Hiding.Enter(this);
        }
    }
}
