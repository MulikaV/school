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

        /// <summary>Moving this far while helping the partner interrupts it.</summary>
        const float RescueMoveLimit = 0.35f;

        public PlayerController2D Player { get; private set; }
        public PlayerHiding Hiding { get; private set; }
        public PlayerItems Items { get; private set; }
        public Interactable Target { get; private set; }

        /// <summary>Label of the action button, or null when there is nothing to do.</summary>
        public string ActionLabel =>
            Hiding == null ? null
            : Hiding.Spot != null ? "Выйти"
            : Hiding.WearingBox ? "Снять"
            : RescueProgress > 0f ? "Стой рядом"
            : captive != null ? "Выручить"
            : Target != null ? Target.ActionLabel : null;

        /// <summary>Text above the player, or null.</summary>
        public string Message => Time.time < messageUntil ? message : null;

        readonly HashSet<string> shownHints = new HashSet<string>();
        string message;
        float messageUntil;
        SpriteRenderer highlight;

        // the caught partner within reach, and helping them out
        PlayerController2D captive;
        float rescueStartedAt = -1f;
        Vector2 rescueFrom;
        /// <summary>0 = not helping, up to 1 = free.</summary>
        public float RescueProgress =>
            rescueStartedAt < 0f ? 0f : Mathf.Clamp((Time.time - rescueStartedAt) / GameManager2D.RescueSeconds, 0.01f, 1f);

        public void Init(PlayerController2D player, LevelBuilder2D builder)
        {
            Player = player;
            Hiding = player.Hiding;
            Items = player.Items;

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
            if (!Player.IsLocal)
            {
                NetSession.SendSay(text); // the host answers the client's player
                return;
            }
            message = text;
            messageUntil = Time.time + seconds;
        }

        /// <summary>The Action button of the local player.</summary>
        public void DoAction()
        {
            var gm = GameManager2D.Instance;
            if (Hiding == null || Player.IsDetained || (gm != null && gm.InputBlocked)) return;
            if (Hiding.Spot != null) Hiding.Exit();
            else if (Hiding.WearingBox)
            {
                if (NetSession.IsClient) NetSession.SendRemoveBox();
                else Hiding.RemoveBox();
            }
            else if (captive != null)
            {
                if (rescueStartedAt >= 0f) return;
                rescueStartedAt = Time.time;
                rescueFrom = Player.Position;
            }
            else if (Target != null)
            {
                if (NetSession.IsClient && !Target.RunsOnClient) NetSession.SendInteract(Target.NetId);
                else Target.Interact(this);
            }
            Target = null; // found again next frame
        }

        /// <summary>On the host: the client's player pressed Action at this object.</summary>
        public void InteractForClient(Interactable target)
        {
            if (target == null || target.RunsOnClient || !target.isActiveAndEnabled || Player.IsDetained) return;
            if (Hiding.Spot != null || Hiding.WearingBox) return;
            // the message took a while: allow a little more than on the client
            if ((target.Position - Player.Position).magnitude > Range + 1f || !target.CanInteract(this)) return;
            target.Interact(this);
        }

        public void CancelRescue() => rescueStartedAt = -1f;

        void Update()
        {
            if (Hiding == null || !Player.IsLocal) return;
            var gm = GameManager2D.Instance;
            bool blocked = Player.IsDetained || (gm != null && gm.WorldStopped);
            captive = blocked ? null : FindCaptive();
            UpdateRescue(gm);
            Target = blocked || captive != null ? null : FindTarget();
            if (GameInput.Interact) DoAction();
            UpdateHighlight();
            UpdateHints();
        }

        PlayerController2D FindCaptive()
        {
            if (Hiding.Spot != null || Hiding.WearingBox) return null;
            foreach (var other in PlayerController2D.All)
                if (other != Player && other.IsDetained &&
                    Vector2.Distance(other.Position, Player.Position) <= GameManager2D.RescueRange) return other;
            return null;
        }

        void UpdateRescue(GameManager2D gm)
        {
            if (rescueStartedAt < 0f) return;
            if (captive == null || (Player.Position - rescueFrom).magnitude > RescueMoveLimit)
            {
                CancelRescue();
                return;
            }
            if (RescueProgress < 1f || gm == null) return;
            CancelRescue();
            if (NetSession.IsClient) NetSession.SendRescue();
            else gm.Rescue(Player);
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
            highlight.enabled = Target != null || captive != null;
            if (!highlight.enabled) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            highlight.transform.position = captive != null ? captive.Position : Target.Position;
            highlight.transform.localScale = Vector3.one * (1.05f + 0.2f * pulse);
            highlight.color = new Color(1f, 1f, 1f, 0.55f + 0.45f * pulse);
        }

        // First time near each kind of thing: one short hint.
        void UpdateHints()
        {
            if (Message != null || Hiding.Spot != null || Hiding.WearingBox) return;
            string key = Application.isMobilePlatform ? "Кнопка справа" : "E";
            if (captive != null)
            {
                Hint("Rescue", key + " — выручить напарника: постой рядом 2 секунды");
                return;
            }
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
