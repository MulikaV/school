using UnityEngine;

namespace HellSchool
{
    /// <summary>Base of the Action-button objects of part B; all the logic is in <see cref="TrickSystem"/>.</summary>
    public abstract class TrickInteractable : Interactable
    {
        protected TrickSystem Tricks { get; private set; }
        public Vector2Int Cell { get; private set; }

        public void Init(TrickSystem system, Vector2Int cell)
        {
            Tricks = system;
            Cell = cell;
        }
    }

    /// <summary>Sink: turn the water on and somebody comes to turn it off.</summary>
    public class SinkTap : TrickInteractable
    {
        SpriteRenderer water;
        float offAt;

        public override byte NetState
        {
            get => IsOn ? (byte)1 : (byte)0;
            set
            {
                if (value != 0) TurnOn(5f); // repeated by every message while it runs
                else TurnOff();
            }
        }

        public bool IsOn => water != null && water.enabled;

        public override string ActionLabel => "Открыть кран";
        public override string HintId => "Tap";
        public override string HintText(string key) => key + " — открыть кран: кто-то придёт закрывать";
        public override bool CanInteract(PlayerInteraction who) => Tricks != null && !IsOn;
        public override void Interact(PlayerInteraction who) => Tricks.OpenTap(this);

        /// <summary>Runs until a teacher closes it, at the latest after <paramref name="seconds"/>.</summary>
        public void TurnOn(float seconds)
        {
            if (water == null)
            {
                water = gameObject.AddComponent<SpriteRenderer>();
                water.sprite = TrickSprites.Water;
                water.sortingOrder = SortingOrders.TapMarker;
            }
            water.enabled = true;
            offAt = Time.time + seconds;
        }

        public void TurnOff()
        {
            if (water != null) water.enabled = false;
        }

        void Update()
        {
            if (IsOn && Time.time >= offAt) TurnOff();
        }
    }

    /// <summary>A tray on a cafeteria table: one crash.</summary>
    public class FoodTray : TrickInteractable
    {
        bool used;

        public override byte NetState
        {
            get => used ? (byte)0 : (byte)1;
            set
            {
                used = value == 0;
                GetComponent<SpriteRenderer>().enabled = !used;
            }
        }

        public override string ActionLabel => "Уронить поднос";
        public override string HintId => "Tray";
        public override string HintText(string key) => key + " — уронить поднос: услышат в столовой";
        public override bool CanInteract(PlayerInteraction who) => Tricks != null && !used;

        public override void Interact(PlayerInteraction who)
        {
            used = true;
            GetComponent<SpriteRenderer>().enabled = false;
            Tricks.DropTray(Cell);
        }
    }

    /// <summary>Water fountain: a slippery puddle in front of it.</summary>
    public class Fountain : TrickInteractable
    {
        public override string ActionLabel => "Налить лужу";
        public override string HintId => "Fountain";
        public override string HintText(string key) => key + " — разлить воду: учитель поскользнётся";
        public override bool CanInteract(PlayerInteraction who) => Tricks != null && !Tricks.HasTrap(TrickKind.Puddle);

        public override void Interact(PlayerInteraction who)
        {
            if (!Tricks.SpillPuddle(Cell, who.Player)) who.Say(ItemUse.Refusal ?? "Здесь это не сработает");
        }
    }

    /// <summary>Janitor cart: takes a bar of soap.</summary>
    public class JanitorCart : TrickInteractable
    {
        public override string ActionLabel => "Взять мыло";
        public override string HintId => "Cart";
        public override string HintText(string key) => key + " — взять мыло с тележки";

        public override bool CanInteract(PlayerInteraction who) =>
            Tricks != null && !who.Items.Has(ItemKind.Soap) && !Tricks.HasTrap(TrickKind.Soap);

        public override void Interact(PlayerInteraction who)
        {
            if (!who.Items.TryAdd(ItemKind.Soap)) who.Say("Руки заняты: сначала используй предмет");
        }
    }

