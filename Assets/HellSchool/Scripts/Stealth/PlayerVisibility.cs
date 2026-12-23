using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>
    /// The one answer to "does this teacher see the player?" once the player is inside the teacher's cone
    /// and no wall is in between. All hiding rules live in <see cref="PlayerHiding.CanBeSeenBy"/>;
    /// teacher traits and part-B effects add entries to <see cref="Rules"/>.
    /// </summary>
    public static class PlayerVisibility
    {
        /// <summary>true = sees, false = does not see, null = no opinion (ask the next rule).</summary>
        public delegate bool? Rule(TeacherAI teacher, float distance, Vector2 teacherPos);

        /// <summary>Checked first, in order. Static: whoever adds a rule must remove it (OnDisable).</summary>
        public static readonly List<Rule> Rules = new List<Rule>();

        public static bool CanBeSeenBy(TeacherAI teacher, float distance, Vector2 teacherPos)
        {
            for (int i = 0; i < Rules.Count; i++)
            {
                bool? answer = Rules[i](teacher, distance, teacherPos);
                if (answer.HasValue) return answer.Value;
            }
            var hiding = PlayerHiding.Current;
            return hiding == null || hiding.CanBeSeenBy(teacher, distance, teacherPos);
        }

        /// <summary>True while some hiding is active; teachers' suspicion then decays twice as fast.</summary>
        public static bool IsHiding => PlayerHiding.Current != null && PlayerHiding.Current.IsConcealed;
    }
}
