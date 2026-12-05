namespace HellSchool
{
    /// <summary>
    /// Floor plan of level 1 as ASCII art, top row first. Edit the map here.
    /// Legend:
    ///   #  wall                      .  floor
    ///   L  locker (blocks, later a hiding spot)
    ///   D  classroom door (floor)    P  player start (floor)
    ///   X  exit (floor, marked)      F  water fountain (blocks)
    ///   C  checkpoint (floor, marked; adjacent C cells form one checkpoint)
    /// Layout: classroom 108 on the left, a long corridor with lockers,
    /// a hall with the fountain, and the main exit doors on the far right.
    /// </summary>
    public static class LevelMap
    {
        public const string Name = "Уровень 1 · Первый звонок";

        public static readonly string[] Rows =
        {
            "############################################################",
            "############################################################",
            "############################################################",
            "#...........##LLLLLLDLLLLLLDLLLLLL######D#####......F.....##",
            "#...........#......................C........C.............##",
            "#...........#......................C........C.............XX",
            "#.....P.....D......................C........C.............XX",
            "#...........D......................C........C.............XX",
            "#...........#......................C........C.............XX",
            "#...........#......................C........C.............##",
            "#...........######D#####LLLLLLLLLL####D#######............##",
            "############################################################",
            "############################################################",
            "############################################################",
        };

        public static int Width => Rows[0].Length;
        public static int Height => Rows.Length;

        /// <summary>Character at cell (x, y); y = 0 is the BOTTOM row (world-up). Returns '#' outside the map.</summary>
        public static char At(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return '#';
            return Rows[Height - 1 - y][x];
        }
    }
}
