using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Picks the sprite of a person (4 directions, walk cycle or idle) from its velocity and facing,
    /// and keeps people sorted by y. The owner calls <see cref="SetMotion"/> whenever either changes.
    /// </summary>
    public class CharacterAnimator2D : MonoBehaviour
    {
        const float WalkFps = 8f;
        /// <summary>Speed (units/s) at which the walk cycle plays at exactly <see cref="WalkFps"/>.</summary>
        const float ReferenceSpeed = 2.5f;
        // an axis must be this much stronger to turn, so diagonal walking does not flicker
        const float TurnBias = 1.15f;

        static readonly int[] WalkCycle =
        {
            CharacterSprites.FrameStepA, CharacterSprites.FrameIdle,
            CharacterSprites.FrameStepB, CharacterSprites.FrameIdle,
        };

        CharacterLook look;
        Sprite[] sprites;
        SpriteRenderer body;
        CharacterFacing direction = CharacterFacing.Down;
        float speed;
        float phase;
        bool sitting;

        /// <summary>Creates the "Body" sprite child and an animator on <paramref name="go"/>.</summary>
        public static CharacterAnimator2D Attach(GameObject go, CharacterLook look)
        {
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(go.transform, false);
            var animator = go.AddComponent<CharacterAnimator2D>();
            animator.Init(look, bodyGo.AddComponent<SpriteRenderer>());
            return animator;
        }

        public void Init(CharacterLook characterLook, SpriteRenderer spriteRenderer)
        {
            look = characterLook;
            sprites = CharacterSprites.GetSet(characterLook);
            body = spriteRenderer;

            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(transform, false);
            shadowGo.transform.localPosition = new Vector3(0f, CharacterSprites.ShadowOffsetY, 0f);
            var shadow = shadowGo.AddComponent<SpriteRenderer>();
            shadow.sprite = CharacterSprites.Shadow;
            shadow.sortingOrder = SortingOrders.Shadow;

            Apply();
        }

        /// <summary>Sitting at a desk: no legs, no walk cycle, no floor shadow.</summary>
        public void SetSitting(bool value)
        {
            sitting = value;
            var shadow = transform.Find("Shadow");
            if (shadow != null) shadow.gameObject.SetActive(!value);
            Apply();
        }

        /// <summary>Current velocity (units per second) and the direction the person looks in.</summary>
        public void SetMotion(Vector2 velocity, Vector2 facing)
        {
            speed = velocity.magnitude;
            if (facing.sqrMagnitude < 0.0001f) return;

            float x = Mathf.Abs(facing.x), y = Mathf.Abs(facing.y);
            bool horizontalNow = direction == CharacterFacing.Left || direction == CharacterFacing.Right;
            bool horizontal = horizontalNow ? y <= x * TurnBias : x > y * TurnBias;
            if (horizontal) direction = facing.x >= 0f ? CharacterFacing.Right : CharacterFacing.Left;
            else direction = facing.y >= 0f ? CharacterFacing.Up : CharacterFacing.Down;
        }

        void LateUpdate()
        {
            if (speed > 0.05f && !sitting)
                phase += Time.deltaTime * WalkFps * Mathf.Clamp(speed / ReferenceSpeed, 0.7f, 1.8f);
            else
                phase = 0f;
            Apply();
        }

        void Apply()
        {
            if (body == null) return;
            int frame = sitting ? CharacterSprites.FrameSit
                : speed > 0.05f ? WalkCycle[(int)phase % WalkCycle.Length]
                : CharacterSprites.FrameIdle;
            if (sprites == null || sprites.Length == 0 || sprites[0] == null) sprites = CharacterSprites.GetSet(look);
            body.sprite = CharacterSprites.Get(sprites, direction, frame);
            body.flipX = direction == CharacterFacing.Left;
            body.sortingOrder = SortingOrders.Character(transform.position.y);
        }
    }
}
