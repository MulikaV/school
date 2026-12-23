using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// The "Action" button (E or the round HUD button): finds the nearest interactable, highlights it,
    /// runs it, and owns the short texts shown above the player (hints and refusals).
    /// </summary>
    public class PlayerInteraction : MonoBehaviour
    {
        /// <summary>"About 1.2 cells", with slack for a player standing off-centre in the next cell.</summary>
        public const float Range = 1.35f;
        const float HintSeconds = 3.5f;
        const float MessageSeconds = 2f;

        public PlayerHiding Hiding { get; private set; }
        public PlayerItems Items { get; private set; }
        public Interactable Target { get; private set; }

        /// <summary>Label of the action button, or null when there is nothing to do.</summary>
        public string ActionLabel =>
            Hiding == null ? null
            : Hiding.Spot != null ? "Выйти"
            : Hiding.WearingBox ? "Снять"
            : Target != null ? Target.ActionLabel : null;

        /// <summary>Text above the player, or null.</summary>
        public string Message => Time.time < messageUntil ? message : null;

        readonly HashSet<string> shownHints = new HashSet<string>();
        string message;
        float messageUntil;
        SpriteRenderer highlight;

        public void Init(PlayerHiding hiding, PlayerItems items, LevelBuilder2D builder)
        {
            Hiding = hiding;
            Items = items;

            var go = new GameObject("Highlight");
            go.transform.SetParent(builder.transform, false);
            highlight = go.AddComponent<SpriteRenderer>();
            highlight.sprite = ProceduralSprites.Ring(32, new Color32(255, 240, 120, 255));
            highlight.sortingOrder = SortingOrders.Highlight;
            highlight.enabled = false;
        }

        void OnDestroy()
        {
            if (highlight != null) Destroy(highlight.gameObject);
        }

        public void Say(string text, float seconds = MessageSeconds)
        {
            message = text;
            messageUntil = Time.time + seconds;
        }

        public void DoAction()
        {
            var gm = GameManager2D.Instance;
            if (Hiding == null || (gm != null && gm.InputBlocked)) return;
            if (Hiding.Spot != null) Hiding.Exit();
            else if (Hiding.WearingBox) Hiding.RemoveBox();
            else if (Target != null) Target.Interact(this);
            Target = null; // found again next frame
        }

        void Update()
        {
            if (Hiding == null) return;
            Target = FindTarget();
            if (GameInput.Interact) DoAction();
            UpdateHighlight();
            UpdateHints();
        }

        Interactable FindTarget()
        {
            if (Hiding.Spot != null || Hiding.WearingBox) return null;
            Vector2 pos = transform.position;
            Interactable best = null;
            float bestDist = Range * Range;
            foreach (var i in Interactable.All)
            {
                float d = (i.Position - pos).sqrMagnitude;
                if (d > bestDist || !i.CanInteract(this)) continue;
                best = i;
                bestDist = d;
            }
            return best;
        }

        void UpdateHighlight()
        {
            highlight.enabled = Target != null;
            if (Target == null) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            highlight.transform.position = Target.Position;
            highlight.transform.localScale = Vector3.one * (1.05f + 0.2f * pulse);
            highlight.color = new Color(1f, 1f, 1f, 0.55f + 0.45f * pulse);
        }

        // First time near each kind of thing: one short hint.
        void UpdateHints()
        {
            if (Message != null || Hiding.Spot != null || Hiding.WearingBox) return;
            string key = Application.isMobilePlatform ? "Кнопка справа" : "E";
            if (Target != null)
            {
                Hint(Target.HintId, Target.HintText(key));
                return;
            }

            // partial cover props nearby, even before the player stops there
            Vector2 pos = transform.position;
            foreach (var i in Interactable.All)
                if (i is HideSpot spot && !spot.IsFull && !shownHints.Contains(spot.HintId) &&
                    (spot.Position - pos).sqrMagnitude <= Range * Range)
                {
                    Hint(spot.HintId, spot.HintText(key));
                    return;
                }

            if (Hiding.ActiveCover == HideKind.Crowd)
                Hint(HideKind.Crowd.ToString(), HideSpot.HintFor(HideKind.Crowd, key));
        }

        void Hint(string id, string text)
        {
            if (id != null && shownHints.Add(id)) Say(text, HintSeconds);
        }
    }
}
