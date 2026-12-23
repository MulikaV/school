using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HellSchool
{
    /// <summary>All levels in playing order. Every next one adds one new idea and one more pair of eyes.</summary>
    public static class Levels
    {
        // the usual checkpoints of the way through the cafeteria
        static void NorthCorridor(LevelDefinition level, char order) => level.Fill(17, 28, 1, 4, order);
        // at both western doors of the cafeteria, whichever way the player came
        static void CafeteriaDoor(LevelDefinition level, char order) => level.Fill(44, 18, 1, 4, order);
        static void EastPassage(LevelDefinition level, char order) => level.Fill(63, 14, 1, 7, order);

        // The lower corridor and the cloakroom are locked: the only way to the hall is through the cafeteria.
        static void CloseSouthEast(LevelDefinition level)
        {
            level.Fill(53, 8, 4, 1, 'N');
            level.Fill(57, 10, 1, 2, 'N');
        }

        static readonly Vector2Int[] Trays =
        {
            new Vector2Int(48, 16), new Vector2Int(50, 22), new Vector2Int(56, 21),
        };

        // Miller on duty in the teachers' room: at the window, now and then at her desk next to the phone.
        static TeacherConfig MillerInStaffRoom()
        {
            var miller = SchoolTeachers.Miller();
            miller.spawnCell = new Vector2Int(56, 40);
            miller.sitCell = new Vector2Int(60, 40);
            miller.visionRange = 7f;
            return miller;
        }

        // Without the lower corridor Thompson only walks the south one.
        static TeacherConfig ThompsonInSouthCorridor()
        {
            var thompson = SchoolTeachers.Thompson();
            thompson.spawnCell = new Vector2Int(47, 11);
            thompson.waypoints = new[] { new Vector2Int(47, 11), new Vector2Int(54, 11), new Vector2Int(24, 11) };
            return thompson;
        }

        // From level 2 on the guard stands right in front of the exit: he has to be lured away or passed
        // while he looks the other way.
        static TeacherConfig ClarkAtTheDoor()
        {
            var clark = SchoolTeachers.Clark();
            clark.spawnCell = new Vector2Int(77, 12);
            clark.facings = new[] { new Vector2(-1f, -0.7f), new Vector2(-1f, 0.7f) };
            return clark;
        }

        static readonly Vector2Int[] ToiletToCafeteria =
        {
            new Vector2Int(8, 29), new Vector2Int(30, 29), new Vector2Int(42, 28), new Vector2Int(42, 20), new Vector2Int(54, 20),
        };

        public static readonly IReadOnlyList<LevelDefinition> All = new[]
        {
            new LevelDefinition
            {
                Name = "Уровень 1 · Первый звонок",
                Goal = "Выберись из класса 108 и дойди до главного выхода",
                Tip = "Держись за спинами учителей. Кто бежит напролом, того у двери догонят",
                Start = new Vector2Int(3, 35),
                Changes = level =>
                {
                    CloseSouthEast(level);
                    NorthCorridor(level, '1');
                    CafeteriaDoor(level, '2');
                    EastPassage(level, '3');
                },
                Teachers = new System.Func<TeacherConfig>[] { SchoolTeachers.Miller, SchoolTeachers.Peterson, SchoolTeachers.Clark },
                CoopTeachers = new System.Func<TeacherConfig>[] { SchoolTeachers.Bradley },
                Items = new[]
                {
                    new ItemSpawn(ItemKind.Ball, 22, 30), // north corridor, on Mr. Peterson's route
                    new ItemSpawn(ItemKind.Ball, 70, 22), // entrance hall
                },
                Decoration = "FJwT",
            },
            new LevelDefinition
            {
                Name = "Уровень 2 · Перемена",
                Goal = "Из туалета к выходу: по звонку спрячься в толпе",
                Tip = "Скоро звонок. Пригнись (C) и иди внутри толпы: спокойный учитель тебя не заметит",
                Start = new Vector2Int(5, 20),
                Changes = level =>
                {
                    CloseSouthEast(level);
                    NorthCorridor(level, '1');
                    CafeteriaDoor(level, '2');
                    EastPassage(level, '3');
                },
                Teachers = new System.Func<TeacherConfig>[] { SchoolTeachers.Peterson, SchoolTeachers.Bradley, ClarkAtTheDoor },
                CoopTeachers = new System.Func<TeacherConfig>[] { ThompsonInSouthCorridor },
                Items = new[]
                {
                    new ItemSpawn(ItemKind.Coin, 34, 30), // north corridor, next to the chatting group
                    new ItemSpawn(ItemKind.Coin, 50, 14), // cafeteria, next to the chatting group
                    new ItemSpawn(ItemKind.Ball, 70, 22), // entrance hall
                },
                Trays = Trays,
                ExtraStudents = SchoolStudents.Group(ToiletToCafeteria)
                    .Concat(SchoolStudents.Group(ToiletToCafeteria.Reverse().ToArray())).ToArray(),
                FirstBell = 8f,
                BellEvery = 45f,
                Decoration = "FJBT",
            },
            new LevelDefinition
            {
                Name = "Уровень 3 · Телефон",
                Goal = "Забери свой телефон из учительской и уходи",
                Tip = "Миллер села в учительской. Клей лежит в классе, а трюк героя на кнопке V",
                Start = new Vector2Int(33, 40),
                Changes = level =>
                {
                    CloseSouthEast(level);
                    CafeteriaDoor(level, '1');
                    EastPassage(level, '3');
                    level.Fill(60, 39, 2, 1, 'T'); // Miller's desk
                },
                Teachers = new System.Func<TeacherConfig>[] { MillerInStaffRoom, SchoolTeachers.Peterson, SchoolTeachers.Bradley, ClarkAtTheDoor },
                CoopTeachers = new System.Func<TeacherConfig>[] { ThompsonInSouthCorridor },
                Items = new[]
                {
                    new ItemSpawn(ItemKind.Glue, 31, 36), // classroom 110, near the start
                    new ItemSpawn(ItemKind.Ball, 39, 30), // north corridor
                    new ItemSpawn(ItemKind.Coin, 50, 14), // cafeteria, next to the chatting group
                    new ItemSpawn(ItemKind.Ball, 70, 22), // entrance hall
                },
                Trays = Trays,
                HeroTricks = true,
                Objective = new LevelObjective
                {
                    Cell = new Vector2Int(63, 39),
                    Todo = "Забери телефон в учительской",
                    Done = "Телефон у тебя. К главному выходу!",
                    Action = "Забрать телефон",
                    CheckpointOrder = 2,
                },
            },
            // everything at once, the whole floor open
            new LevelDefinition
            {
                Name = "Вся школа · тренировка",
                Goal = "Весь этаж открыт, все учителя, все трюки",
                Start = new Vector2Int(3, 35),
                Changes = level =>
                {
                    NorthCorridor(level, '1');
                    CafeteriaDoor(level, '2');
                    level.Fill(32, 10, 1, 3, '2');
                    EastPassage(level, '3');
                    level.Fill(65, 2, 1, 4, '3');
                },
                Teachers = new System.Func<TeacherConfig>[] { SchoolTeachers.Miller, SchoolTeachers.Peterson, SchoolTeachers.Bradley, SchoolTeachers.Thompson, SchoolTeachers.Clark },
                Items = new[]
                {
                    new ItemSpawn(ItemKind.Glue, 2, 38),   // classroom 108, by the west wall near the start
                    new ItemSpawn(ItemKind.Ball, 22, 30),  // north corridor, on Mr. Peterson's route
                    new ItemSpawn(ItemKind.Coin, 50, 14),  // cafeteria, next to the chatting group
                    new ItemSpawn(ItemKind.Phone, 37, 15), // classroom 112, middle of the level
                    new ItemSpawn(ItemKind.Ball, 70, 22),  // entrance hall
                },
                Trays = Trays,
                HeroTricks = true,
            },
        };
    }
}
