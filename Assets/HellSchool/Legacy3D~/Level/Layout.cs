using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// All level coordinates in one place (meters, Y up). Floor plan, top view:
    ///
    ///   z=15  +-------- Room 104 --------+      +-------- Room 108 --------+
    ///         |  Coach Hammond (health)  |      |  Homeroom (your desk)    |
    ///         |  mirror, desk, chair     |      |  marker, hall pass, glue |
    ///   z=3   +-----------[door]---------+------+-----------[door]---------+
    ///         |  lockers   main corridor   trophy case, fountain, lockers  |
    ///   z=-3  +-------------------------------------------------------------+
    ///        x=-22                         x=0                          x=22
    /// </summary>
    public static class Layout
    {
        public const float WallH = 3f, WallT = 0.2f;
        public const float CorrMinX = -22f, CorrMaxX = 22f, CorrMinZ = -3f, CorrMaxZ = 3f;
        public const float RoomMinZ = 3f, RoomMaxZ = 15f;
        public const float AMinX = -18f, AMaxX = -2f;
        public const float BMinX = 2f, BMaxX = 18f;
        public const float ADoorX = -10f, BDoorX = 10f, DoorW = 1.8f, DoorH = 2.4f;

        public static readonly float[] DeskRowsZ = { 5.6f, 7.6f, 9.6f };
        public static readonly float[] DeskColsA = { -15.5f, -13.5f, -6.5f, -4.5f };
        public static readonly float[] DeskColsB = { 4.5f, 6.5f, 13.5f, 15.5f };

        // Room 104 (Coach)
        public static readonly Vector3 BoardA = new Vector3(-10f, 0f, 14.9f);
        public static readonly Vector3 CoachDesk = new Vector3(-7f, 0f, 12.5f);
        public static readonly Vector3 CoachChair = new Vector3(-7f, 0f, 13.6f);
        public static readonly Vector3 Shaker = new Vector3(-6.5f, 0.78f, 12.4f);
        public static readonly Vector3 Mirror = new Vector3(-17.88f, 1.55f, 12f);

        // Room 108 (homeroom)
        public static readonly Vector3 BoardB = new Vector3(10f, 0f, 14.9f);
        public static readonly Vector3 TeacherDeskB = new Vector3(10f, 0f, 12.5f);
        public static readonly Vector3 PlayerSeat = new Vector3(13.5f, 0f, 6.95f);
        public static readonly Vector3 ShelfB = new Vector3(17.6f, 0f, 11f);
        public static readonly Vector3 LostAndFound = new Vector3(16.6f, 0f, 4.0f);

        // Corridor
        public static readonly Vector3 TrophyCase = new Vector3(-16f, 0f, -2.7f);
        public static readonly Vector3 Fountain = new Vector3(2f, 0f, -2.75f);
        public static readonly Vector3 JanitorCart = new Vector3(-20.3f, 0f, -1.7f);
        public static readonly Vector3 BakeSale = new Vector3(18.5f, 0f, -2.1f);
        public static readonly Vector3 LoungeDoor = new Vector3(21.9f, 0f, 0f);
        public static readonly float[] HideLockersX = { -12f, -4f, 6.5f, 14f };

        public static bool InRoomA(Vector3 p) => p.x > AMinX && p.x < AMaxX && p.z > RoomMinZ + 0.05f && p.z < RoomMaxZ;
        public static bool InRoomB(Vector3 p) => p.x > BMinX && p.x < BMaxX && p.z > RoomMinZ + 0.05f && p.z < RoomMaxZ;
        public static bool InCorridor(Vector3 p) => p.x > CorrMinX && p.x < CorrMaxX && p.z >= CorrMinZ && p.z <= RoomMinZ + 0.05f;

        /// <summary>Line-of-sight raycasts hit only the Default layer (walls, furniture).</summary>
        public const int SightMask = 1 << 0;
        /// <summary>Characters and helper objects live on "Ignore Raycast" so they never block sight.</summary>
        public const int CharacterLayer = 2;
    }
}
