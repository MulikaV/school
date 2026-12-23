using UnityEngine;

namespace HellSchool
{
    /// <summary>The secret cardboard box lying on the floor. Worn with Action, removed with Action.</summary>
    public class BoxPickup : Interactable
    {
        Vector2 home;

        public void Init(Vector2 position)
        {
            home = position;
            transform.position = position;
            var sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = StealthSprites.Box;
            sr.sortingOrder = SortingOrders.TapMarker + 1;
            transform.localScale = Vector3.one * 0.85f;
        }

        /// <summary>Back to the place of the map's 'O'.</summary>
        public void Respawn()
        {
            transform.position = home;
            gameObject.SetActive(true);
        }

        public override string ActionLabel => "Надеть";
        public override string HintId => "Box";
        public override string HintText(string key) => key + " — надеть коробку «Коробка»";

        public override void Interact(PlayerInteraction who) => who.Hiding.WearBox(this);
    }
}
