using System;
using System.IO;
using System.Net;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// The network game of two devices. The host runs the whole level; the client sends where its own player
    /// is and what it wants to do, and shows the snapshots it gets back. One object, lives between levels.
    ///
    /// Now it works inside one network (home Wi-Fi, a phone's hotspot, a VPN). For the internet another
    /// <see cref="INetLink"/> is needed, everything else stays.
    /// </summary>
    public class NetSession : MonoBehaviour
    {
        public const int ProtocolVersion = 1;
        const string Magic = "HellSchool";
        const float SendInterval = 0.05f;
        const float PingInterval = 1f;
        const float SilenceLimit = 12f;
        const float HelloLimit = 5f;
        /// <summary>A partner this silent gives way to a newcomer: probably the same one coming back.</summary>
        const float StaleAfter = 3f;

        enum Role { None, Host, Client }

        static NetSession instance;

        static Role CurrentRole => instance != null ? instance.role : Role.None;
        public static bool IsHost => CurrentRole == Role.Host;
        /// <summary>This device only shows what the host computes.</summary>
        public static bool IsClient => CurrentRole == Role.Client && instance.partnerReady;
        public static bool IsConnecting => CurrentRole == Role.Client && !instance.partnerReady;
        public static bool HasPartner => instance != null && instance.partnerReady;
        /// <summary>Two devices are playing: the menu does not stop the level.</summary>
        public static bool Active => HasPartner;
        /// <summary>What the partner has to type; null when not hosting or without a network.</summary>
        public static string Code => IsHost ? instance.code : null;

        Role role;
        string code;
        TcpHost listener;
        TcpJoin joining;
        INetLink link;
        bool partnerReady;
        float linkSince, lastHeard, nextSend, nextPing;

        // ---------------------------------------------------------------- start and stop

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        static NetSession Create(Role role)
        {
            Stop();
            var go = new GameObject("NetSession");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<NetSession>();
            instance.role = role;
            Application.runInBackground = true; // the level must go on while the other window is in front
            return instance;
        }

        /// <summary>Null when everything is fine, otherwise what went wrong.</summary>
        public static string StartHost()
        {
            var session = Create(Role.Host);
            var address = LocalAddress.Find();
            if (address == null)
            {
                Stop();
                return "Нет сети: подключись к Wi-Fi";
            }
            try
            {
                session.listener = new TcpHost();
            }
            catch (Exception e)
            {
                Debug.LogWarning("HellSchool: cannot open port " + TcpHost.Port + ": " + e.Message);
                Stop();
                return "Не получилось создать игру: порт " + TcpHost.Port + " занят другой программой";
            }
            session.code = JoinCode.Encode(address);
            return null;
        }

        /// <summary>Null when connecting has begun, otherwise what is wrong with the code.</summary>
        public static string Join(string typed)
        {
            var address = JoinCode.Decode(typed);
            if (address == null) return "Такого кода не бывает, проверь цифры";
            Create(Role.Client).joining = new TcpJoin(address);
            return null;
        }

        public static void Stop()
        {
            if (instance == null) return;
            var old = instance;
            instance = null;
            old.CloseAll();
            Destroy(old.gameObject);
        }

        void OnDestroy()
        {
            CloseAll();
            if (instance == this) instance = null;
        }

        void CloseAll()
        {
            partnerReady = false;
            joining?.Dispose();
            joining = null;
            link?.Dispose();
            link = null;
            listener?.Dispose();
            listener = null;
        }

        // The client is on its own again: back to the menu.
        static void LeaveToMenu(string message)
        {
            Stop();
            GameFlow.ToMenu(message);
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            if (role == Role.Host) AcceptPartner();
            else if (joining != null) FinishJoining();
            if (instance != this || link == null) return;

            Receive();
            if (instance != this || link == null) return;

            float now = Time.realtimeSinceStartup;
            if (!link.IsOpen || now - lastHeard > SilenceLimit || (!partnerReady && now - linkSince > HelloLimit))
            {
                LinkLost();
                return;
            }
            if (!partnerReady) return;

            if (now >= nextPing)
            {
                nextPing = now + PingInterval;
                Send(NetMessage.Ping, null);
            }
            if (now < nextSend || GameFlow.InMenu || GameFlow.RebuildPending || GameManager2D.Instance == null) return;
            nextSend = now + SendInterval;
            if (role == Role.Host) Send(NetMessage.Snapshot, w => Capture().Write(w));
            else if (PlayerController2D.Local != null) Send(NetMessage.ClientState, w => PlayerController2D.Local.CaptureOwn().Write(w));
        }

        void AcceptPartner()
        {
            TcpLink incoming;
            try
            {
                incoming = listener.TryAccept();
            }
            catch (Exception e)
            {
                Debug.LogWarning("HellSchool: " + e.Message); // hung up while knocking
                return;
            }
            if (incoming == null) return;
            if (link != null && Time.realtimeSinceStartup - lastHeard > StaleAfter) LinkLost();
            if (link != null) incoming.Dispose(); // two are already playing
            else UseLink(incoming);
        }

        void FinishJoining()
        {
            joining.Update();
            if (!joining.Done) return;
            var connected = joining.Link;
            joining = null;
            if (connected == null) LeaveToMenu("Никто не ответил. Вы в одной сети Wi-Fi? Код свежий?");
            else UseLink(connected);
        }

        void UseLink(INetLink connected)
        {
            link = connected;
            linkSince = lastHeard = Time.realtimeSinceStartup;
            Send(NetMessage.Hello, w =>
            {
                w.Write(Magic);
                w.Write(ProtocolVersion);
            });
        }

        void LinkLost()
        {
            bool had = partnerReady;
            link.Dispose();
            link = null;
            partnerReady = false;
            if (role == Role.Client)
            {
                LeaveToMenu(had ? "Связь с хостом потеряна" : "Не пустили: в игре уже двое или это другая версия");
                return;
            }
            if (!had) return;

            GameFlow.PartnerLeft();
            // the host goes on alone, the partner can come back with the same code
            var partner = PlayerController2D.BySlot(1);
            if (partner != null)
            {
                partner.Hiding.ResetForCatch(); // leaves the box behind
                partner.gameObject.SetActive(false);
                Destroy(partner.gameObject);
            }
            var gm = GameManager2D.Instance;
            if (gm == null) return;
            gm.PartnerLeft();
            gm.SetMenuOpen(gm.MenuOpen); // alone, an open menu stops the game again
            gm.ShowLocalBanner("Напарник отключился. Код для входа: " + code, 5f);
        }

        // ---------------------------------------------------------------- receiving

        void Receive()
        {
            // after a level change the rest waits until the new level is built
            while (instance == this && link != null && !GameFlow.RebuildPending && link.TryReceive(out var message))
            {
                lastHeard = Time.realtimeSinceStartup;
                try
                {
                    using (var reader = new BinaryReader(new MemoryStream(message))) Handle((NetMessage)reader.ReadByte(), reader);
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is FormatException || e is ArgumentException)
                {
                    Debug.LogWarning("HellSchool: broken network message, disconnecting: " + e.Message);
                    if (link != null) LinkLost();
                    return;
                }
            }
        }

        void Handle(NetMessage kind, BinaryReader r)
        {
            int run = r.ReadInt32();
            if (kind == NetMessage.Hello)
            {
                if (r.ReadString() != Magic || r.ReadInt32() != ProtocolVersion) throw new InvalidDataException("another game or version");
                if (!partnerReady) PartnerReady();
                return;
            }
            if (!partnerReady || kind == NetMessage.Ping) return;
            if (role == Role.Host) HandleFromClient(kind, run, r);
            else HandleFromHost(kind, run, r);
        }

        void PartnerReady()
        {
            partnerReady = true;
            if (role == Role.Client) GameFlow.ToMenu("Ты в игре! Хост выбирает уровень…");
            else if (!GameFlow.InMenu) GameFlow.Restart(); // joined in the middle: start the level again together
        }

        void HandleFromHost(NetMessage kind, int run, BinaryReader r)
        {
            switch (kind)
            {
                case NetMessage.Level:
                    int index = r.ReadByte();
                    GameFlow.StartFromHost(index, r.ReadByte() == 0 ? Hero.Leo : Hero.Zoe, run);
                    return;
                case NetMessage.Menu:
                    GameFlow.ToMenu("Хост выбирает уровень…");
                    return;
            }

            var level = LevelBuilder2D.Instance;
            var gm = GameManager2D.Instance;
            if (GameFlow.InMenu || run != GameFlow.RunId || level == null || gm == null || TrickSystem.Instance == null) return;
            Transform effects = TrickSystem.Instance.transform;
            switch (kind)
            {
                case NetMessage.Snapshot: Apply(LevelSnapshot.Read(r)); break;
                case NetMessage.Say:
                    if (PlayerController2D.Local != null) PlayerController2D.Local.Interaction.Say(r.ReadString());
                    break;
                case NetMessage.Banner: gm.ShowLocalBanner(r.ReadString(), r.ReadFinite()); break;
                case NetMessage.TeacherLine:
                    int teacher = r.ReadByte();
                    if (teacher < TeacherAI.All.Count) TeacherAI.All[teacher].ShowBubble(r.ReadString());
                    break;
                case NetMessage.Wave: SoundWave.Spawn(effects, r.ReadVector(), r.ReadFinite()); break;
                case NetMessage.Throw: ThrownItem.Spawn(effects, r.ReadVector(), r.ReadVector(), (ItemKind)Mathf.Clamp(r.ReadByte(), 0, (int)ItemKind.Bucket), null); break;
                case NetMessage.Car: RcCar.Spawn(effects, r.ReadVector(), r.ReadVector(), null); break;
                case NetMessage.Knock: TeacherAI.ShowKnock(effects, r.ReadVector()); break;
            }
        }

        void HandleFromClient(NetMessage kind, int run, BinaryReader r)
        {
            var gm = GameManager2D.Instance;
            var partner = PlayerController2D.BySlot(1);
            if (GameFlow.InMenu || run != GameFlow.RunId || gm == null || partner == null) return;
            if (kind == NetMessage.ClientState)
            {
                var state = PlayerNetState.Read(r);
                // sent before the client heard about the last teleport
                if (state.Epoch != partner.Epoch || partner.IsDetained) return;
                var bounds = LevelBuilder2D.Instance.WorldBounds;
                if (bounds.Contains(state.Position)) partner.ApplyRemote(state);
                return;
            }
            if (gm.WorldStopped) return;
            switch (kind)
            {
                case NetMessage.Interact: partner.Interaction.InteractForClient(Interactable.ById(r.ReadUInt16())); break;
                case NetMessage.RemoveBox: partner.Hiding.RemoveBox(); break;
                case NetMessage.UseItem:
                    int slot = r.ReadByte();
                    partner.Items.UseForClient(slot, r.ReadCell());
                    break;
                case NetMessage.Ability: TrickSystem.Instance.UseAbility(partner); break;
                case NetMessage.Rescue: gm.Rescue(partner); break;
                case NetMessage.Whistle: TrickSystem.Instance.Whistle(partner); break;
            }
        }

        // ---------------------------------------------------------------- the level as a snapshot

        static LevelSnapshot Capture()
        {
            var s = new LevelSnapshot();
            GameManager2D.Instance.WriteNet(s);
            TrickSystem.Instance.WriteNet(s);
            for (int slot = 0; slot < 2; slot++)
            {
                var player = PlayerController2D.BySlot(slot);
                if (player != null) s.Players.Add(player.CaptureOwn());
            }
            foreach (var teacher in TeacherAI.All) s.Teachers.Add(teacher.CaptureNet());
            foreach (var student in StudentNPC.All) s.Students.Add(student.CaptureNet());
            foreach (var thing in Interactable.AllNumbered)
            {
                s.Objects.Add(thing.NetState);
                if (thing is BoxPickup) s.BoxPosition = thing.Position;
            }
            return s;
        }

        static void Apply(LevelSnapshot s)
        {
            GameManager2D.Instance.ApplyNet(s);
            TrickSystem.Instance.ApplyNet(s);
            var host = PlayerController2D.BySlot(0);
            var own = PlayerController2D.BySlot(1);
            if (host != null && s.Players.Count > 0)
            {
                host.ApplyHostDecisions(s.Players[0]);
                host.ApplyRemote(s.Players[0]);
            }
            if (own != null && s.Players.Count > 1) own.ApplyHostDecisions(s.Players[1]);
            for (int i = 0; i < TeacherAI.All.Count && i < s.Teachers.Count; i++) TeacherAI.All[i].ApplyNet(s.Teachers[i]);
            for (int i = 0; i < StudentNPC.All.Count && i < s.Students.Count; i++) StudentNPC.All[i].ApplyNet(s.Students[i]);
            for (int i = 0; i < Interactable.AllNumbered.Count && i < s.Objects.Count; i++)
            {
                var thing = Interactable.AllNumbered[i];
                if (thing.RunsOnClient) continue;
                thing.NetState = s.Objects[i];
                if (thing is BoxPickup) thing.transform.position = s.BoxPosition;
            }
        }

        // ---------------------------------------------------------------- sending; all of these do nothing without a partner

        void Send(NetMessage kind, Action<BinaryWriter> content)
        {
            if (link == null) return;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((byte)kind);
                writer.Write(GameFlow.RunId);
                content?.Invoke(writer);
                writer.Flush();
                link.Send(stream.ToArray());
            }
        }

        static void FromHost(NetMessage kind, Action<BinaryWriter> content)
        {
            if (IsHost && HasPartner) instance.Send(kind, content);
        }

        static void FromClient(NetMessage kind, Action<BinaryWriter> content)
        {
            if (IsClient) instance.Send(kind, content);
        }

        public static void AnnounceLevel() => FromHost(NetMessage.Level, w =>
        {
            w.Write((byte)GameFlow.LevelIndex);
            w.Write((byte)GameFlow.FirstHero);
        });

        public static void AnnounceMenu() => FromHost(NetMessage.Menu, null);
        public static void SendSay(string text) => FromHost(NetMessage.Say, w => w.Write(text));

        public static void SendBanner(string text, float seconds) => FromHost(NetMessage.Banner, w =>
        {
            w.Write(text);
            w.Write(seconds);
        });

        public static void SendTeacherLine(TeacherAI teacher, string text)
        {
            if (!IsHost || string.IsNullOrEmpty(text)) return;
            for (int i = 0; i < TeacherAI.All.Count; i++)
                if (TeacherAI.All[i] == teacher)
                {
                    FromHost(NetMessage.TeacherLine, w =>
                    {
                        w.Write((byte)i);
                        w.Write(text);
                    });
                    return;
                }
        }

        public static void SendWave(Vector2 at, float radius) => FromHost(NetMessage.Wave, w =>
        {
            w.WriteVector(at);
            w.Write(radius);
        });

        public static void SendThrow(Vector2 from, Vector2 to, ItemKind kind) => FromHost(NetMessage.Throw, w =>
        {
            w.WriteVector(from);
            w.WriteVector(to);
            w.Write((byte)kind);
        });

        public static void SendCar(Vector2 from, Vector2 to) => FromHost(NetMessage.Car, w =>
        {
            w.WriteVector(from);
            w.WriteVector(to);
        });

        public static void SendKnock(Vector2 at) => FromHost(NetMessage.Knock, w => w.WriteVector(at));

        public static void SendInteract(int id) => FromClient(NetMessage.Interact, w => w.Write((ushort)id));
        public static void SendRemoveBox() => FromClient(NetMessage.RemoveBox, null);
        public static void SendAbility() => FromClient(NetMessage.Ability, null);
        public static void SendWhistle() => FromClient(NetMessage.Whistle, null);
        public static void SendRescue() => FromClient(NetMessage.Rescue, null);

        public static void SendUseItem(int slot, Vector2Int cell) => FromClient(NetMessage.UseItem, w =>
        {
            w.Write((byte)slot);
            w.WriteCell(cell);
        });
    }
}
