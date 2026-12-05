using System;
using UnityEngine;

namespace HellSchool
{
    public enum TeacherMode
    {
        /// <summary>Walks between waypoints (ping-pong or loop).</summary>
        Patrol,
        /// <summary>Stands on the spawn cell and turns between facings.</summary>
        Post,
    }

    /// <summary>Plain data describing one teacher; no scene references.</summary>
    [Serializable]
    public class TeacherConfig
    {
        public string name = "Учитель";
        public Color color = new Color(0.8f, 0.3f, 0.3f);
        public TeacherMode mode = TeacherMode.Post;
        public Vector2Int spawnCell;

        [Header("Patrol")]
        /// <summary>Route cells; for Patrol the spawn cell should equal the first one.</summary>
        public Vector2Int[] waypoints;
        /// <summary>true = loop 0,1,2,0...; false = ping-pong 0,1,2,1,0...</summary>
        public bool loop;
        public float waitSeconds = 2f;

        [Header("Post")]
        /// <summary>Facing directions (any length, normalized at runtime), cycled in order.</summary>
        public Vector2[] facings;
        /// <summary>Seconds spent in each facing; missing entries use <see cref="turnSeconds"/>.</summary>
        public float[] facingSeconds;
        public float turnSeconds = 3f;

        [Header("Movement")]
        public float walkSpeed = 2.2f;
        public float chaseSpeed = 4.6f;

        [Header("Vision")]
        /// <summary>Range in cells.</summary>
        public float visionRange = 5f;
        /// <summary>Full cone angle in degrees.</summary>
        public float visionAngle = 70f;
    }
}
