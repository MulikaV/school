using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// The one place that defines what is drawn on top of what (SpriteRenderer / Renderer sortingOrder).
    ///
    ///   0            floor tilemap
    ///   1            walls, furniture tilemaps, room labels
    ///   2            teacher vision cones
    ///   3            shadows under people
    ///   5            tap-to-move marker
    ///   6            item and box pickups, highlight ring of the action target
    ///   540..1000    people, sorted by world y: lower on screen draws on top
    ///   1900         aim arc and noise circle
    ///   2000..2002   overhead UI: suspicion bar background, bar fill, "?" / "!"
    ///   2010..2011   teachers' speech bubbles
    /// </summary>
    public static class SortingOrders
    {
        public const int Floor = 0;
        public const int Solid = 1;
        public const int VisionCone = 2;
        public const int Shadow = 3;
        public const int TapMarker = 5;
        public const int Highlight = 6;
        public const int Aim = 1900;
        public const int CharacterBase = 1000;
        public const int BarBackground = 2000;
        public const int BarFill = 2001;
        public const int Marker = 2002;
        public const int Bubble = 2010;

        /// <summary>Order of a person standing at world height <paramref name="y"/> (map height is under 100 cells).</summary>
        public static int Character(float y) => CharacterBase - Mathf.RoundToInt(y * 10f);
    }
}
