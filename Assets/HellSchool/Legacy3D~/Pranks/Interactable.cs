using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>Anything the player can press E on.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();

        public float radius = 1.7f;

        /// <summary>Where the distance is measured from (defaults to the object's position).</summary>
        public virtual Vector3 Point => transform.position;

        protected virtual void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        protected virtual void OnDisable() { All.Remove(this); }

        /// <summary>Text for the on-screen prompt, or null if there is nothing to do here right now.</summary>
        public abstract string GetPrompt(PlayerController player);

        /// <summary>True if pressing E would do something.</summary>
        public abstract bool CanInteract(PlayerController player);

        public abstract void Interact(PlayerController player);
    }
}
