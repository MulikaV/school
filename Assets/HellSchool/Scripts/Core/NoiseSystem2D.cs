using System;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Global noise bus. Anyone (the running player, later a thrown ball or a duck) calls
    /// <see cref="Emit"/>; listeners such as teachers subscribe to <see cref="Noise"/>.
    /// Subscribers must unsubscribe in OnDisable/OnDestroy.
    /// </summary>
    public static class NoiseSystem2D
    {
        /// <summary>Noise at a world position, audible within <c>radius</c> cells (straight distance).</summary>
        public static event Action<Vector2, float> Noise;

        public static void Emit(Vector2 position, float radius)
        {
            Noise?.Invoke(position, radius);
        }
    }
}
