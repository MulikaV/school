using System;
using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    public readonly struct ItemSpawn
    {
        public readonly ItemKind Kind;
        public readonly Vector2Int Cell;

        public ItemSpawn(ItemKind kind, int x, int y)
        {
            Kind = kind;
            Cell = new Vector2Int(x, y);
        }
    }

    /// <summary>Something that has to be taken before the exit opens.</summary>
    public class LevelObjective
    {
        public Vector2Int Cell;
        /// <summary>HUD line before and after it is taken.</summary>
        public string Todo;
        public string Done;
        /// <summary>Text of the action button.</summary>
        public string Action;
        /// <summary>Taking it is also a checkpoint with this order number.</summary>
        public int CheckpointOrder;
    }

    /// <summary>
    /// One level: changes to the common floor plan (<see cref="LevelMap.BaseRows"/>) and who and what is on it.
    /// Plain data. The host and the client of a network game build the same level from the same definition,
    /// so the order of the lists must not depend on anything but the definition and the number of players.
    /// </summary>
    public class LevelDefinition
    {
        public string Name;
        /// <summary>One sentence for the level list.</summary>
        public string Goal;
        /// <summary>Advice shown for a few seconds at the start.</summary>
        public string Tip;

        public Vector2Int Start;
        /// <summary>Cells changed on this level. The start and checkpoint marks of the base map are always
        /// removed first, so list here every checkpoint the level needs.</summary>
        public Action<LevelDefinition> Changes;

        public Func<TeacherConfig>[] Teachers = Array.Empty<Func<TeacherConfig>>();
        /// <summary>Extra adults when two are playing.</summary>
        public Func<TeacherConfig>[] CoopTeachers = Array.Empty<Func<TeacherConfig>>();
        public ItemSpawn[] Items = Array.Empty<ItemSpawn>();
        public StudentSpawn[] ExtraStudents = Array.Empty<StudentSpawn>();
        /// <summary>Cafeteria table cells with a tray; each crashes once.</summary>
        public Vector2Int[] Trays = Array.Empty<Vector2Int>();
        /// <summary>Red fire alarm buttons (walkable cells by a wall), at most one per level.</summary>
        public Vector2Int[] FireAlarms = Array.Empty<Vector2Int>();
        /// <summary>Map characters that are only decoration here (a fountain without a puddle and so on).</summary>
        public string Decoration = "";
        /// <summary>Leo's radio-controlled car and Zoe's principal voice.</summary>
        public bool HeroTricks;
        public LevelObjective Objective;

        /// <summary>Seconds of the first bell and between bells; 0 = no bell. Groups of students set off at a bell.</summary>
        public float FirstBell;
        public float BellEvery;

        /// <summary>Where a caught player waits for the partner (two players only): the nearest one is used.</summary>
        public Vector2Int[] DetentionCells = { new Vector2Int(36, 34), new Vector2Int(35, 22), new Vector2Int(27, 7) };

        char[,] cells;

        /// <summary>Adults of this level in spawn order.</summary>
        public List<TeacherConfig> CreateTeachers(int playerCount)
        {
            var list = new List<TeacherConfig>();
            foreach (var make in Teachers) list.Add(make());
            if (playerCount > 1)
                foreach (var make in CoopTeachers) list.Add(make());
            return list;
        }

        public List<StudentSpawn> CreateStudents()
        {
            var list = new List<StudentSpawn>(SchoolStudents.Everyday);
            list.AddRange(ExtraStudents);
            return list;
        }

        // ---------------------------------------------------------------- map

        /// <summary>Character of a cell inside the map; y = 0 is the bottom row.</summary>
        public char Cell(int x, int y)
        {
            if (cells == null) BuildCells();
            return cells[x, y];
        }

        void BuildCells()
        {
            int width = LevelMap.Width, height = LevelMap.Height;
            cells = new char[width, height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    char c = LevelMap.BaseRows[height - 1 - y][x];
                    cells[x, y] = c == 'P' ? ',' : char.IsDigit(c) ? '.' : c;
                }
            cells[Start.x, Start.y] = 'P';
            Changes?.Invoke(this);
        }

        /// <summary>For <see cref="Changes"/>: replaces a rectangle of cells (bottom-left corner first).</summary>
        public void Fill(int x, int y, int width, int height, char c)
        {
            for (int dx = 0; dx < width; dx++)
                for (int dy = 0; dy < height; dy++)
                    cells[x + dx, y + dy] = c;
        }
    }
}
