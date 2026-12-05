using UnityEngine;

namespace HellSchool
{
    /// <summary>Signature trick of the chosen hero, bound to Q.</summary>
    public abstract class HeroAbility : MonoBehaviour
    {
        public float cooldown = 30f;
        public float CooldownLeft { get; protected set; }
        public abstract string Title { get; }
        public abstract string Description { get; }
        public bool Ready => CooldownLeft <= 0f;

        protected virtual void Update()
        {
            if (CooldownLeft > 0f) CooldownLeft -= Time.deltaTime;
        }

        public void TryUse()
        {
            if (!Ready)
            {
                GameManager.I?.Toast($"{Title}: ещё {Mathf.CeilToInt(CooldownLeft)} с");
                return;
            }
            if (Use()) CooldownLeft = cooldown;
        }

        protected abstract bool Use();
    }

    /// <summary>Leo: an RC car that drives off buzzing loudly and lures the coach.</summary>
    public class RcCarAbility : HeroAbility
    {
        public override string Title => "Радиомашинка";
        public override string Description => "Машинка жужжит и уезжает вперёд. Тренер идёт посмотреть, что за шум.";

        void Awake() { cooldown = 30f; }

        protected override bool Use()
        {
            var p = GetComponent<PlayerController>();
            if (p.Hidden) return false;
            Vector3 dir = transform.forward;
            // never spawn the car on the other side of a wall
            if (Physics.Raycast(transform.position + Vector3.up * 0.2f, dir, 1.0f, Layout.SightMask, QueryTriggerInteraction.Ignore))
                dir = -dir;
            float ahead = Physics.Raycast(transform.position + Vector3.up * 0.2f, dir, 1.0f, Layout.SightMask, QueryTriggerInteraction.Ignore) ? 0f : 0.7f;
            Vector3 pos = transform.position + dir * ahead + Vector3.up * 0.1f;
            var car = new GameObject("RC Car");
            var builder = GameManager.I != null ? GameManager.I.Builder : null;
            if (builder != null && builder.LevelRoot != null) car.transform.SetParent(builder.LevelRoot, true); // dies with the level on restart
            car.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
            car.AddComponent<RcCar>();
            GameManager.I?.Toast("Машинка поехала!");
            return true;
        }
    }

    /// <summary>Zoe: imitates the principal over the intercom and sends the coach to the teachers' lounge.</summary>
    public class PrincipalVoiceAbility : HeroAbility
    {
        public override string Title => "Голос директора";
        public override string Description => "Зои зовёт тренера «голосом директора». Он уходит к учительской в конце коридора.";

        void Awake() { cooldown = 45f; }

        protected override bool Use()
        {
            var coach = GameManager.I != null ? GameManager.I.Coach : null;
            if (coach == null) return false;
            if (!coach.Summon())
            {
                GameManager.I?.Toast("Тренеру сейчас не до этого.");
                return false;
            }
            GameManager.I?.Toast("«Тренер Хэммонд, срочно зайдите в учительскую!» — сказала Зои голосом директора.");
            return true;
        }
    }

    /// <summary>The RC car itself: drives straight, turns at walls, buzzes.</summary>
    public class RcCar : MonoBehaviour
    {
        public float speed = 3.2f;
        public float life = 8f;
        float buzzTimer;

        void Start()
        {
            gameObject.layer = Layout.CharacterLayer;
            CharacterVisuals.BuildRcCar(transform);
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f) { Destroy(gameObject); return; }

            Vector3 fwd = transform.forward;
            if (Physics.Raycast(transform.position + Vector3.up * 0.1f, fwd, 0.6f, Layout.SightMask, QueryTriggerInteraction.Ignore))
                transform.Rotate(0f, Random.Range(100f, 160f) * (Random.value > 0.5f ? 1f : -1f), 0f);
            else
                transform.position += fwd * speed * Time.deltaTime;

            buzzTimer -= Time.deltaTime;
            if (buzzTimer <= 0f)
            {
                buzzTimer = 1f;
                Sfx.Buzz();
                NoiseSystem.Emit(transform.position, 12f, NoiseKind.Gadget);
            }
        }
    }
}