    /// <summary>Lost &amp; Found box: holds the rubber duck.</summary>
    public class LostAndFound : TrickInteractable
    {
        public bool Empty { get; set; }

        public override byte NetState
        {
            get => Empty ? (byte)0 : (byte)1;
            set => Empty = value == 0;
        }

        public override string ActionLabel => "Порыться";
        public override string HintId => "LostAndFound";
        public override string HintText(string key) => key + " — порыться в бюро находок";
        public override bool CanInteract(PlayerInteraction who) => !Empty;

        public override void Interact(PlayerInteraction who)
        {
            if (!who.Items.TryAdd(ItemKind.Duck))
            {
                who.Say("Руки заняты: сначала используй предмет");
                return;
            }
            Empty = true;
            who.Say("Резиновая уточка! Охранник такие обожает");
        }
    }

    /// <summary>Trophy case within the guard's reach: a place for the duck.</summary>
    public class TrophyCase : TrickInteractable
    {
        public override string ActionLabel => "Поставить уточку";
        public override string HintId => "Trophy";
        public override string HintText(string key) => key + " — поставить уточку на витрину";

        public override bool CanInteract(PlayerInteraction who) =>
            Tricks != null && !Tricks.DuckPlaced && who.Items.Has(ItemKind.Duck);

        public override void Interact(PlayerInteraction who)
        {
            if (Tricks.PlaceDuck(Cell)) who.Items.Consume(ItemKind.Duck);
            else who.Say(ItemUse.Refusal ?? "Здесь это не сработает");
        }
    }

    /// <summary>A teacher's desk: glue on the chair behind it.</summary>
    public class DeskChair : TrickInteractable
    {
        Vector2Int chair;

        public void SetChair(Vector2Int cell) => chair = cell;

        public override string ActionLabel => "Намазать стул";
        public override string HintId => "Desk";
        public override string HintText(string key) => key + " — намазать клеем учительский стул";

        public override bool CanInteract(PlayerInteraction who) =>
            Tricks != null && !Tricks.HasTrap(TrickKind.Glue) && who.Items.Has(ItemKind.Glue);

        public override void Interact(PlayerInteraction who)
        {
            if (Tricks.GlueChair(chair, who.Player)) who.Items.Consume(ItemKind.Glue);
            else who.Say(ItemUse.Refusal ?? "Здесь это не сработает");
        }
    }

    /// <summary>The red button. Works once per level.</summary>
    public class FireAlarmButton : TrickInteractable
    {
        public override string ActionLabel => "Тревога!";
        public override string HintId => "Alarm";
        public override string HintText(string key) => key + " — пожарная тревога (один раз)";
        public override bool CanInteract(PlayerInteraction who) => Tricks != null && !Tricks.AlarmUsed;
        public override void Interact(PlayerInteraction who) => Tricks.StartAlarm();
    }

    /// <summary>A chatting student: for a coin, goes to bother the nearest teacher with a question.</summary>
    public class StudentAsk : Interactable
    {
        StudentNPC student;

        public override byte NetState
        {
            get => student != null && student.IsFree ? (byte)1 : (byte)0;
            set
            {
                if (student != null) student.BusyOnHost = value == 0;
            }
        }

        void Awake() => student = GetComponent<StudentNPC>();

        public override string ActionLabel => "Дать монету";
        public override string HintId => "StudentAsk";
        public override string HintText(string key) => key + " — монета: школьник отвлечёт учителя вопросом";

        public override bool CanInteract(PlayerInteraction who) =>
            student != null && student.IsFree && who.Items.Has(ItemKind.Coin);

        public override void Interact(PlayerInteraction who)
        {
            var tricks = TrickSystem.Instance;
            if (tricks != null && tricks.SendStudent(student)) who.Items.Consume(ItemKind.Coin);
            else who.Say("Рядом нет учителя, которого можно отвлечь");
        }
    }
}
