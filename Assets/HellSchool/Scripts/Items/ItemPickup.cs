using UnityEngine;

namespace HellSchool
{
    /// <summary>An item lying in the level; Action puts it into a free inventory slot.</summary>
    public class ItemPickup : Interactable
    {
        public ItemKind Kind { get; private set; }

        /// <summary>Creates a pickup at the centre of a cell.</summary>
        public static ItemPickup Spawn(Transform parent, Vector2 position, ItemKind kind)
        {
            var go = new GameObject("Item_" + kind);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.7f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = StealthSprites.Dot(ItemDefinition.Get(kind).Color);
            sr.sortingOrder = SortingOrders.TapMarker + 1;
            var pickup = go.AddComponent<ItemPickup>();
            pickup.Kind = kind;
            return pickup;
        }

        public override string ActionLabel => "Взять";
        public override string HintId => "Item";
        public override string HintText(string key) => key + " — взять: " + ItemDefinition.Get(Kind).Name;

        public override void Interact(PlayerInteraction who)
        {
            if (!who.Items.TryAdd(Kind))
            {
                who.Say("Руки заняты: сначала используй предмет");
                return;
            }
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
