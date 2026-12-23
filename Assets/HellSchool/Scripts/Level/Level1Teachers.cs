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
            // Classroom 108: stands at the board (north wall), 5 s facing it, 2 s facing the room.
            new TeacherConfig
            {
                name = "Миссис Миллер",
                traits = TeacherTrait.PhoneInRoom,
                // every 20 s she sits behind her desk (between the board and the desk) for 3 s
                sitEvery = 20f,
                sitSeconds = 3f,
                sitCell = new Vector2Int(6, 43),
                look = new CharacterLook
                {
                    skin = new Color32(244, 204, 168, 255), hair = new Color32(116, 66, 44, 255),
                    hairStyle = HairStyle.Bun,
                    shirt = new Color32(146, 82, 178, 255), trousers = new Color32(132, 70, 164, 255), skirt = true,
                    accessory = Accessory.Glasses,
                    bodyScale = 1f,
                },
                mode = TeacherMode.Post,
                spawnCell = new Vector2Int(9, 43),
                facings = new[] { Vector2.up, Vector2.down },
                facingSeconds = new[] { 5f, 2f },
                visionRange = 9.5f,
                visionAngle = 80f,
            },
            // Duty teacher: big loop around classroom 112 (north corridor, central corridor, south corridor,
            // west passage). Four corners: peek before turning, or follow behind him.
            new TeacherConfig
            {
                name = "Мистер Петерсон",
                traits = TeacherTrait.Messy | TeacherTrait.Whistle,
                look = new CharacterLook
                {
                    skin = new Color32(232, 180, 142, 255), hair = new Color32(110, 100, 96, 255),
                    hairStyle = HairStyle.Bald,
                    shirt = new Color32(148, 154, 168, 255), trousers = new Color32(104, 108, 122, 255),
                    accessory = Accessory.Whistle,
                    bodyScale = 1.05f, wide = true,
                },
                mode = TeacherMode.Patrol,
                spawnCell = new Vector2Int(30, 30),
                waypoints = new[] { new Vector2Int(30, 30), new Vector2Int(42, 30), new Vector2Int(42, 11), new Vector2Int(19, 11), new Vector2Int(19, 30) },
                loop = true,
                waitSeconds = 1f,
                visionRange = 5f,
                visionAngle = 70f,
            },
            // History teacher: teachers' room -> cafeteria -> east passage -> back to the teachers' room.
            new TeacherConfig
            {
                name = "Мистер Брэдли",
                traits = TeacherTrait.ReadsOnTheGo | TeacherTrait.LongTalker,
                look = new CharacterLook
                {
                    skin = new Color32(240, 196, 156, 255), hair = new Color32(56, 38, 34, 255),
                    hairStyle = HairStyle.Short,
                    shirt = new Color32(142, 96, 58, 255), trousers = new Color32(86, 68, 56, 255),
                    accessory = Accessory.Tie | Accessory.Beard,
                    bodyScale = 1f, wide = true,
                },
                mode = TeacherMode.Patrol,
                spawnCell = new Vector2Int(58, 37),
                waypoints = new[] { new Vector2Int(58, 37), new Vector2Int(52, 23), new Vector2Int(58, 19), new Vector2Int(64, 19), new Vector2Int(64, 31) },
                loop = true,
                waitSeconds = 2f,
                visionRange = 5f,
                visionAngle = 70f,
            },
            // Head of studies: south corridor, the turn and the lower corridor by the principal's office.
            // The cloakroom is the way around her.
            new TeacherConfig
            {
                name = "Вице-директор Томпсон",
                traits = TeacherTrait.Strict,
                look = new CharacterLook
                {
                    skin = new Color32(244, 208, 180, 255), hair = new Color32(178, 180, 192, 255),
                    hairStyle = HairStyle.Bun,
                    shirt = new Color32(40, 52, 104, 255), trousers = new Color32(34, 44, 90, 255), skirt = true,
                    accessory = Accessory.Clipboard,
                    bodyScale = 1f,
                },
                mode = TeacherMode.Patrol,
                spawnCell = new Vector2Int(47, 11),
                waypoints = new[] { new Vector2Int(47, 11), new Vector2Int(54, 11), new Vector2Int(54, 3), new Vector2Int(62, 3) },
                inspectRadius = 2f,
                inspectChance = 0.5f,
                loop = false,
                waitSeconds = 2f,
                visionRange = 5f,
                visionAngle = 70f,
            },
            // Guard Clark: at his desk in the entrance hall, looks west-south-west then west-north-west.
            // Pass above him while he looks down and below him while he looks up.
            new TeacherConfig
            {
                name = "Охранник Кларк",
                traits = TeacherTrait.DuckFan | TeacherTrait.Leashed,
                leashRadius = 6f,
                look = new CharacterLook
                {
                    skin = new Color32(172, 120, 86, 255), hair = new Color32(36, 28, 32, 255),
                    hairStyle = HairStyle.Short,
                    shirt = new Color32(52, 54, 66, 255), trousers = new Color32(40, 42, 52, 255),
                    accessory = Accessory.Cap,
                    accent = new Color32(38, 40, 52, 255),
                    bodyScale = 1.1f, wide = true,
                },
                mode = TeacherMode.Post,
                spawnCell = new Vector2Int(74, 15),
                facings = new[] { new Vector2(-1f, -0.5f), new Vector2(-1f, 0.5f) },
                turnSeconds = 3f,
                knockRadius = 4f,
                knockSeconds = 10f,
                visionRange = 6f,
                visionAngle = 60f,
            },
        };
    }
}
