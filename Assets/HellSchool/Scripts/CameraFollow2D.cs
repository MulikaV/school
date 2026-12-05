using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Smooth orthographic follow camera clamped to the level bounds.
    /// Keeps a minimum visible width so phones in portrait still see enough of the level.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        [Tooltip("Orthographic size (half the visible height) for landscape screens.")]
        public float baseSize = 6f;
        [Tooltip("The camera zooms out on narrow screens until at least this many units are visible horizontally.")]
        public float minVisibleWidth = 10f;
        public float smoothTime = 0.15f;

        Camera cam;
        Transform target;
        Rect bounds;
        Vector3 velocity;
        bool snapNext = true;

        public void Init(Transform followTarget, Rect levelBounds)
        {
            cam = GetComponent<Camera>();
            target = followTarget;
            bounds = levelBounds;
            snapNext = true;
        }

        /// <summary>Jump straight to the target on the next frame (e.g. after a teleport).</summary>
        public void SnapNext() => snapNext = true;

        void LateUpdate()
        {
            if (target == null || cam == null) return;

            // Any aspect ratio: widen the view when the screen is narrow.
            float aspect = Mathf.Max(0.1f, (float)Screen.width / Mathf.Max(1, Screen.height));
            float size = baseSize;
            if (size * 2f * aspect < minVisibleWidth) size = minVisibleWidth / (2f * aspect);
            cam.orthographicSize = size;

            Vector3 desired = new Vector3(Clamp(target.position.x, size * aspect, bounds.xMin, bounds.xMax),
                                          Clamp(target.position.y, size, bounds.yMin, bounds.yMax),
                                          transform.position.z);
            if (snapNext)
            {
                transform.position = desired;
                velocity = Vector3.zero;
                snapNext = false;
                return;
            }

            // Smooth, then clamp again so the zoom changes cannot reveal the outside.
            Vector3 smoothed = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
            smoothed.x = Clamp(smoothed.x, size * aspect, bounds.xMin, bounds.xMax);
            smoothed.y = Clamp(smoothed.y, size, bounds.yMin, bounds.yMax);
            transform.position = smoothed;
        }

        // Keeps the view (centre +- half) inside [min, max]; if the level is smaller than the view, centres on it.
        static float Clamp(float value, float half, float min, float max)
        {
            if (max - min <= half * 2f) return (min + max) * 0.5f;
            return Mathf.Clamp(value, min + half, max - half);
        }
    }
}
