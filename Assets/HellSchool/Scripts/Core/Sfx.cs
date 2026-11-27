using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Procedural placeholder sounds, so the prototype needs no audio files.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        static Sfx inst;
        AudioSource src;
        AudioClip bell, whistle, pickup, prank, caught, buzz, arm, win;
        const int Rate = 44100;

        void Awake()
        {
            inst = this;
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            bell = Make("bell", 2.2f, t => Square(t * 950f) * (0.55f + 0.45f * Mathf.Sin(t * 2f * Mathf.PI * 28f)) * Env(t, 2.2f, 0.01f, 0.25f) * 0.35f);
            whistle = Make("whistle", 0.9f, t => Mathf.Sin(2f * Mathf.PI * (2900f * t + 18f * Mathf.Sin(2f * Mathf.PI * 42f * t))) * Env(t, 0.9f, 0.02f, 0.1f) * (t > 0.38f && t < 0.46f ? 0.1f : 1f) * 0.4f);
            pickup = Make("pickup", 0.18f, t => Mathf.Sin(2f * Mathf.PI * (600f + 2400f * t) * t) * Env(t, 0.18f, 0.005f, 0.06f) * 0.4f);
            arm = Make("arm", 0.25f, t => Mathf.Sin(2f * Mathf.PI * (300f - 400f * t) * t) * Env(t, 0.25f, 0.005f, 0.1f) * 0.45f);
            prank = Make("prank", 1.0f, t => (Mathf.Sin(2f * Mathf.PI * (180f + 220f * Mathf.Sin(t * 9f)) * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 523f * t) * 0.25f * (t > 0.5f ? 1f : 0f)) * Env(t, 1f, 0.01f, 0.3f) * 0.45f);
            caught = Make("caught", 1.2f, t => Square((330f - 140f * t) * t) * Env(t, 1.2f, 0.01f, 0.3f) * 0.18f);
            buzz = Make("buzz", 0.3f, t => Square(140f * t + Mathf.Sin(t * 60f)) * Env(t, 0.3f, 0.01f, 0.05f) * 0.12f);
            win = Make("win", 1.4f, t =>
            {
                float f = t < 0.35f ? 523f : t < 0.7f ? 659f : 784f;
                return Mathf.Sin(2f * Mathf.PI * f * t) * Env(t, 1.4f, 0.01f, 0.4f) * 0.4f;
            });
        }

        static float Square(float phase) => Mathf.Repeat(phase, 1f) < 0.5f ? 1f : -1f;

        static float Env(float t, float len, float attack, float release)
        {
            float a = attack > 0f ? Mathf.Clamp01(t / attack) : 1f;
            float r = release > 0f ? Mathf.Clamp01((len - t) / release) : 1f;
            return a * r;
        }

        static AudioClip Make(string name, float seconds, System.Func<float, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void Play(AudioClip c, float vol = 1f)
        {
            if (inst != null && c != null) inst.src.PlayOneShot(c, vol);
        }

        public static void Bell() => Play(inst != null ? inst.bell : null);
        public static void Whistle() => Play(inst != null ? inst.whistle : null);
        public static void Pickup() => Play(inst != null ? inst.pickup : null);
        public static void Arm() => Play(inst != null ? inst.arm : null);
        public static void Prank() => Play(inst != null ? inst.prank : null);
        public static void Caught() => Play(inst != null ? inst.caught : null);
        public static void Buzz() => Play(inst != null ? inst.buzz : null, 0.6f);
        public static void Win() => Play(inst != null ? inst.win : null);
    }
}
