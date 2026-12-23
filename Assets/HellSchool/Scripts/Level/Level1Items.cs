using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    public readonly struct ItemSpawn
    {
        public readonly ItemKind Kind;
        public readonly Vector2Int Cell;

        public ItemSpawn(ItemKind kind, int x, int y)
        {
            Kind = kind;
            Cell = new Vector2Int(x, y);
        }
    }

    /// <summary>
    /// Things placed on level 1 (cells as in <see cref="LevelMap.At"/>). Taps, the janitor cart, the
    /// fountain, the Lost &amp; Found box, trophy cases and teacher desks come from the map itself.
    /// </summary>
    public static class Level1Items
    {
        public static readonly IReadOnlyList<ItemSpawn> All = new[]
        {
            new ItemSpawn(ItemKind.Glue, 2, 38),   // classroom 108, by the west wall near the start
            new ItemSpawn(ItemKind.Ball, 22, 30),  // north corridor, on Mr. Peterson's route
            new ItemSpawn(ItemKind.Coin, 50, 14),  // cafeteria, next to the chatting group
            new ItemSpawn(ItemKind.Phone, 37, 15), // classroom 112, middle of the level
            new ItemSpawn(ItemKind.Ball, 70, 22),  // entrance hall
        };

        /// <summary>Cafeteria table cells with a tray; each crashes once.</summary>
        public static readonly IReadOnlyList<Vector2Int> Trays = new[]
        {
            new Vector2Int(48, 16), new Vector2Int(50, 22), new Vector2Int(56, 21),
        };

        /// <summary>Red fire alarm buttons (walkable cells by a wall). None on level 1: later levels only,
        /// at most one per level.</summary>
        public static readonly IReadOnlyList<Vector2Int> FireAlarms = new Vector2Int[0];
    }
}
