using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// An item lying somewhere in the school. Taking it hides the pickup;
    /// if the player loses the item (caught, swapped) it returns here.
    /// </summary>
    public class ItemPickup : Interactable
    {
        public ItemType type;
        public bool consumed;
        float spin;
        Vector3 basePos;

        void Start() { basePos = transform.localPosition; }

        void Update()
        {
            spin += Time.deltaTime;
            transform.localRotation = Quaternion.Euler(0f, spin * 60f, 0f);
            transform.localPosition = basePos + Vector3.up * (Mathf.Sin(spin * 2.5f) * 0.03f);
        }

        public override bool CanInteract(PlayerController player) => !consumed && !player.Hidden;

        public override string GetPrompt(PlayerController player)
        {
            if (!CanInteract(player)) return null;
            if (type == ItemType.HallPass)
                return "E — взять пропуск в туалет (можно ходить по коридору на уроке)";
            if (player.Held != ItemType.None)
                return $"E — взять {Items.Name(type)} (положить на место {Items.Name(player.Held)})";
            return $"E — взять: {Items.Name(type)}";
        }

        public override void Interact(PlayerController player)
        {
            if (!CanInteract(player)) return;
            if (type == ItemType.HallPass)
            {
                player.GiveHallPass(this);
            }
            else
            {
                player.ReturnHeldItem();
                player.Hold(this);
                GameManager.I?.Toast($"Взято: {Items.Name(type)}");
            }
            Sfx.Pickup();
            gameObject.SetActive(false);
        }

        public void ReturnHome()
        {
            if (consumed) return;
            gameObject.SetActive(true);
        }
    }
}
