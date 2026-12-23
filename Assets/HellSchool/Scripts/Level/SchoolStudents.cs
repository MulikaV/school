using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    public readonly struct StudentSpawn
    {
        public readonly StudentRole Role;
        public readonly Vector2Int Cell;
        /// <summary>Offset from the cell centre in world units.</summary>
        public readonly Vector2 Offset;
        public readonly Vector2 Facing;
        /// <summary>Area a wanderer strolls in.</summary>
        public readonly RectInt Area;
        /// <summary>Way of a <see cref="StudentRole.Group"/>: walked there at one bell and back at the next.</summary>
        public readonly Vector2Int[] Route;

        public StudentSpawn(StudentRole role, Vector2Int cell, Vector2 offset, Vector2 facing, RectInt area = default,
            Vector2Int[] route = null)
        {
            Route = route;
            Role = role;
            Cell = cell;
            Offset = offset;
            Facing = facing;
            Area = area;
        }
    }

    /// <summary>
    /// Students that are always there: who is where. Levels add groups of their own. Cells use the same coordinates as <see cref="LevelMap.At"/>.
    /// Looks are random but the same on every start.
    /// </summary>
    public static class SchoolStudents
    {
        public static readonly IReadOnlyList<StudentSpawn> Everyday = new[]
        {
            // 108: at desks, facing the board
            Seat(5, 39, Vector2.up), Seat(11, 39, Vector2.up), Seat(8, 36, Vector2.up), Seat(14, 36, Vector2.up),
            // 110
            Seat(33, 38, Vector2.up), Seat(38, 38, Vector2.up), Seat(35, 35, Vector2.up),
            // 112: the teacher's desk is on the west wall
            Seat(26, 23, Vector2.left), Seat(33, 20, Vector2.left), Seat(29, 17, Vector2.left),
            // 106
            Seat(18, 5, Vector2.up), Seat(24, 3, Vector2.up),

            // north corridor, by the lockers
            // (groups of three are big enough to blend into)
            Chat(35, 29, 0.1f, 0f, Vector2.right), Chat(36, 29, -0.1f, 0f, Vector2.left), Chat(36, 28, -0.4f, 0.1f, Vector2.up),
            // entrance hall
            Chat(72, 22, 0.1f, 0f, Vector2.right), Chat(73, 22, -0.1f, 0f, Vector2.left), Chat(73, 21, -0.4f, 0.1f, Vector2.up),
            // south corridor
            Chat(8, 11, 0.1f, 0f, Vector2.right), Chat(9, 11, -0.1f, 0f, Vector2.left), Chat(9, 10, -0.4f, 0.1f, Vector2.up),

            Wander(5, 29, new RectInt(2, 28, 26, 4)),
            Wander(30, 11, new RectInt(8, 10, 34, 3)),
            Wander(42, 22, new RectInt(40, 14, 5, 17)),
            Wander(57, 21, new RectInt(46, 14, 15, 13)),
            Wander(70, 4, new RectInt(67, 1, 11, 12)),

            // cafeteria group (added last so the looks of the others stay the same)
            Chat(52, 14, 0.1f, 0f, Vector2.right), Chat(53, 14, -0.1f, 0f, Vector2.left), Chat(53, 15, -0.4f, -0.1f, Vector2.down),
        };

        static StudentSpawn Seat(int x, int y, Vector2 facing) =>
            // on the chair, a bit below the desk
            new StudentSpawn(StudentRole.Seated, new Vector2Int(x, y), new Vector2(0f, -0.4f), facing);

        static StudentSpawn Chat(int x, int y, float dx, float dy, Vector2 facing) =>
            new StudentSpawn(StudentRole.Chatting, new Vector2Int(x, y), new Vector2(dx, dy), facing);

        static StudentSpawn Wander(int x, int y, RectInt area) =>
            new StudentSpawn(StudentRole.Wandering, new Vector2Int(x, y), Vector2.zero, Vector2.down, area);

        /// <summary>Four friends who walk a route together: big enough a crowd to hide in.</summary>
        public static IEnumerable<StudentSpawn> Group(params Vector2Int[] route)
        {
            foreach (var offset in new[] { new Vector2(-0.5f, 0.4f), new Vector2(0.5f, 0.4f), new Vector2(-0.5f, -0.4f), new Vector2(0.5f, -0.4f) })
                yield return new StudentSpawn(StudentRole.Group, route[0], offset, -offset, default, route);
        }

        // ---------------------------------------------------------------- looks

        static readonly Color32[] Skins =
        {
            new Color32(250, 214, 180, 255), new Color32(240, 194, 152, 255),
            new Color32(206, 150, 106, 255), new Color32(146, 98, 68, 255),
        };
        static readonly Color32[] Hairs =
        {
            new Color32(44, 34, 40, 255), new Color32(92, 58, 36, 255), new Color32(150, 92, 46, 255),
            new Color32(232, 190, 90, 255), new Color32(196, 90, 44, 255),
        };
        // uniform-ish shirts; no bright red, that is the hero's hoodie
        static readonly Color32[] Shirts =
        {
            new Color32(236, 238, 244, 255), new Color32(142, 190, 232, 255), new Color32(52, 70, 124, 255),
            new Color32(70, 130, 92, 255), new Color32(124, 50, 66, 255), new Color32(130, 134, 148, 255),
        };
        static readonly Color32[] Bottoms =
        {
            new Color32(54, 60, 90, 255), new Color32(66, 66, 74, 255), new Color32(82, 118, 170, 255),
            new Color32(140, 112, 80, 255), new Color32(120, 56, 80, 255),
        };
        static readonly Color32[] Packs =
        {
            new Color32(80, 160, 90, 255), new Color32(240, 170, 50, 255),
            new Color32(150, 100, 200, 255), new Color32(50, 150, 180, 255),
        };

        public static CharacterLook Look(int index)
        {
            var random = new System.Random(1000 + index * 37);
            Color32 Pick(Color32[] from) => from[random.Next(from.Length)];

            bool girl = random.Next(2) == 0;
            var look = new CharacterLook
            {
                skin = Pick(Skins),
                hair = Pick(Hairs),
                hairStyle = girl
                    ? new[] { HairStyle.Long, HairStyle.Ponytail, HairStyle.Bun }[random.Next(3)]
                    : HairStyle.Short,
                shirt = Pick(Shirts),
                trousers = Pick(Bottoms),
                skirt = girl && random.Next(2) == 0,
                accent = Pick(Packs),
                bodyScale = random.Next(2) == 0 ? 0.8f : 0.85f,
            };
            if (random.Next(5) < 2) look.accessory |= Accessory.Backpack;
            if (random.Next(6) == 0) look.accessory |= Accessory.Glasses;
            return look;
        }
    }
}
