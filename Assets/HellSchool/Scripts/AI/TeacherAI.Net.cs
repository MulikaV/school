using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// The teacher in a network game: the host thinks and sends <see cref="TeacherNetState"/>, on the client the
    /// same object only repeats it (position, cone, "?" and "!").
    /// </summary>
    public partial class TeacherAI
    {
        const float PuppetCatchUp = 12f;
        const float PuppetSnapDistance = 3f;

        TeacherNetState netState;
        bool hasNetState;

        public TeacherNetState CaptureNet() => new TeacherNetState
        {
            Position = body.position,
            Angle = facingAngle,
            Speed = velocity.magnitude,
            Suspicion = Suspicion,
            Chasing = CurrentState == State.Chase,
            Fallen = fallen,
            Shown = shown,
            Sitting = seated,
        };

        public void ApplyNet(TeacherNetState state)
        {
            bool first = !hasNetState;
            netState = state;
            hasNetState = true;
            CurrentState = state.Chasing ? State.Chase : State.Post;
            suspicions[0] = state.Suspicion;
            suspicions[1] = 0f;
            if (state.Fallen != fallen) SetFallen(state.Fallen);
            if (state.Shown != shown) SetShown(state.Shown);
            if (state.Sitting != seated)
            {
                seated = state.Sitting;
                animator.SetSitting(seated);
            }
            if (first || ((Vector2)transform.position - state.Position).sqrMagnitude > PuppetSnapDistance * PuppetSnapDistance)
            {
                transform.position = state.Position;
                facingAngle = state.Angle;
            }
        }

        void UpdatePuppet()
        {
            if (!hasNetState) return;
            float t = 1f - Mathf.Exp(-PuppetCatchUp * Time.deltaTime);
            transform.position = Vector2.Lerp(transform.position, netState.Position, t);
            facingAngle = Mathf.LerpAngle(facingAngle, netState.Angle, t);
            velocity = new Vector2(Mathf.Cos(facingAngle * Mathf.Deg2Rad), Mathf.Sin(facingAngle * Mathf.Deg2Rad)) * netState.Speed;
            if (shown) ApplyVisuals();
        }
    }
}
