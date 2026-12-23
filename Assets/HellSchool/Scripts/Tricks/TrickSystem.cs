using System;
using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Distractions and traps of one level: handles thrown and placed items, the map objects used with
    /// the Action button, and springs traps under teachers. Everything placed vanishes when everybody is caught.
    /// In a network game all of this happens on the host; the client only shows the placed things (<see cref="ApplyProps"/>).
    /// </summary>
    public class TrickSystem : MonoBehaviour
    {
        /// <summary>Two alone, three for two players.</summary>
        public static int MaxTraps => GameFlow.Coop ? 3 : 2;

        const float ThrowNoise = 5f;
        const float PhoneDelay = 5f;
        const float PhoneNoise = 5f;
        const float PhoneGiveUpSeconds = 15f;
        const float TapRange = 10f;
        const float TapSeconds = 20f;
        const float TrayNoise = 6f;
        const float StudentRange = 12f;
        const float PuddleSeconds = 30f;
        const float AlarmSeconds = 15f;
        const float VoiceRange = 20f;
        const float VoiceRecharge = 45f;
        const float TrapReach = 0.7f;
        /// <summary>A noticed trap nobody can walk to disappears after this.</summary>
        const float ConfiscateTimeout = 2f;
        public const string ConfiscateLine = "Ага, ловушка!";
        const float WhistleRange = 7f;
        const float WhistleRecharge = 8f;
        const float CarRecharge = 45f;
        const float CarNoise = 7f;
        const int CarMinCells = 3;
        const int CarMaxCells = 12;
        const string TooMany = "Больше ловушек нельзя: сначала пусть сработает старая";

        static readonly Vector2Int OfficeCell = new Vector2Int(46, 5);
        static readonly Vector2Int[] AssemblyCells =
        {
            new Vector2Int(70, 14), new Vector2Int(70, 18), new Vector2Int(72, 8), new Vector2Int(69, 21), new Vector2Int(75, 8),
        };

        public static TrickSystem Instance { get; private set; }

        class Trap
        {
            public TrickKind Kind;
            public readonly List<Vector2Int> Cells = new List<Vector2Int>();
            /// <summary>Teachers who saw it being set (they walk around) or already had enough of it.</summary>
            public readonly HashSet<TeacherAI> Immune = new HashSet<TeacherAI>();
            public readonly HashSet<TeacherAI> Witnesses = new HashSet<TeacherAI>();
            public readonly List<GameObject> Visuals = new List<GameObject>();
            public float ExpiresAt = float.PositiveInfinity;
            public float ConfiscateAt = float.PositiveInfinity;
        }

        class Phone
        {
            public GameObject Visual;
            public Vector2Int Cell;
            public float RingAt;
            public float GoneAt;
            public float NextWave;
            public bool Rang;
            public bool Taken;
        }

        /// <summary>Connects one item kind to a method of this level.</summary>
        class Handler : IUsableItem
        {
            readonly Func<Vector2Int, PlayerController2D, bool> use;
            public ItemKind Kind { get; }

            public Handler(ItemKind kind, Func<Vector2Int, PlayerController2D, bool> use)
            {
                Kind = kind;
                this.use = use;
            }

            public bool TryUse(Vector2Int targetCell, PlayerController2D user) => use(targetCell, user);
        }

        LevelBuilder2D level;
        GameManager2D gm;
        Transform parent;

        readonly List<Handler> handlers = new List<Handler>();
        readonly List<Trap> traps = new List<Trap>();
        readonly List<Phone> phones = new List<Phone>();
        readonly List<ThrownItem> thrown = new List<ThrownItem>();
        readonly List<RcCar> cars = new List<RcCar>();
        readonly List<SinkTap> taps = new List<SinkTap>();
        readonly List<LostAndFound> boxes = new List<LostAndFound>();

        GameObject duck;
        Vector2Int duckCell;
        bool duckPending;
        readonly float[] abilityReadyAt = new float[2];
        readonly float[] whistleReadyAt = new float[2];
        readonly Dictionary<PropNetState, GameObject> clientProps = new Dictionary<PropNetState, GameObject>();

        public int TrapCount { get; private set; }
        public bool DuckPlaced => NetSession.IsClient ? HasClientProp(TrickKind.Duck) : duck != null;
        public bool AlarmUsed { get; private set; }
        /// <summary>Seconds until this player's hero trick can be used again.</summary>
        public float AbilityCooldown(int slot) => Mathf.Max(0f, abilityReadyAt[slot] - Time.time);

        // ---------------------------------------------------------------- lifecycle

        public void Init(LevelBuilder2D builder, Transform root)
        {
            level = builder;
            transform.SetParent(root, false);
            parent = transform;
            gm = GameManager2D.Instance;
            if (gm != null) gm.LevelReset += ResetForCatch;

            Register(ItemKind.Ball, (cell, user) => Throw(ItemKind.Ball, TrickKind.Ball, cell, user));
            Register(ItemKind.Coin, (cell, user) => Throw(ItemKind.Coin, TrickKind.Coin, cell, user));
            Register(ItemKind.Phone, PlacePhone);
            Register(ItemKind.Soap, PlaceSoap);
            Register(ItemKind.Bucket, PlaceBucket);
            Register(ItemKind.Glue, UseGlueAt);
            Register(ItemKind.Duck, UseDuckAt);

            SpawnObjects();
        }

        void OnEnable() => Instance = this;

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            foreach (var handler in handlers) ItemUse.Unregister(handler);
        }

        void OnDestroy()
        {
            if (gm != null) gm.LevelReset -= ResetForCatch;
        }

        void Register(ItemKind kind, Func<Vector2Int, PlayerController2D, bool> use)
        {
            var handler = new Handler(kind, use);
            handlers.Add(handler);
            ItemUse.Register(handler);
        }

        // ---------------------------------------------------------------- map objects

        void SpawnObjects()
        {
            for (int y = 0; y < level.Height; y++)
                for (int x = 0; x < level.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    char c = LevelMap.At(x, y);
                    if (LevelMap.Current.Decoration.IndexOf(c) >= 0) continue;
                    switch (c)
                    {
                        case 'w': taps.Add(Spawn<SinkTap>("Tap", cell)); break;
                        case 'F': Spawn<Fountain>("Fountain", cell); break;
                        case 'J': Spawn<JanitorCart>("Cart", cell); break;
                        case 'B': boxes.Add(Spawn<LostAndFound>("LostAndFound", cell)); break;
                        case 'G':
                            if (GuardCanSee(cell)) Spawn<TrophyCase>("Trophy", cell);
                            break;
                        case 'T':
                            foreach (var config in level.Teachers)
                                if (config.sitEvery > 0f && (config.sitCell - cell).sqrMagnitude <= 4)
                                {
                                    Spawn<DeskChair>("DeskChair", cell).SetChair(config.sitCell);
                                    break;
                                }
                            break;
                    }
                }

            foreach (var cell in LevelMap.Current.Trays)
            {
                var tray = Spawn<FoodTray>("Tray", cell);
                AddSprite(tray.gameObject, TrickSprites.Tray, SortingOrders.TapMarker);
            }

            foreach (var cell in LevelMap.Current.FireAlarms)
            {
                var button = Spawn<FireAlarmButton>("FireAlarm", cell);
                AddSprite(button.gameObject, TrickSprites.Alarm, SortingOrders.TapMarker);
            }
        }

        T Spawn<T>(string objectName, Vector2Int cell) where T : TrickInteractable
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            go.transform.position = level.CellToWorld(cell);
            var component = go.AddComponent<T>();
            component.Init(this, cell);
            return component;
        }

        static void AddSprite(GameObject go, Sprite sprite, int order)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
        }

        GameObject Visual(string objectName, Vector2Int cell, Sprite sprite, float size, int order = SortingOrders.TapMarker)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            go.transform.position = level.CellToWorld(cell);
            go.transform.localScale = Vector3.one * size;
            AddSprite(go, sprite, order);
            return go;
        }

        // ---------------------------------------------------------------- update

        void Update()
        {
            if (level == null || (gm != null && gm.WorldStopped)) return;
            if (GameInput.Ability) UseLocalAbility();
            if (GameInput.Whistle) WhistleLocal();
            if (NetSession.IsClient) return;
            UpdatePhones();
            UpdateTraps();
            if (duckPending) OfferDuck();
            TrapCount = traps.Count;
        }

        // ---------------------------------------------------------------- ball and coin

        bool Throw(ItemKind item, TrickKind kind, Vector2Int cell, PlayerController2D user)
        {
            // never on the other side of a wall
            var target = level.NearestWalkableInSight(cell, user.Position);
            if (!target.HasValue) return false;
            Vector2 to = level.CellToWorld(target.Value);
            thrown.RemoveAll(t => t == null);
            NetSession.SendThrow(user.Position, to, item);
            thrown.Add(ThrownItem.Spawn(parent, user.Position, to, item, () =>
            {
                Wave(to, ThrowNoise);
                NearestHears(kind, target.Value, ThrowNoise, 4f, "Что это было?");
            }));
            return true;
        }

        // A sound ring on both screens.
        void Wave(Vector2 at, float radius)
        {
            NetSession.SendWave(at, radius);
            SoundWave.Spawn(parent, at, radius);
        }

        // The nearest teacher who hears it walks over; a strict one only looks that way.
        void NearestHears(TrickKind kind, Vector2Int cell, float radius, float seconds, string bubble)
        {
            Vector2 at = level.CellToWorld(cell);
            TeacherAI nearest = null;
            float best = radius;
            foreach (var t in TeacherAI.All)
            {
                float d = Vector2.Distance(t.Position, at);
                if (d > radius || !t.CanBeDistracted) continue;
                if (t.Has(TeacherTrait.Strict)) t.Distract(kind, cell, seconds, bubble);
                else if (d <= best) { best = d; nearest = t; }
            }
            if (nearest != null) nearest.Distract(kind, cell, seconds, bubble);
        }

        // ---------------------------------------------------------------- phone

        bool PlacePhone(Vector2Int cell, PlayerController2D user)
        {
            if (!level.IsWalkable(cell) || !InSight(cell, user)) return Refuse("Телефон кладут на пол");
            phones.Add(new Phone
            {
                Cell = cell,
                RingAt = Time.time + PhoneDelay,
                Visual = Prop(TrickKind.Phone, cell),
            });
            return true;
        }

        void UpdatePhones()
        {
            for (int i = phones.Count - 1; i >= 0; i--)
            {
                var phone = phones[i];
                if (phone.Taken || (phone.Rang && Time.time >= phone.GoneAt))
                {
                    Destroy(phone.Visual);
                    phones.RemoveAt(i);
                    continue;
                }
                if (Time.time < phone.RingAt) continue;

                if (Time.time >= phone.NextWave)
                {
                    phone.NextWave = Time.time + 1.2f;
                    Wave(level.CellToWorld(phone.Cell), PhoneNoise);
                }
                if (phone.Rang) continue;
                phone.Rang = true;
                phone.GoneAt = Time.time + PhoneGiveUpSeconds;
                Ring(phone);
            }
        }

        void Ring(Phone phone)
        {
            Vector2 at = level.CellToWorld(phone.Cell);
            foreach (var t in TeacherAI.All)
            {
                bool hears = Vector2.Distance(t.Position, at) <= PhoneNoise ||
                             (t.Has(TeacherTrait.PhoneInRoom) && SameRoom(level.WorldToCell(t.Position), phone.Cell));
                if (!hears) continue;
                t.Distract(TrickKind.Phone, phone.Cell, 6f, "Опять телефон…", onArrive: teacher =>
                {
                    if (phone.Taken) return false;
                    phone.Taken = true; // the first one there confiscates it
                    return true;
                });
            }
        }

        static bool SameRoom(Vector2Int a, Vector2Int b)
        {
            foreach (var room in LevelMap.Rooms)
                if (room.Area.Contains(a)) return room.Area.Contains(b);
            return false;
        }

        // ---------------------------------------------------------------- tap and tray

        public void OpenTap(SinkTap tap)
        {
            tap.TurnOn(TapSeconds);
            var cell = level.NearestWalkable(tap.Cell);
            if (!cell.HasValue) return;

            TeacherAI nearest = null;
            float best = TapRange;
            foreach (var t in TeacherAI.All)
            {
                float d = Vector2.Distance(t.Position, tap.Position);
                if (d <= best && t.CanBeDistracted && t.CanReach(cell.Value)) { best = d; nearest = t; }
            }
            if (nearest == null) return;
            string bubble = nearest.Has(TeacherTrait.Messy) ? "Кто тут балуется!" : "Кто не закрыл кран?";
            nearest.Distract(TrickKind.Water, cell.Value, 6f, bubble, focus: tap.Position, onArrive: teacher =>
            {
                tap.TurnOff();
                return true;
            });
        }

        public void DropTray(Vector2Int cell)
        {
            Vector2 at = level.CellToWorld(cell);
            Wave(at, TrayNoise);
            var floor = level.NearestWalkable(cell);
            if (!floor.HasValue) return;
            RectInt cafeteria = RoomArea("Столовая");
            foreach (var t in TeacherAI.All)
                if (cafeteria.Contains(level.WorldToCell(t.Position)) && Vector2.Distance(t.Position, at) <= TrayNoise)
                    t.Distract(TrickKind.Tray, floor.Value, 4f, "Что за грохот?!", focus: at);
        }

        static RectInt RoomArea(string name)
        {
            foreach (var room in LevelMap.Rooms)
                if (room.Text == name) return room.Area;
            return default;
        }

        // ---------------------------------------------------------------- chatty student

        public bool SendStudent(StudentNPC student)
        {
            TeacherAI nearest = null;
            float best = StudentRange;
            foreach (var t in TeacherAI.All)
            {
                if (t.Has(TeacherTrait.Strict) || !t.CanBeDistracted) continue;
                float d = Vector2.Distance(t.Position, student.transform.position);
                if (d <= best) { best = d; nearest = t; }
            }
            if (nearest == null) return false;
            student.AskTeacher(nearest);
            return true;
        }

        // ---------------------------------------------------------------- traps

        bool Refuse(string reason)
        {
            ItemUse.Refusal = reason;
            return false;
        }

        bool InSight(Vector2Int cell, PlayerController2D user) => level.HasLineOfSight(user.Position, level.CellToWorld(cell));

        public bool HasTrap(TrickKind kind)
        {
            if (NetSession.IsClient) return HasClientProp(kind);
            foreach (var trap in traps)
                if (trap.Kind == kind) return true;
            return false;
        }

        bool TrapAt(Vector2Int cell)
        {
            foreach (var trap in traps)
                if (trap.Cells.Contains(cell)) return true;
            return false;
        }

        /// <summary>The teacher saw a trap on this cell being set and walks around it.</summary>
        public bool IsAvoided(TeacherAI teacher, Vector2Int cell)
        {
            foreach (var trap in traps)
                if (trap.Witnesses.Contains(teacher) && trap.Cells.Contains(cell)) return true;
            return false;
        }

        public bool KnowsAny(TeacherAI teacher)
        {
            foreach (var trap in traps)
                if (trap.Witnesses.Contains(teacher)) return true;
            return false;
        }

        void AddTrap(Trap trap, PlayerController2D user)
        {
            traps.Add(trap);
            if (gm != null && gm.SuspicionGrace) return;
            foreach (var t in TeacherAI.All)
                if (t.SeesPlayerNow(user))
                {
                    trap.Witnesses.Add(t);
                    trap.Immune.Add(t);
                    t.NoticeTrap();
                }
        }

        bool PlaceSoap(Vector2Int cell, PlayerController2D user)
        {
            if (traps.Count >= MaxTraps) return Refuse(TooMany);
            if (!level.IsWalkable(cell) || !InSight(cell, user) || level.IsExit(cell) || TrapAt(cell)) return Refuse("Мыло кладут на свободный пол");
            var trap = new Trap { Kind = TrickKind.Soap };
            trap.Cells.Add(cell);
            trap.Visuals.Add(Prop(TrickKind.Soap, cell));
            AddTrap(trap, user);
            return true;
        }

        public bool SpillPuddle(Vector2Int fountain, PlayerController2D user)
        {
            ItemUse.Refusal = null;
            if (traps.Count >= MaxTraps) return Refuse(TooMany);
            var trap = new Trap { Kind = TrickKind.Puddle, ExpiresAt = Time.time + PuddleSeconds };
            for (int dx = -1; dx <= 1; dx++)
            {
                var cell = fountain + new Vector2Int(dx, -1); // in front of the fountain
                if (!level.IsWalkable(cell) || TrapAt(cell)) continue;
                trap.Cells.Add(cell);
                trap.Visuals.Add(Prop(TrickKind.Puddle, cell));
            }
            if (trap.Cells.Count == 0) return false;
            AddTrap(trap, user);
            return true;
        }

        bool PlaceBucket(Vector2Int cell, PlayerController2D user)
        {
            if (traps.Count >= MaxTraps) return Refuse(TooMany);
            if (LevelMap.At(cell.x, cell.y) != 'D' || !InSight(cell, user) || TrapAt(cell)) return Refuse("Ведро ставят над дверью класса");
            var trap = new Trap { Kind = TrickKind.Bucket };
            trap.Cells.Add(cell);
            // the whole doorway (two cells wide)
            foreach (var side in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                if (LevelMap.At(cell.x + side.x, cell.y + side.y) == 'D') trap.Cells.Add(cell + side);
            trap.Visuals.Add(Prop(TrickKind.Bucket, cell));
            AddTrap(trap, user);
            return true;
        }

        public bool GlueChair(Vector2Int chair, PlayerController2D user)
        {
            ItemUse.Refusal = null;
            if (traps.Count >= MaxTraps) return Refuse(TooMany);
            if (HasTrap(TrickKind.Glue)) return Refuse("Стул уже намазан");
            var trap = new Trap { Kind = TrickKind.Glue };
            trap.Cells.Add(chair);
            trap.Visuals.Add(Prop(TrickKind.Glue, chair));
            AddTrap(trap, user);
            return true;
        }

        // Aiming the glue at a desk works like the Action button.
        bool UseGlueAt(Vector2Int cell, PlayerController2D user)
        {
            foreach (var config in level.Teachers)
                if (config.sitEvery > 0f && LevelMap.At(cell.x, cell.y) == 'T' && (config.sitCell - cell).sqrMagnitude <= 4)
                    return GlueChair(config.sitCell, user);
            return Refuse("Клей — для учительского стула");
        }

        void UpdateTraps()
        {
            for (int i = traps.Count - 1; i >= 0; i--)
            {
                var trap = traps[i];
                bool used = Time.time >= trap.ExpiresAt;
                if (!used)
                    foreach (var t in TeacherAI.All)
                    {
                        if (!t.CanBeTrapped || trap.Immune.Contains(t) || !Touches(t, trap)) continue;
                        // one go per teacher, whether it worked or not
                        trap.Immune.Add(t);
                        // a puddle stays for the next one, everything else is used up
                        bool worked = t.SpringTrap(trap.Kind);
                        if (trap.Kind == TrickKind.Puddle) continue;
                        if (worked)
                        {
                            used = true;
                            break;
                        }
                        trap.Witnesses.Add(t); // saw through it: will take it away
                    }
                if (!used) used = UpdateConfiscation(trap);
                if (used) RemoveTrap(i);
            }
        }

        // Sends a free witness to the trap. True when nobody can get there and the time is up.
        bool UpdateConfiscation(Trap trap)
        {
            if (trap.Witnesses.Count == 0) return false;
            Vector2Int cell = trap.Cells[0];
            foreach (var t in trap.Witnesses)
                if (t.IsConfiscating(cell))
                {
                    trap.ConfiscateAt = float.PositiveInfinity;
                    return false;
                }

            TeacherAI stuck = null;
            foreach (var t in trap.Witnesses)
            {
                if (!t.IsFreeToConfiscate) continue;
                if (t.Confiscate(cell, () => traps.Contains(trap), () =>
                    {
                        int index = traps.IndexOf(trap);
                        if (index >= 0) RemoveTrap(index);
                    }))
                {
                    trap.ConfiscateAt = float.PositiveInfinity;
                    return false;
                }
                stuck = t;
            }

            // The timeout only runs while a free witness is actually stuck; if every witness is
            // busy (chase, distraction...), wait until one is free again.
            if (stuck == null)
            {
                trap.ConfiscateAt = float.PositiveInfinity;
                return false;
            }
            if (float.IsPositiveInfinity(trap.ConfiscateAt))
                trap.ConfiscateAt = Time.time + ConfiscateTimeout;
            if (Time.time < trap.ConfiscateAt) return false;
            stuck.Say(ConfiscateLine);
            return true;
        }

        bool Touches(TeacherAI teacher, Trap trap)
        {
            // glue works only on somebody who sits down
            if (trap.Kind == TrickKind.Glue && !teacher.IsSeated) return false;
            foreach (var cell in trap.Cells)
                if (Vector2.Distance(teacher.Position, level.CellToWorld(cell)) <= TrapReach) return true;
            return false;
        }

        void RemoveTrap(int index)
        {
            foreach (var visual in traps[index].Visuals) Destroy(visual);
            traps.RemoveAt(index);
        }

        // ---------------------------------------------------------------- rubber duck

        // The approach cell of a trophy case: a free cell next to it.
        Vector2Int? FrontOf(Vector2Int cell)
        {
            foreach (var side in new[] { Vector2Int.left, Vector2Int.down, Vector2Int.right, Vector2Int.up })
                if (level.IsWalkable(cell + side)) return cell + side;
            return null;
        }

        bool GuardCanSee(Vector2Int cell)
        {
            var front = FrontOf(cell);
            if (!front.HasValue) return false;
            foreach (var t in TeacherAI.All)
                if (t.Has(TeacherTrait.DuckFan) && t.CanReach(front.Value)) return true;
            return false;
        }

        public bool PlaceDuck(Vector2Int cell)
        {
            ItemUse.Refusal = null;
            if (DuckPlaced) return Refuse("Уточка уже на витрине");
            if (!GuardCanSee(cell)) return Refuse("Отсюда охранник её не увидит");
            duckCell = cell;
            duck = Prop(TrickKind.Duck, cell);
            duckPending = true;
            return true;
        }

        bool UseDuckAt(Vector2Int cell, PlayerController2D user) =>
            LevelMap.At(cell.x, cell.y) == 'G' ? PlaceDuck(cell) : Refuse("Уточка — для витрины у охранника");

        // Waits until the guard is free to notice it.
        void OfferDuck()
        {
            var front = FrontOf(duckCell);
            if (!front.HasValue) return;
            foreach (var t in TeacherAI.All)
                if (t.Has(TeacherTrait.DuckFan) &&
                    t.Distract(TrickKind.Duck, front.Value, 8f, "Это что за уточка?", focus: level.CellToWorld(duckCell)) >= 0f)
                    duckPending = false;
        }

        // ---------------------------------------------------------------- fire alarm

        public void StartAlarm()
        {
            if (AlarmUsed) return;
            AlarmUsed = true;
            int i = 0;
            foreach (var t in TeacherAI.All)
                t.Distract(TrickKind.FireAlarm, AssemblyCells[i++ % AssemblyCells.Length], AlarmSeconds,
                    "Пожар! Все в холл!", timed: true);
            foreach (var s in parent.parent.GetComponentsInChildren<StudentNPC>()) s.Alarm(AlarmSeconds);
        }

        // ---------------------------------------------------------------- whistle (two players)

        /// <summary>The T key or the HUD button: teasing the teachers so that the partner can slip past.</summary>
        public void WhistleLocal()
        {
            var local = PlayerController2D.Local;
            if (!GameFlow.Coop || local == null || (gm != null && gm.InputBlocked)) return;
            if (NetSession.IsClient) NetSession.SendWhistle();
            else Whistle(local);
        }

        /// <summary>Everybody in range comes to look; nobody gets used to it.</summary>
        public void Whistle(PlayerController2D user)
        {
            if (!GameFlow.Coop || user.IsDetained || user.IsHidden) return;
            if (Time.time < whistleReadyAt[user.Slot])
            {
                user.Interaction.Say("Дай отдышаться");
                return;
            }
            whistleReadyAt[user.Slot] = Time.time + WhistleRecharge;
            Wave(user.Position, WhistleRange);
            NoiseSystem2D.Emit(user.Position, WhistleRange);
        }

        // ---------------------------------------------------------------- hero tricks

        /// <summary>The V key or the HUD button of this device's player.</summary>
        public void UseLocalAbility()
        {
            var local = PlayerController2D.Local;
            if (local == null || !LevelMap.Current.HeroTricks || (gm != null && gm.InputBlocked)) return;
            if (NetSession.IsClient) NetSession.SendAbility();
            else UseAbility(local);
        }

        /// <summary>Leo: radio-controlled car. Zoe: the principal's voice.</summary>
        public void UseAbility(PlayerController2D user)
        {
            if (!LevelMap.Current.HeroTricks || AbilityCooldown(user.Slot) > 0f) return;
            if (user.IsHidden || user.IsDetained || (gm != null && gm.WorldStopped)) return;
            if (user.Hero == Hero.Zoe) UsePrincipalVoice(user);
            else LaunchRcCar(user);
        }

        // Teachers around go to the principal's office.
        void UsePrincipalVoice(PlayerController2D user)
        {
            abilityReadyAt[user.Slot] = Time.time + VoiceRecharge;
            Wave(user.Position, VoiceRange);
            foreach (var t in TeacherAI.All)
                if (Vector2.Distance(t.Position, user.Position) <= VoiceRange)
                    t.Distract(TrickKind.PrincipalVoice, OfficeCell, 6f, "Иду, директор!");
        }

        // Drives straight ahead until something is in the way, then buzzes: the nearest teacher goes to look.
        void LaunchRcCar(PlayerController2D user)
        {
            Vector2 f = user.Facing;
            var step = Mathf.Abs(f.x) >= Mathf.Abs(f.y)
                ? new Vector2Int(f.x >= 0f ? 1 : -1, 0) : new Vector2Int(0, f.y >= 0f ? 1 : -1);
            var cell = level.WorldToCell(user.Position);
            int cells = 0;
            while (cells < CarMaxCells && level.IsWalkable(cell + step)) { cell += step; cells++; }
            if (cells < CarMinCells)
            {
                user.Interaction.Say("Машинке тут не разогнаться: повернись к коридору");
                return;
            }
            abilityReadyAt[user.Slot] = Time.time + CarRecharge;
            Vector2 to = level.CellToWorld(cell);
            NetSession.SendCar(user.Position, to);
            cars.RemoveAll(c => c == null);
            cars.Add(RcCar.Spawn(parent, user.Position, to, () =>
            {
                Wave(to, CarNoise);
                NearestHears(TrickKind.RcCar, cell, CarNoise, 6f, "Чья это машинка?");
            }));
        }

        // ---------------------------------------------------------------- placed things and the network

        // What is lying around, looks the same on the host and on the client.
        GameObject Prop(TrickKind kind, Vector2Int cell)
        {
            switch (kind)
            {
                case TrickKind.Phone: return Visual("Phone", cell, TrickSprites.Icon(ItemKind.Phone), 0.6f);
                case TrickKind.Soap: return Visual("Soap", cell, TrickSprites.Icon(ItemKind.Soap), 0.6f);
                case TrickKind.Puddle: return Visual("Puddle", cell, TrickSprites.Puddle, 1.1f);
                case TrickKind.Bucket: return Visual("Bucket", cell, TrickSprites.Icon(ItemKind.Bucket), 0.7f, SortingOrders.Aim);
                case TrickKind.Glue: return Visual("Glue", cell, TrickSprites.Icon(ItemKind.Glue), 0.4f);
                case TrickKind.Duck: return Visual("Duck", cell, TrickSprites.Icon(ItemKind.Duck), 0.7f);
                default: return null;
            }
        }

        bool HasClientProp(TrickKind kind)
        {
            foreach (var prop in clientProps.Keys)
                if (prop.Kind == kind) return true;
            return false;
        }

        public void WriteNet(LevelSnapshot s)
        {
            s.TrapCount = (byte)traps.Count;
            s.AlarmUsed = AlarmUsed;
            for (int slot = 0; slot < 2; slot++) s.AbilityCooldown[slot] = AbilityCooldown(slot);
            foreach (var trap in traps)
                if (trap.Kind == TrickKind.Bucket) s.Props.Add(new PropNetState(trap.Kind, trap.Cells[0])); // one bucket over a wide door
                else foreach (var cell in trap.Cells) s.Props.Add(new PropNetState(trap.Kind, cell));
            foreach (var phone in phones) s.Props.Add(new PropNetState(TrickKind.Phone, phone.Cell));
            if (duck != null) s.Props.Add(new PropNetState(TrickKind.Duck, duckCell));
        }

        public void ApplyNet(LevelSnapshot s)
        {
            TrapCount = s.TrapCount;
            AlarmUsed = s.AlarmUsed;
            for (int slot = 0; slot < 2; slot++) abilityReadyAt[slot] = Time.time + s.AbilityCooldown[slot];
            foreach (var old in new List<PropNetState>(clientProps.Keys))
                if (!s.Props.Contains(old))
                {
                    Destroy(clientProps[old]);
                    clientProps.Remove(old);
                }
            foreach (var prop in s.Props)
                if (!clientProps.ContainsKey(prop)) clientProps[prop] = Prop(prop.Kind, prop.Cell);
        }

        // ---------------------------------------------------------------- reset

        /// <summary>After a catch: nothing placed stays. Habituation is kept (it lives in the teachers).</summary>
        void ResetForCatch()
        {
            for (int i = traps.Count - 1; i >= 0; i--) RemoveTrap(i);
            foreach (var phone in phones) Destroy(phone.Visual);
            phones.Clear();
            foreach (var item in thrown)
                if (item != null) Destroy(item.gameObject);
            thrown.Clear();
            foreach (var car in cars)
                if (car != null) Destroy(car.gameObject);
            cars.Clear();
            foreach (var tap in taps) tap.TurnOff();
            if (duck != null)
            {
                Destroy(duck);
                duck = null;
                duckPending = false;
                foreach (var box in boxes) box.Empty = false; // the duck is back in the box
            }
            foreach (var s in parent.parent.GetComponentsInChildren<StudentNPC>()) s.ResetToHome();
        }
    }
}
