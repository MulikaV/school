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
    /// Items lying on level 1 (cells as in <see cref="LevelMap.At"/>). Empty until part B of stage 3
    /// gives the items their behaviour.
    /// </summary>
    public static class Level1Items
    {
        public static readonly IReadOnlyList<ItemSpawn> All = new ItemSpawn[0];
    }
}
