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

        protected virtual void OnEnable() => Registry.Add(this);
        protected virtual void OnDisable() => Registry.Remove(this);
    }
}
