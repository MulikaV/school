using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>What the coach is doing at a spot. Pranks fire when he starts the matching action.</summary>
    public enum CoachAction { None, Teach, Sit, DrinkShake, AdmireMirror, DrinkFountain, AdmireTrophy, LookAround, HallCheck, Wait }

    public enum PrankReaction { BaldMirror, HotShake, StuckChair, Slip, DuckTrophy }

    /// <summary>
    /// A place where a prank can be set up with the right item. It stays armed
    /// until the coach performs the trigger action at the same waypoint.
    /// </summary>
    public class PrankSpot : Interactable
    {
        public static readonly List<PrankSpot> Spots = new List<PrankSpot>();

        public string title;
        public string armVerb;
        public ItemType required;
        public CoachAction trigger;
        public string node;
        public float damage = 20f;
        public PrankReaction reaction;
        public string reactionLine;
        public string feedText;
        public GameObject armedVisual;
        public GameObject hintVisual;
        public GameObject normalVisual;
        [Tooltip("Hidden when the prank fires (e.g. the soap puddle, the chair that sticks to the coach).")]
        public GameObject consumeOnFire;

        public bool Armed { get; private set; }
        public bool Used { get; private set; }

        void Awake() { Spots.Add(this); }
        void OnDestroy() { Spots.Remove(this); }

        void Update()
        {
            if (hintVisual != null)
            {
                var p = GameManager.I != null ? GameManager.I.Player : null;
                bool show = p != null && !Armed && !Used && p.Held == required;
                if (hintVisual.activeSelf != show) hintVisual.SetActive(show);
                if (show) hintVisual.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 4f) * 0.08f);
            }
        }

        public override bool CanInteract(PlayerController player) => !Armed && !Used && !player.Hidden && player.Held == required;

        public override string GetPrompt(PlayerController player)
        {
            if (Used || player.Hidden) return null;
            if (Armed) return $"{title}: ловушка готова, жди тренера";
            if (player.Held == required) return $"E — {armVerb}";
            return $"{title}: нужен предмет «{Items.Name(required)}»";
        }

        public override void Interact(PlayerController player)
        {
            if (!CanInteract(player)) return;
            var coach = GameManager.I != null ? GameManager.I.Coach : null;
            if (coach != null && coach.CanSeePlayerNow())
            {
                coach.CatchPlayer("Тренер застукал тебя с поличным!");
                return;
            }
            Armed = true;
            player.ConsumeHeld();
            if (armedVisual != null) armedVisual.SetActive(true);
            if (normalVisual != null) normalVisual.SetActive(false);
            Sfx.Arm();
            NoiseSystem.Emit(transform.position, 3f, NoiseKind.Prank);
            GameManager.I?.Toast($"Ловушка «{title}» готова. Жди, когда тренер сюда подойдёт.");
        }

        /// <summary>Called by the coach. Returns the spot that fires, if any.</summary>
        public static PrankSpot TryFire(string node, CoachAction action)
        {
            foreach (var s in Spots)
            {
                if (s.Armed && !s.Used && s.node == node && s.trigger == action)
                {
                    s.Armed = false;
                    s.Used = true;
                    return s;
                }
            }
            return null;
        }

        public static int UsedCount
        {
            get { int n = 0; foreach (var s in Spots) if (s.Used) n++; return n; }
        }
    }
}
