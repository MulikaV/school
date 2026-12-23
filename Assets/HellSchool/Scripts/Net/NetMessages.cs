using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HellSchool
{
    /// <summary>First byte of every message. The numbers are part of the protocol: only append, and raise
    /// <see cref="NetSession.ProtocolVersion"/> when anything changes.</summary>
    public enum NetMessage : byte
    {
        Hello = 1,
        Ping,
        // host -> client
        Level,
        Menu,
        Snapshot,
        Say,
        Banner,
        TeacherLine,
        Wave,
        Throw,
        Car,
        Knock,
        // client -> host
        ClientState,
        Interact,
        RemoveBox,
        UseItem,
        Ability,
        Rescue,
        Whistle,
    }

    /// <summary>A player as the other device needs to see them.</summary>
    public struct PlayerNetState
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public Vector2 Facing;
        public bool Moving, Running, Crouching, Detained, Boxed;
        /// <summary>Number of the locker or stall the player is in, 0 = none.</summary>
        public int SpotId;
        public byte Epoch;
        public float DetainedUntil;
        public byte Item0, Item1;

        public void Write(BinaryWriter w)
        {
            w.WriteVector(Position);
            w.WriteVector(Velocity);
            w.WriteVector(Facing);
            w.Write((byte)((Moving ? 1 : 0) | (Running ? 2 : 0) | (Crouching ? 4 : 0) | (Detained ? 8 : 0) | (Boxed ? 16 : 0)));
            w.Write((ushort)SpotId);
            w.Write(Epoch);
            w.Write(DetainedUntil);
            w.Write(Item0);
            w.Write(Item1);
        }

        public static PlayerNetState Read(BinaryReader r)
        {
            var s = new PlayerNetState { Position = r.ReadVector(), Velocity = r.ReadVector(), Facing = r.ReadVector() };
            byte flags = r.ReadByte();
            s.Moving = (flags & 1) != 0;
            s.Running = (flags & 2) != 0;
            s.Crouching = (flags & 4) != 0;
            s.Detained = (flags & 8) != 0;
            s.Boxed = (flags & 16) != 0;
            s.SpotId = r.ReadUInt16();
            s.Epoch = r.ReadByte();
            s.DetainedUntil = r.ReadFinite();
            s.Item0 = ReadItem(r);
            s.Item1 = ReadItem(r);
            return s;
        }

        static byte ReadItem(BinaryReader r)
        {
            byte item = r.ReadByte();
            if (item > Enum.GetValues(typeof(ItemKind)).Length) throw new InvalidDataException("unknown item");
            return item;
        }
    }

    public struct TeacherNetState
    {
        public Vector2 Position;
        public float Angle, Speed, Suspicion;
        public bool Chasing, Fallen, Shown, Sitting;

        public void Write(BinaryWriter w)
        {
            w.WriteVector(Position);
            w.Write(Angle);
            w.Write(Speed);
            w.Write(Suspicion);
            w.Write((byte)((Chasing ? 1 : 0) | (Fallen ? 2 : 0) | (Shown ? 4 : 0) | (Sitting ? 8 : 0)));
        }

        public static TeacherNetState Read(BinaryReader r)
        {
            var s = new TeacherNetState
            {
                Position = r.ReadVector(), Angle = r.ReadFinite(), Speed = r.ReadFinite(), Suspicion = r.ReadFinite(),
            };
            byte flags = r.ReadByte();
            s.Chasing = (flags & 1) != 0;
            s.Fallen = (flags & 2) != 0;
            s.Shown = (flags & 4) != 0;
            s.Sitting = (flags & 8) != 0;
            return s;
        }
    }

    public struct StudentNetState
    {
        public Vector2 Position;
        public Vector2 Facing;
        public float Speed;
        public bool Sitting;

        public void Write(BinaryWriter w)
        {
            w.WriteVector(Position);
            w.WriteVector(Facing);
            w.Write(Speed);
            w.Write(Sitting);
        }

        public static StudentNetState Read(BinaryReader r) => new StudentNetState
        {
            Position = r.ReadVector(), Facing = r.ReadVector(), Speed = r.ReadFinite(), Sitting = r.ReadBoolean(),
        };
    }

    /// <summary>A trap, a phone or the duck lying somewhere.</summary>
    public readonly struct PropNetState : IEquatable<PropNetState>
    {
        public readonly TrickKind Kind;
        public readonly Vector2Int Cell;

        public PropNetState(TrickKind kind, Vector2Int cell)
        {
            Kind = kind;
            Cell = cell;
        }

        public bool Equals(PropNetState other) => Kind == other.Kind && Cell == other.Cell;
        public override bool Equals(object obj) => obj is PropNetState other && Equals(other);
        public override int GetHashCode() => (int)Kind * 10007 + Cell.x * 101 + Cell.y;
    }

    /// <summary>
    /// The whole changing state of the level, sent by the host 20 times a second (about 1.5 KB). Being complete,
    /// it also brings a client that has just joined up to date.
    /// </summary>
    public class LevelSnapshot
    {
        const int MaxList = 1000;

        public float Elapsed, ExitProgress;
        public bool Won, Frozen, ObjectiveDone, AlarmUsed;
        public byte CheckpointOrder, TrapCount;
        public ushort CatchCount, ComboCount;
        public readonly float[] AbilityCooldown = new float[2];
        public Vector2 BoxPosition;
        public readonly List<PlayerNetState> Players = new List<PlayerNetState>();
        public readonly List<TeacherNetState> Teachers = new List<TeacherNetState>();
        public readonly List<StudentNetState> Students = new List<StudentNetState>();
        public readonly List<PropNetState> Props = new List<PropNetState>();
        /// <summary><see cref="Interactable.NetState"/> of every interactable in the order of their numbers.</summary>
        public readonly List<byte> Objects = new List<byte>();

        public void Write(BinaryWriter w)
        {
            w.Write(Elapsed);
            w.Write(ExitProgress);
            w.Write((byte)((Won ? 1 : 0) | (Frozen ? 2 : 0) | (ObjectiveDone ? 4 : 0) | (AlarmUsed ? 8 : 0)));
            w.Write(CheckpointOrder);
            w.Write(TrapCount);
            w.Write(CatchCount);
            w.Write(ComboCount);
            w.Write(AbilityCooldown[0]);
            w.Write(AbilityCooldown[1]);
            w.WriteVector(BoxPosition);
            w.Write((ushort)Players.Count);
            foreach (var p in Players) p.Write(w);
            w.Write((ushort)Teachers.Count);
            foreach (var t in Teachers) t.Write(w);
            w.Write((ushort)Students.Count);
            foreach (var s in Students) s.Write(w);
            w.Write((ushort)Props.Count);
            foreach (var p in Props)
            {
                w.Write((byte)p.Kind);
                w.WriteCell(p.Cell);
            }
            w.Write((ushort)Objects.Count);
            foreach (byte o in Objects) w.Write(o);
        }

        public static LevelSnapshot Read(BinaryReader r)
        {
            var s = new LevelSnapshot { Elapsed = r.ReadFinite(), ExitProgress = r.ReadFinite() };
            byte flags = r.ReadByte();
            s.Won = (flags & 1) != 0;
            s.Frozen = (flags & 2) != 0;
            s.ObjectiveDone = (flags & 4) != 0;
            s.AlarmUsed = (flags & 8) != 0;
            s.CheckpointOrder = r.ReadByte();
            s.TrapCount = r.ReadByte();
            s.CatchCount = r.ReadUInt16();
            s.ComboCount = r.ReadUInt16();
            s.AbilityCooldown[0] = r.ReadFinite();
            s.AbilityCooldown[1] = r.ReadFinite();
            s.BoxPosition = r.ReadVector();
            for (int n = ReadCount(r); n > 0; n--) s.Players.Add(PlayerNetState.Read(r));
            for (int n = ReadCount(r); n > 0; n--) s.Teachers.Add(TeacherNetState.Read(r));
            for (int n = ReadCount(r); n > 0; n--) s.Students.Add(StudentNetState.Read(r));
            for (int n = ReadCount(r); n > 0; n--) s.Props.Add(new PropNetState((TrickKind)r.ReadByte(), r.ReadCell()));
            for (int n = ReadCount(r); n > 0; n--) s.Objects.Add(r.ReadByte());
            return s;
        }

        static int ReadCount(BinaryReader r)
        {
            int n = r.ReadUInt16();
            if (n > MaxList) throw new InvalidDataException("list too long");
            return n;
        }
    }

    public static class NetBinary
    {
        public static void WriteVector(this BinaryWriter w, Vector2 v)
        {
            w.Write(v.x);
            w.Write(v.y);
        }

        public static Vector2 ReadVector(this BinaryReader r) => new Vector2(r.ReadFinite(), r.ReadFinite());

        /// <summary>A number that cannot break the game's arithmetic, whatever the other side sends.</summary>
        public static float ReadFinite(this BinaryReader r)
        {
            float f = r.ReadSingle();
            if (float.IsNaN(f) || float.IsInfinity(f)) throw new InvalidDataException("not a number");
            return f;
        }

        public static void WriteCell(this BinaryWriter w, Vector2Int cell)
        {
            w.Write((short)cell.x);
            w.Write((short)cell.y);
        }

        public static Vector2Int ReadCell(this BinaryReader r) => new Vector2Int(r.ReadInt16(), r.ReadInt16());
    }
}
