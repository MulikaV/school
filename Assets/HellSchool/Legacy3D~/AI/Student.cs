using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Background student: crowds the corridor between classes, sits at a desk during lessons.
    /// Purely decorative in phase 1 (the crowd effect is handled by the coach's rules).
    /// </summary>
    public class Student : MonoBehaviour
    {
        public List<Vector3> seatPath = new List<Vector3>(); // corridor point in front of the door ... chair
        public float speed = 1.9f;
        public int seed;

        readonly Queue<Vector3> queue = new Queue<Vector3>();
        int progress; // how many seatPath points we have reached (0 = in the corridor)
        bool goingIn, seated;
        float animT, idleTimer;
        Transform visual;

        void Start()
        {
            visual = CharacterVisuals.BuildStudent(transform, seed);
            speed += (seed % 5) * 0.12f;
            animT = seed;
            if (GameClock.I != null) GameClock.I.OnPeriodChanged += OnPeriod;
        }

        void OnDestroy()
        {
            if (GameClock.I != null) GameClock.I.OnPeriodChanged -= OnPeriod;
        }

        void OnPeriod(Period p)
        {
            queue.Clear();
            seated = false;
            if (p.kind == PeriodKind.Class)
            {
                goingIn = true;
                for (int i = progress; i < seatPath.Count; i++) queue.Enqueue(seatPath[i]);
            }
            else
            {
                goingIn = false;
                for (int i = progress - 2; i >= 0; i--) queue.Enqueue(seatPath[i]);
            }
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || gm.State != GameState.Playing) return;
            float dt = Time.deltaTime;
            bool moving = false;

            if (queue.Count == 0 && !goingIn)
            {
                progress = 0;
                idleTimer -= dt;
                if (idleTimer <= 0f)
                {
                    idleTimer = Random.Range(0.5f, 4f);
                    queue.Enqueue(new Vector3(Random.Range(-19f, 19f), 0f, Random.Range(-1.3f, 1.3f)));
                }
            }

            if (queue.Count > 0)
            {
                Vector3 target = queue.Peek();
                Vector3 to = target - transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (d <= speed * dt + 0.02f)
                {
                    transform.position = new Vector3(target.x, 0f, target.z);
                    queue.Dequeue();
                    if (goingIn) progress = Mathf.Min(progress + 1, seatPath.Count);
                    else if (progress > 0) progress--;
                    if (goingIn && queue.Count == 0)
                    {
                        seated = true;
                        transform.rotation = Quaternion.LookRotation(Vector3.forward);
                    }
                }
                else
                {
                    Vector3 dir = to / d;
                    transform.position += dir * speed * dt;
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * dt);
                    moving = true;
                }
            }

            animT += dt;
            if (visual != null)
            {
                float y = seated ? -0.3f : moving ? Mathf.Abs(Mathf.Sin(animT * 9f)) * 0.05f : 0f;
                visual.localPosition = new Vector3(0f, y, 0f);
            }
        }

        /// <summary>Put the student in the corridor at the start of the day.</summary>
        public void PlaceInCorridor()
        {
            transform.position = new Vector3(Random.Range(-19f, 19f), 0f, Random.Range(-1.3f, 1.3f));
            progress = 0;
        }
    }
}
