using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// The one answer to "does this teacher see this player?" once the player is inside the teacher's cone
    /// and no wall is in between. All hiding rules live in <see cref="PlayerHiding.CanBeSeenBy"/>;
    /// teacher traits and part-B effects add entries to <see cref="Rules"/>.
    /// </summary>
    public static class PlayerVisibility
    {
        /// <summary>true = sees, false = does not see, null = no opinion (ask the next rule).</summary>
        public delegate bool? Rule(PlayerController2D player, TeacherAI teacher, float distance, Vector2 teacherPos);

        /// <summary>Checked first, in order. Static: whoever adds a rule must remove it (OnDisable).</summary>
        public static readonly List<Rule> Rules = new List<Rule>();

        public static bool CanBeSeenBy(PlayerController2D player, TeacherAI teacher, float distance, Vector2 teacherPos)
        {
            for (int i = 0; i < Rules.Count; i++)
            {
                bool? answer = Rules[i](player, teacher, distance, teacherPos);
                if (answer.HasValue) return answer.Value;
            }
            return player.Hiding == null || player.Hiding.CanBeSeenBy(teacher, distance, teacherPos);
        }

        /// <summary>True while some hiding is active; teachers' suspicion then decays twice as fast.</summary>
        public static bool IsHiding(PlayerController2D player) => player.Hiding != null && player.Hiding.IsConcealed;
    }
}
