using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    /// <summary>One step of a teacher's routine: walk to a waypoint, do something there for a while.</summary>
    public class Activity
    {
        public string node;
        public CoachAction action;
        public float duration;
        public string line;
        public Vector3 look;
        public bool hurry;

        public Activity(string node, CoachAction action, float duration, string line, Vector3 look, bool hurry = false)
        {
            this.node = node; this.action = action; this.duration = duration; this.line = line; this.look = look; this.hurry = hurry;
        }
    }

    /// <summary>
    /// Coach Brad Hammond's day. Each bell switches him to the list for the new period;
    /// inside a period he loops through it. Edit here to tune the puzzle.
    /// </summary>
    public static class CoachRoutine
    {
        // where he looks while doing each thing
        public static readonly Vector3 LookClassFromBoard = new Vector3(-11f, 1f, 7f);
        public static readonly Vector3 LookClassFromFront = new Vector3(-10f, 1f, 5f);
        public static readonly Vector3 LookClassFromChair = new Vector3(-7f, 1f, 9f);
        public static readonly Vector3 LookMirror = new Vector3(-18.5f, 1.5f, 12f);
        public static readonly Vector3 LookTrophy = new Vector3(-16f, 1f, -4f);
        public static readonly Vector3 LookFountain = new Vector3(2f, 1f, -4f);
        public static readonly Vector3 LookCorridor = new Vector3(-10f, 1f, -4f);
        public static readonly Vector3 LookLounge = new Vector3(24f, 1f, 0f);
        public static readonly Vector3 LookAlongCorridor = new Vector3(0f, 1f, 0f);

        public static Activity PanicDrink() =>
            new Activity("fFount", CoachAction.DrinkFountain, 5f, "Буль-буль-буль! ВОДЫ!", LookFountain, hurry: true);

        public static List<Activity> For(PeriodKind kind)
        {
            switch (kind)
            {
                case PeriodKind.BeforeSchool:
                    return new List<Activity>
                    {
                        new Activity("tTrophy", CoachAction.AdmireTrophy, 7f, "Чемпионы штата 1998-го. Лучший год моей жизни.", LookTrophy),
                        new Activity("fFount", CoachAction.DrinkFountain, 4f, "Гидратация — залог победы!", LookFountain),
                        new Activity("aMirror", CoachAction.AdmireMirror, 6f, "Кто тут красавчик? Правильно, я.", LookMirror),
                        new Activity("aBoard", CoachAction.Teach, 5f, "Так, где мой журнал...", LookClassFromBoard),
                    };
                case PeriodKind.Class:
                    return new List<Activity>
                    {
                        new Activity("aBoard", CoachAction.Teach, 14f, "Отжимания — это не наказание, это подарок!", LookClassFromBoard),
                        new Activity("aFront", CoachAction.LookAround, 6f, "Кто жуёт жвачку? Выплюнуть!", LookClassFromFront),
                        new Activity("aChair", CoachAction.Sit, 10f, "Самостоятельная работа. Я... наблюдаю.", LookClassFromChair),
                        new Activity("aChair", CoachAction.DrinkShake, 5f, "Протеин — топливо чемпиона!", LookClassFromChair),
                        new Activity("aDoor", CoachAction.HallCheck, 6f, "Так-так. Кто там шатается по коридору?", LookCorridor),
                        new Activity("aMirror", CoachAction.AdmireMirror, 5f, "Бицепс на месте. Трицепс на месте.", LookMirror),
                    };
                case PeriodKind.Passing:
                    return new List<Activity>
                    {
                        new Activity("aMirror", CoachAction.AdmireMirror, 5f, "Перед выходом — проверка формы.", LookMirror),
                        new Activity("fFount", CoachAction.DrinkFountain, 5f, "Ах, водичка!", LookFountain),
                        new Activity("tTrophy", CoachAction.AdmireTrophy, 7f, "Эх, кубок... Тогда меня уважали.", LookTrophy),
                        new Activity("cA", CoachAction.Wait, 4f, "Не бегать по коридору!", LookAlongCorridor),
                    };
                default:
                    return new List<Activity>
                    {
                        new Activity("aChair", CoachAction.Sit, 9999f, "Наконец-то конец дня...", LookClassFromChair),
                    };
            }
        }
    }
}
