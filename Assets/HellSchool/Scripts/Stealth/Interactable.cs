using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Anything the "Action" button can work with. <see cref="PlayerInteraction"/> picks the nearest one
    /// that <see cref="CanInteract"/>. New kinds (traps, fire alarm, ...) only need to derive from this.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        static readonly List<Interactable> Registry = new List<Interactable>();

        // Both devices of a network game create the same objects in the same order, so the numbers match.
        static readonly List<Interactable> Numbered = new List<Interactable>();
        /// <summary>1, 2, 3... in the order of creation within the level.</summary>
        public int NetId { get; private set; }
        /// <summary>Every interactable of the level, also the ones switched off right now.</summary>
        public static IReadOnlyList<Interactable> AllNumbered => Numbered;

        /// <summary>Called before a level is built.</summary>
        public static void ForgetNumbers() => Numbered.Clear();

        /// <summary>Null for 0 and for numbers that do not exist.</summary>
        public static Interactable ById(int id) => id > 0 && id <= Numbered.Count ? Numbered[id - 1] : null;

        /// <summary>All enabled interactables of the level.</summary>
        public static IReadOnlyList<Interactable> All => Registry;

        public Vector2 Position => transform.position;

        /// <summary>Text of the action button.</summary>
        public abstract string ActionLabel { get; }
        /// <summary>Hints with the same id are shown only once; null = no hint.</summary>
        public abstract string HintId { get; }
        /// <summary>Hint above the player; <paramref name="key"/> is how the player presses "Action".</summary>
        public abstract string HintText(string key);

        public virtual bool CanInteract(PlayerInteraction who) => true;
        public abstract void Interact(PlayerInteraction who);

        /// <summary>True when the client may do it without asking the host.</summary>
        public virtual bool RunsOnClient => false;

        /// <summary>One byte the host sends to the client: usually "is still there".</summary>
        public virtual byte NetState
        {
            get => gameObject.activeSelf ? (byte)1 : (byte)0;
            set
            {
                if (gameObject.activeSelf != (value != 0)) gameObject.SetActive(value != 0);
            }
        }

        protected virtual void OnEnable()
        {
            Registry.Add(this);
            if (NetId != 0) return;
            Numbered.Add(this);
            NetId = Numbered.Count;
        }
        protected virtual void OnDisable() => Registry.Remove(this);
    }
}
