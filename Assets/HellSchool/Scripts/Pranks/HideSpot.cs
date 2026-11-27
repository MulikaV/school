using UnityEngine;

namespace HellSchool
{
    /// <summary>A locker the player can climb into. While inside, nobody can see you.</summary>
    public class HideSpot : Interactable
    {
        [Tooltip("Direction the locker door faces (into the corridor).")]
        public Vector3 facing = Vector3.forward;

        public Vector3 InsidePosition => new Vector3(transform.position.x, 0f, transform.position.z);
        public Vector3 PeekCameraPosition => transform.position + facing.normalized * 0.15f + Vector3.up * 1.55f;

        public override bool CanInteract(PlayerController player) => !player.Hidden;

        public override string GetPrompt(PlayerController player)
        {
            return player.Hidden ? null : "E — спрятаться в шкафчике";
        }

        public override void Interact(PlayerController player)
        {
            if (!player.Hidden) player.EnterHide(this);
        }
    }
}
