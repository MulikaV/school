using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>Name of a room: drawn faintly on the floor at <see cref="Cell"/>, shown in the HUD inside <see cref="Area"/>.</summary>
    public readonly struct RoomLabel
    {
        public readonly string Text;
        public readonly Vector2Int Cell;
        /// <summary>Cells of the room (x, y of the bottom-left cell, then width and height).</summary>
        public readonly RectInt Area;

        public RoomLabel(string text, Vector2Int cell, RectInt area)
        {
            Text = text;
            Cell = cell;
            Area = area;
        }
    }

    /// <summary>
    /// Floor plan of the school as ASCII art, top row first. Edit the map here. All levels use this one floor;
    /// <see cref="LevelDefinition"/> changes single cells (start, checkpoints, shutters) and says who and what is there.
    ///
    /// Floors (walkable, each has its own colour):
    ///   .  corridor        ,  classroom / gym    :  toilet tiles
    ///   ;  cafeteria       ~  office carpet      =  entrance hall      -  cloakroom
    /// Markers (walkable):
    ///   D  door            P  player start       X  exit
    ///   1 2 3  checkpoint; the digit is its order along the route. Adjacent equal digits form one zone,
    ///          the same digit may appear on alternative routes. Only a higher order replaces the respawn point.
    /// Walls and tall props (block walking AND sight):
    ///   #  wall            L  lockers            k  cloakroom rack     s  toilet stall
    ///   S  stairs (closed) M  chalkboard         G  trophy case        F  water fountain
    ///   Y  locker with a star (hide inside)      Z  toilet stall with a door (hide inside)
    ///   N  closed roller shutter (part of the school that is locked on this level)
    /// Low props (block walking only, teachers see over them):
    ///   d  student desk    T  teacher desk       t  cafeteria table    b  bench
    ///   c  counter/cupboard                      w  sink               p  plant
    ///   J  janitor cart    B  Lost &amp; Found box
    /// Pickups (walkable):
    ///   O  the secret cardboard box
    /// Hiding next to props (automatic): d t T desks and tables, p plant, k coat rack.
    ///
    /// The floor under a prop or marker is taken from the nearest floor cell of the same room.
    /// A room without a 'D' (109, 105, gym) is locked.
    /// </summary>
    public static class LevelMap
    {
        /// <summary>The level being played; every query below answers for it.</summary>
        public static LevelDefinition Current { get; private set; } = Levels.All[0];

        public static void Load(LevelDefinition level) => Current = level;

        public static string Name => Current.Name;

        /// <summary>The floor without any level changes.</summary>
        public static readonly string[] BaseRows =
        {
            "################################################################################",
            "##,,,MMMMMMMMM,,#,,,,,,,,,,,,#,,,MMMMMMM,,#.SSSSSS.################,,,,,,,,,,,,#",
            "##,,,,,,,,,,,,,,#,,,,,,,,,,,,#,,,,,,,,,,,,#.SSSSSS.################,,,,,,,,,,,,#",
            "##,,,TT,,,,,,,,,#,,,,,,,,,,,,#,,,,,,TT,,,,#.SSSSSS.################,,,,,,,,,,,,#",
            "##,,,,,,,,,,,,,,#,,dd,dd,dd,,#,,,,,,,,,,,,#.SSSSSS.################,,,,,,,,,,,,#",
            "##,,,,,,,,,,,,,,#,,,,,,,,,,,,#,,,,,,,,,,,,#.SSSSSS.#~~~~~~~~~~~~~p#,,,,,,,,,,,,#",
            "##,,,d,,d,,d,,d,#,,,,,,,,,,,,#,,,,,,,,,,,,#.SSSSSS.#~~~~~~~~~~~~~~#,,,,,,,,,,,,#",
            "##,,,,,,,,,,,,,,#,,dd,dd,dd,,#,,dd,dd,dd,,#........#c~~~~~~~~~~~~~#,,,,,,,,,,,,#",
            "##,,,,,,,,,,,,,,#,,,,,,,,,,,,#,,,,,,,,,,,,#........#c~~~~~~~~~~~~~#,,,,,,,,,,,,#",
            "##,,,d,,d,,d,,d,#,,,,,,,,,,,,#,,,,,,,,,,,,#........#c~~~~~~~~~~~~~#,,,,,,,,,,,,#",
            "##,P,,,,,,,,,,,,#,,dd,dd,dd,,#,,dd,dd,dd,,#........#c~~~tttttt~~~~#,,,,,,,,,,,,#",
            "##,,,,,,,,,,,,,,#,,,,,,,,,,,,#,,,,,,,,,,,,#........#c~~~tttttt~~~~#,,,,,,,,,,,,#",
            "##,,,,,,,,,,,,,,#,,,,,,,,,,,,#,,,,,,,,,,,,#........#c~~~tttttt~~~~#,,,,,,,,,,,,#",
            "############DD#################DD###########......##c~~~~~~~~~~~~~#,,,,,,,,,,,,#",
            "##p......bb......1.LLLYLLLLLL.....LLLYLL......F....#~~~~~~~~~~~~~~#,,,,,,,,,,,,#",
            "##...............1.................................#~~~~~~~~~~~~~~#,bbb,,,bbb,,#",
            "##...............1.................................#~~~~~~~~~~~~~~#,,,,,,,,,,,,#",
            "##...............1................................p#~~~~~~~~~~~~~p#,,,,,,,,,,,,#",
            "####DD#######DD###...###DD##############.....##########DD######DD###############",
            "##:::::::#:::::::#...#,,,,,,,,,,,,,,,,,#.....#;;;;;;;;;;;;;;p#....#p====GGG===p#",
            "##:::::::#:::::::#...#,,,,,,,,,,,,,,,,,#.....#;ccccc;;;;;;;;;#L...#============#",
            "##w::::::#::::::w#...#,,,,,,,,,,,,,,,,,#.....#;;;;;;;;;;;;;;;#L...#============#",
            "##w::::::#::::::w#...#,,,dd,,dd,,dd,,,,#22222#;;;;;;;;;;;;;;;#L333#==bbb=======#",
            "##w::::::#::::::w#...#,,,,,,,,,,,,,,,,,#.....#;;ttt;;;ttt;;;;#L...#============#",
            "##w::::::#::::::w#...#T,,,,,,,,,,,,,,,,D.....#;;ttt;;;ttt;;;;#L...#============#",
            "##:::::::#:::::::#...#T,,dd,,dd,,dd,,,,D.....D;;;;;;;;;;;;;;;#....D===========G#",
            "##:::::::#:::::::#...#,,,,,,,,,,,,,,,,,#.....D;;;;;;;;;;;;;;;#....D===========G#",
            "##:::::::#:::::::#...#,,,,,,,,,,,,,,,,,#L....#;;;;;;;;;;;;;;;#....D============#",
            "##::Z:Z::#::Z:Z::#...#,,,dd,,dd,,dd,,,,#L....#;;ttt;;;ttt;;;;D....#==========YL#",
            "##::s:s::#::s:s::#...#,,,,,,,,,,,,,,,,,#L....#;;ttt;;;ttt;;;;D....#========T===#",
            "##::s:s::#::s:s::#...#,,,,,,,,,,,,,,,,,#L....#;;;;;;;;;;;;;;;#....#========T===#",
            "##::s:s::#::s:s::#...#,,,,,,,,,,,,,,,,,#.....#;;;;;;;;;;;;;;;#....#========T==p#",
            "##################...##############DD###.....######################============X",
            "##....LLLLLLYLL..........LLLYLLL2................YGG.....#--------#============X",
            "##..............................2........................D-k-k-k--#=B==========X",
            "##p.............................2........................D-k-k-k--#============X",
            "######################DD###########DD#########DD#####....#-k-k-k--#===========p#",
            "##,,,,,,,,,,,,,#,,,,,,,,,,,,,,,#.........#~~~~~~~~~~#....#-k-k-k--#============#",
            "##,,,,,,,,,,,,,#,,,,,,,,,,,,,,,#.........#~~~~~~~~~~#....#--------#==bbb=======#",
            "##,,dd,dd,dd,,,#,,,,,,,,,,,,,,,#........k#c~~~~~~~~~#....#####DD###============#",
            "##,,,,,,,,,,,,,#,,d,,d,,d,,d,,,#........k#c~~~~~~~~~#............3#============#",
            "##,,,,,,,,,,,,,#,,,,,,,,,,,,,,,#........k#c~~~~~~~~~#............3D============#",
            "##,,dd,dd,dd,,,#,,d,,d,,d,,d,,,#.JJ.....k#c~~TTTT~~~#............3D============#",
            "##,,,,,,,,,,,,,#,,,,,,,,,,,,,,,#..O.....k#c~~~~~~~~~#............3#============#",
            "##,,,,,,,,,,,,,#,,,,,,,,,,,,,,,#.........#~~~~~~~~~p###############p==========p#",
            "################################################################################",
        };

        public static readonly IReadOnlyList<RoomLabel> Rooms = new[]
        {
            new RoomLabel("108", new Vector2Int(9, 37), new RectInt(2, 33, 14, 12)),
            new RoomLabel("109", new Vector2Int(23, 43), new RectInt(17, 33, 12, 12)),
            new RoomLabel("110", new Vector2Int(36, 41), new RectInt(30, 33, 12, 12)),
            new RoomLabel("Лестница", new Vector2Int(46, 35), new RectInt(43, 33, 8, 12)),
            new RoomLabel("Учительская", new Vector2Int(58, 30), new RectInt(52, 28, 14, 13)),
            new RoomLabel("Спортзал", new Vector2Int(73, 36), new RectInt(67, 28, 12, 17)),
            new RoomLabel("Туалет М", new Vector2Int(5, 20), new RectInt(2, 14, 7, 13)),
            new RoomLabel("Туалет Д", new Vector2Int(13, 20), new RectInt(10, 14, 7, 13)),
            new RoomLabel("112", new Vector2Int(30, 25), new RectInt(22, 14, 17, 13)),
            new RoomLabel("Столовая", new Vector2Int(52, 19), new RectInt(46, 14, 15, 13)),
            new RoomLabel("105", new Vector2Int(8, 7), new RectInt(2, 1, 13, 8)),
            new RoomLabel("106", new Vector2Int(23, 7), new RectInt(16, 1, 15, 8)),
            new RoomLabel("Каптёрка", new Vector2Int(36, 5), new RectInt(32, 1, 9, 8)),
            new RoomLabel("Директор", new Vector2Int(46, 6), new RectInt(42, 1, 10, 8)),
            new RoomLabel("Гардероб", new Vector2Int(61, 7), new RectInt(58, 7, 8, 6)),
            new RoomLabel("Выход", new Vector2Int(75, 11), new RectInt(67, 1, 12, 26)),
        };

        public static int Width => BaseRows[0].Length;
        public static int Height => BaseRows.Length;

        /// <summary>Character at cell (x, y); y = 0 is the BOTTOM row (world-up). Returns '#' outside the map.</summary>
        public static char At(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return '#';
            return Current.Cell(x, y);
        }

        public static bool IsFloor(char c) => ".,:;~=-".IndexOf(c) >= 0;
        /// <summary>Walls and tall props: they block walking and sight.</summary>
        public static bool IsTall(char c) => "#LksSMGFYZN".IndexOf(c) >= 0;
        /// <summary>Low furniture: blocks walking, not sight.</summary>
        public static bool IsLow(char c) => "dTtbcwpJB".IndexOf(c) >= 0;
    }
}
