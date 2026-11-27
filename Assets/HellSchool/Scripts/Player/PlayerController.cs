using UnityEngine;

namespace HellSchool
{
    public enum Hero { Leo, Zoe }

    /// <summary>
    /// Third-person student controller: walk / run / crouch, carry one item,
    /// interact with E, hide in lockers, use the hero trick with Q.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public float walkSpeed = 3.2f;
        public float runSpeed = 5.8f;
        public float crouchSpeed = 1.7f;
        public float gravity = -20f;
        public float hallPassSeconds = 75f;

        public Hero Hero { get; private set; }
        public bool Crouching { get; private set; }
        public bool Running { get; private set; }
        public bool Moving { get; private set; }
        public bool Hidden { get; private set; }
        public bool Frozen { get; set; }
        public ItemType Held { get; private set; }
        public float HallPassLeft { get; private set; }
        public bool HasHallPass => HallPassLeft > 0f;
        public Interactable Focus { get; private set; }
        public HideSpot HidingIn { get; private set; }
        public HeroAbility Ability { get; private set; }

        public Transform cameraTransform;
        public Transform visualRoot;
        public Transform handSocket;

        CharacterController cc;
        ItemPickup heldPickup, hallPassPickup;
        GameObject heldVisual;
        float verticalVel, noiseTimer, bob;
        Vector3 lastPosBeforeHide;

