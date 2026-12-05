using System;
using UnityEngine;

namespace HellSchool
{
    public enum NoiseKind { Footsteps, Gadget, Prank }

    /// <summary>Simple broadcast of sounds that NPCs can react to.</summary>
    public static class NoiseSystem
    {
        public static event Action<Vector3, float, NoiseKind> OnNoise;

        public static void Emit(Vector3 position, float radius, NoiseKind kind)
        {
            OnNoise?.Invoke(position, radius, kind);
        }

        public static void Clear() => OnNoise = null;
    }
}
