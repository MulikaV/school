using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// Teachers of level 1. Cells use the same coordinates as <see cref="LevelMap.At"/>
    /// (x to the right, y = 0 is the BOTTOM row). Vision angles are full cone angles.
    /// </summary>
    public static class Level1Teachers
    {
        public static readonly IReadOnlyList<TeacherConfig> All = new List<TeacherConfig>
        {
            // Classroom 108: stands at the board (west wall), mostly faces it, glances at the room.
            new TeacherConfig
            {
                name = "Мария Ивановна",
                color = new Color(0.86f, 0.30f, 0.45f),
                mode = TeacherMode.Post,
                spawnCell = new Vector2Int(2, 7),
                facings = new[] { Vector2.left, Vector2.right },
                facingSeconds = new[] { 5f, 2f },
                visionRange = 6f,
                visionAngle = 70f,
            },
            // Duty teacher: ping-pong along the locker corridor on the 8th row.
            // Only the bottom row y = 4 stays fully outside his cone (row 5 is partly visible),
            // so a careful student can slip past along the lower wall.
            new TeacherConfig
            {
                name = "Дежурный Петров",
                color = new Color(0.30f, 0.55f, 0.85f),
                mode = TeacherMode.Patrol,
                spawnCell = new Vector2Int(14, 8),
                waypoints = new[] { new Vector2Int(14, 8), new Vector2Int(32, 8) },
                loop = false,
                waitSeconds = 2f,
                visionRange = 5f,
                visionAngle = 70f,
            },
            // Guard Clark: hall before the fountain, looks west and slightly down, then west and slightly up (swap lanes when he turns).
            new TeacherConfig
            {
                name = "Охранник Кларк",
                color = new Color(0.25f, 0.30f, 0.38f),
                mode = TeacherMode.Post,
                spawnCell = new Vector2Int(51, 7),
                facings = new[] { new Vector2(-1f, -0.53f), new Vector2(-1f, 0.53f) },
                turnSeconds = 3f,
                visionRange = 6f,
                visionAngle = 60f,
            },
        };
    }
}
