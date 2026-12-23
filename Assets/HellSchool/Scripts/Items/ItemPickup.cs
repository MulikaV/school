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
            sr.sprite = TrickSprites.Icon(kind);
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
        }
    }

    /// <summary>The thing the level is about (a confiscated phone): must be taken before the exit opens.</summary>
    public class ObjectivePickup : Interactable
    {
        string action;

        public static void Spawn(Transform parent, Vector2 position, LevelObjective objective)
        {
            var go = new GameObject("Objective");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.9f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = TrickSprites.Icon(ItemKind.Phone);
            sr.sortingOrder = SortingOrders.TapMarker + 1;
            go.AddComponent<ObjectivePickup>().action = objective.Action;
        }

        public override string ActionLabel => action;
        public override string HintId => "Objective";
        public override string HintText(string key) => key + " — " + action.ToLowerInvariant();

        public override void Interact(PlayerInteraction who)
        {
            var gm = GameManager2D.Instance;
            if (gm == null) return;
            gm.CompleteObjective(who.Player.Position);
            gameObject.SetActive(false);
        }
    }
}
