using UnityEngine;

namespace HellSchool
{
    /// <summary>Orbit camera behind the player that avoids clipping through walls.</summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        public PlayerController target;
        public float distance = 4.6f;
        public float minDistance = 0.6f;
        public float sensitivity = 2.2f;
        public float yaw;
        public float pitch = 22f;

        void LateUpdate()
        {
            if (target == null) return;
            var gm = GameManager.I;
            bool playing = gm != null && gm.State == GameState.Playing;

            if (playing)
            {
                Vector2 look = GameInput.Look;
                yaw += look.x * sensitivity;
                pitch = Mathf.Clamp(pitch - look.y * sensitivity, -10f, 70f);
            }

            if (target.Hidden && target.HidingIn != null)
            {
                // peek through the locker vents
                Vector3 f = target.HidingIn.facing.normalized;
                Quaternion baseRot = Quaternion.LookRotation(f, Vector3.up);
                float localYaw = Mathf.DeltaAngle(baseRot.eulerAngles.y, yaw);
                localYaw = Mathf.Clamp(localYaw, -70f, 70f);
                yaw = baseRot.eulerAngles.y + localYaw;
                transform.SetPositionAndRotation(target.HidingIn.PeekCameraPosition, Quaternion.Euler(Mathf.Clamp(pitch, -20f, 30f), yaw, 0f));
                return;
            }

            Vector3 pivot = target.transform.position + Vector3.up * (target.Crouching ? 1.1f : 1.5f);
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 dir = rot * Vector3.back;
            float d = distance;
            if (Physics.SphereCast(pivot, 0.25f, dir, out RaycastHit hit, distance, Layout.SightMask, QueryTriggerInteraction.Ignore))
                d = Mathf.Max(minDistance, hit.distance - 0.05f);
            transform.SetPositionAndRotation(pivot + dir * d, rot);
        }
    }
}
