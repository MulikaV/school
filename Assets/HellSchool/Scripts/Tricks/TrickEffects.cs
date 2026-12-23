using System;
using UnityEngine;

namespace HellSchool
{
    /// <summary>An expanding ring at a noise source: everybody inside it hears the noise.</summary>
    public class SoundWave : MonoBehaviour
    {
        const float Seconds = 0.8f;
        const int Points = 48;

        LineRenderer line;
        Material material;
        Vector2 centre;
        float radius;
        float age;

        public static void Spawn(Transform parent, Vector2 position, float radius)
        {
            var go = new GameObject("SoundWave");
            go.transform.SetParent(parent, false);
            var wave = go.AddComponent<SoundWave>();
            wave.centre = position;
            wave.radius = radius;
            wave.material = new Material(Shader.Find("Sprites/Default"));
            wave.line = go.AddComponent<LineRenderer>();
            wave.line.sharedMaterial = wave.material;
            wave.line.useWorldSpace = true;
            wave.line.loop = true;
            wave.line.positionCount = Points;
            wave.line.startWidth = wave.line.endWidth = 0.1f;
            wave.line.sortingOrder = SortingOrders.Aim;
            wave.Draw();
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= Seconds) Destroy(gameObject);
            else Draw();
        }

        void Draw()
        {
            float t = age / Seconds;
            // reaches the full radius early and stays visible while fading
            float r = radius * Mathf.Clamp01(t * 1.5f);
            line.startColor = line.endColor = new Color(1f, 1f, 1f, 0.9f * (1f - t * t));
            for (int i = 0; i < Points; i++)
            {
                float a = i * Mathf.PI * 2f / Points;
                line.SetPosition(i, centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }

    /// <summary>A thrown ball or coin flying in an arc; calls back when it lands.</summary>
    public class ThrownItem : MonoBehaviour
    {
        const float Seconds = 0.4f;

        Vector2 from, to;
        float age;
        Action landed;

        public static ThrownItem Spawn(Transform parent, Vector2 from, Vector2 to, ItemKind kind, Action landed)
        {
            var go = new GameObject("Thrown_" + kind);
            go.transform.SetParent(parent, false);
            go.transform.position = from;
            go.transform.localScale = Vector3.one * 0.55f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = TrickSprites.Icon(kind);
            sr.sortingOrder = SortingOrders.Aim;
            var thrown = go.AddComponent<ThrownItem>();
            thrown.from = from;
            thrown.to = to;
            thrown.landed = landed;
            return thrown;
        }

        void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / Seconds);
            float height = Mathf.Min(1.2f, Vector2.Distance(from, to) * 0.25f);
            transform.position = Vector2.Lerp(from, to, t) + Vector2.up * (4f * height * t * (1f - t));
            if (t < 1f) return;
            var callback = landed;
            landed = null;
            callback?.Invoke();
            Destroy(gameObject);
        }
    }

    /// <summary>Leo's radio-controlled car: drives in a straight line, calls back when it stops, stays a while.</summary>
    public class RcCar : MonoBehaviour
    {
        const float Speed = 6f;
        const float StaySeconds = 6f;

        Vector2 from, to;
        float age;
        float driveSeconds;
        Action arrived;

        /// <param name="arrived">Null on the client: there it is only a picture.</param>
        public static RcCar Spawn(Transform parent, Vector2 from, Vector2 to, Action arrived)
        {
            var go = new GameObject("RcCar");
            go.transform.SetParent(parent, false);
            go.transform.position = from;
            Vector2 way = to - from;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
            go.transform.localScale = Vector3.one * 0.7f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = TrickSprites.Car;
            sr.sortingOrder = SortingOrders.TapMarker + 1;
            var car = go.AddComponent<RcCar>();
            car.from = from;
            car.to = to;
            car.driveSeconds = Mathf.Max(0.1f, way.magnitude / Speed);
            car.arrived = arrived;
            return car;
        }

        void Update()
        {
            age += Time.deltaTime;
            transform.position = Vector2.Lerp(from, to, age / driveSeconds);
            if (age < driveSeconds) return;
            var callback = arrived;
            arrived = null;
            callback?.Invoke();
            if (age >= driveSeconds + StaySeconds) Destroy(gameObject);
        }
    }
}
