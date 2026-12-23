using System;
using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>Single-use things that go into the two inventory slots.</summary>
    public enum ItemKind { Ball, Coin, Phone, Soap, Glue, Duck, Bucket }

    public readonly struct ItemDefinition
    {
        public readonly ItemKind Kind;
        public readonly string Name;
        public readonly Color32 Color;
        /// <summary>Radius of the circle drawn at the aim target, in cells (0 = silent).</summary>
        public readonly float NoiseRadius;

        ItemDefinition(ItemKind kind, string name, Color32 color, float noiseRadius)
        {
            Kind = kind;
            Name = name;
            Color = color;
            NoiseRadius = noiseRadius;
        }

        // same order as ItemKind
        static readonly ItemDefinition[] All =
        {
            new ItemDefinition(ItemKind.Ball, "Мяч", new Color32(240, 130, 40, 255), 5f),
            new ItemDefinition(ItemKind.Coin, "Монета", new Color32(250, 206, 60, 255), 3f),
            new ItemDefinition(ItemKind.Phone, "Телефон", new Color32(90, 100, 130, 255), 6f),
            new ItemDefinition(ItemKind.Soap, "Мыло", new Color32(240, 150, 200, 255), 0f),
            new ItemDefinition(ItemKind.Glue, "Клей", new Color32(240, 240, 232, 255), 0f),
            new ItemDefinition(ItemKind.Duck, "Уточка", new Color32(255, 225, 60, 255), 5f),
            new ItemDefinition(ItemKind.Bucket, "Ведро", new Color32(120, 190, 220, 255), 4f),
        };

        public static ItemDefinition Get(ItemKind kind) => All[(int)kind];
    }

    /// <summary>Behaviour of one item kind (part B implements these and registers them).</summary>
    public interface IUsableItem
    {
        ItemKind Kind { get; }
        /// <summary>Throw or place at the cell (at most 6 cells away; may be a wall). Return true to use the item up.</summary>
        bool TryUse(Vector2Int targetCell, PlayerController2D user);
    }

    /// <summary>Where item behaviour plugs in.</summary>
    public static class ItemUse
    {
        static readonly Dictionary<ItemKind, IUsableItem> Handlers = new Dictionary<ItemKind, IUsableItem>();

        /// <summary>Fired after an item was used up.</summary>
        public static event Action<ItemKind, Vector2Int> Used;

        public static void Register(IUsableItem item) => Handlers[item.Kind] = item;

        public static void Unregister(IUsableItem item)
        {
            if (Handlers.TryGetValue(item.Kind, out var current) && current == item) Handlers.Remove(item.Kind);
        }

        /// <summary>False when there is no handler or it refused: the item stays in its slot.</summary>
        public static bool TryUse(ItemKind kind, Vector2Int cell, PlayerController2D user)
        {
            if (!Handlers.TryGetValue(kind, out var item) || !item.TryUse(cell, user)) return false;
            Used?.Invoke(kind, cell);
            return true;
        }
    }
}