        public bool InRoomA => Layout.InRoomA(transform.position);
        public bool InRoomB => Layout.InRoomB(transform.position);
        public Vector3 ChestPoint => transform.position + Vector3.up * (Crouching ? 0.6f : 1.15f);

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            cc.height = 1.7f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.85f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 45f;
        }

        public void SetHero(Hero hero)
        {
            Hero = hero;
            if (Ability != null) Destroy(Ability);
            Ability = hero == Hero.Leo ? (HeroAbility)gameObject.AddComponent<RcCarAbility>() : gameObject.AddComponent<PrincipalVoiceAbility>();
            if (visualRoot != null) Destroy(visualRoot.gameObject);
            visualRoot = CharacterVisuals.BuildStudentHero(transform, hero, out handSocket);
        }

        void Update()
        {
            var gm = GameManager.I;
            bool playing = gm != null && gm.State == GameState.Playing;

            if (HallPassLeft > 0f && playing)
            {
                HallPassLeft -= Time.deltaTime;
                if (HallPassLeft <= 0f)
                {
                    HallPassLeft = 0f;
                    if (hallPassPickup != null) hallPassPickup.ReturnHome();
                    gm.Toast("Пропуск истёк. Возвращайся в класс 108 до проверки!");
                }
            }

            if (!playing || Frozen)
            {
                Moving = false; Running = false;
                return;
            }

            if (Hidden)
            {
                Focus = null;
                if (GameInput.Interact) ExitHide();
                return;
            }

            // movement relative to the camera
            Vector2 input = GameInput.Move;
            if (GameInput.CrouchToggle) Crouching = !Crouching;
            Running = GameInput.Run && input.sqrMagnitude > 0.01f;
            if (Running) Crouching = false;

            Vector3 fwd = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
            fwd.y = 0f; fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 move = fwd * input.y + right * input.x;
            float speed = Crouching ? crouchSpeed : Running ? runSpeed : walkSpeed;
            Moving = move.sqrMagnitude > 0.01f;

            if (cc.isGrounded && verticalVel < 0f) verticalVel = -2f;
            verticalVel += gravity * Time.deltaTime;
            cc.Move((move * speed + Vector3.up * verticalVel) * Time.deltaTime);

            if (Moving)
            {
                Quaternion target = Quaternion.LookRotation(move, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, target, 12f * Time.deltaTime);
            }

            cc.height = Crouching ? 1.1f : 1.7f;
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
            AnimateVisual(speed);

            // running is loud
            if (Running)
            {
                noiseTimer -= Time.deltaTime;
                if (noiseTimer <= 0f)
                {
                    noiseTimer = 0.4f;
                    NoiseSystem.Emit(transform.position, 7f, NoiseKind.Footsteps);
                }
            }

            Focus = FindFocus();
            if (GameInput.Interact && Focus != null && Focus.CanInteract(this)) Focus.Interact(this);
            if (GameInput.Ability && Ability != null) Ability.TryUse();
        }

        void AnimateVisual(float speed)
        {
            if (visualRoot == null) return;
            if (Moving) bob += Time.deltaTime * speed * 3.2f;
            float h = Crouching ? 0.68f : 1f;
            visualRoot.localScale = Vector3.Lerp(visualRoot.localScale, new Vector3(1f, h, 1f), 15f * Time.deltaTime);
            visualRoot.localPosition = new Vector3(0f, Moving ? Mathf.Abs(Mathf.Sin(bob)) * 0.06f : 0f, 0f);
            visualRoot.localRotation = Quaternion.Euler(Moving ? (Running ? 10f : 4f) : 0f, 0f, Moving ? Mathf.Sin(bob) * 3f : 0f);
        }

        Interactable FindFocus()
        {
            Interactable best = null;
            float bestScore = float.MaxValue;
            Vector3 p = transform.position + Vector3.up * 0.9f;
            foreach (var it in Interactable.All)
            {
                if (it == null || !it.isActiveAndEnabled) continue;
                Vector3 d = it.Point - p;
                d.y *= 0.5f;
                float dist = d.magnitude;
                if (dist > it.radius) continue;
                if (it.GetPrompt(this) == null) continue;
                Vector3 flat = new Vector3(d.x, 0f, d.z);
                float facing = flat.sqrMagnitude > 0.001f ? Vector3.Dot(transform.forward, flat.normalized) : 1f;
                float score = dist - facing * 0.6f - (it.CanInteract(this) ? 0.5f : 0f);
                if (score < bestScore) { bestScore = score; best = it; }
            }
            return best;
        }

        // ---------- items ----------

        public void Hold(ItemPickup pickup)
        {
            heldPickup = pickup;
            Held = pickup.type;
            if (heldVisual != null) Destroy(heldVisual);
            if (handSocket != null) heldVisual = CharacterVisuals.BuildItemVisual(Held, handSocket, 0.6f);
        }

        /// <summary>Puts the carried item back where it was found.</summary>
        public void ReturnHeldItem()
        {
            if (heldPickup != null) heldPickup.ReturnHome();
            ClearHeld();
        }

        /// <summary>The item was used up in a prank.</summary>
        public void ConsumeHeld()
        {
            if (heldPickup != null) heldPickup.consumed = true;
            ClearHeld();
        }

        void ClearHeld()
        {
            heldPickup = null;
            Held = ItemType.None;
            if (heldVisual != null) Destroy(heldVisual);
            heldVisual = null;
        }

        public void GiveHallPass(ItemPickup pickup)
        {
            hallPassPickup = pickup;
            HallPassLeft = hallPassSeconds;
            GameManager.I?.Toast($"Пропуск на {Mathf.RoundToInt(hallPassSeconds)} с: на уроке можно выйти в коридор. В класс тренера всё равно нельзя!");
        }

        public void LoseHallPass()
        {
            if (HallPassLeft > 0f && hallPassPickup != null) hallPassPickup.ReturnHome();
            HallPassLeft = 0f;
        }

        // ---------- hiding ----------

        public void EnterHide(HideSpot spot)
        {
            HidingIn = spot;
            Hidden = true;
            Crouching = false;
            lastPosBeforeHide = transform.position;
            cc.enabled = false;
            transform.position = spot.InsidePosition;
            cc.enabled = true;
            if (visualRoot != null) visualRoot.gameObject.SetActive(false);
            GameManager.I?.Toast("Ты в шкафчике. Тебя не видно. E — вылезти.");
        }

        public void ExitHide()
        {
            if (!Hidden) return;
            Vector3 outPos = HidingIn != null ? HidingIn.InsidePosition + HidingIn.facing.normalized * 0.8f : lastPosBeforeHide;
            Hidden = false;
            HidingIn = null;
            Teleport(outPos, transform.eulerAngles.y);
            if (visualRoot != null) visualRoot.gameObject.SetActive(true);
        }

        public void Teleport(Vector3 pos, float yaw)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            cc.enabled = true;
            verticalVel = 0f;
        }

        /// <summary>After getting caught: back to your desk, items returned.</summary>
        public void SendToDesk()
        {
            if (Hidden)
            {
                Hidden = false;
                HidingIn = null;
                if (visualRoot != null) visualRoot.gameObject.SetActive(true);
            }
            ReturnHeldItem();
            LoseHallPass();
            Crouching = false;
            Teleport(Layout.PlayerSeat, 0f);
        }
    }
}
