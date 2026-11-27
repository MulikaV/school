using System;
using System.Collections.Generic;
using UnityEngine;

namespace HellSchool
{
    public enum PeriodKind { BeforeSchool, Class, Passing, AfterSchool }

    [Serializable]
    public class Period
    {
        public string name;
        public PeriodKind kind;
        public float startMinute; // minutes since midnight
        public float endMinute;

        public Period(string name, PeriodKind kind, float start, float end)
        {
            this.name = name; this.kind = kind; startMinute = start; endMinute = end;
        }
    }

    /// <summary>
    /// The school day. Time runs only while the game is being played.
    /// A bell rings on every period change; listeners subscribe to OnPeriodChanged.
    /// </summary>
    public class GameClock : MonoBehaviour
    {
        public static GameClock I { get; private set; }

        [Tooltip("Game minutes that pass per real second. 0.18 = a 45-minute lesson lasts about 4 real minutes.")]
        public float gameMinutesPerSecond = 0.18f;

        public float Minutes { get; private set; }
        public bool Running { get; set; }
        public int CurrentIndex { get; private set; } = -1;
        public List<Period> Periods { get; private set; }

        public event Action<Period> OnPeriodChanged;

        public Period Current => CurrentIndex >= 0 && CurrentIndex < Periods.Count ? Periods[CurrentIndex] : null;
        public bool IsClassTime => Current != null && Current.kind == PeriodKind.Class;
        public bool IsPassingTime => Current != null && (Current.kind == PeriodKind.Passing || Current.kind == PeriodKind.BeforeSchool);

        static float T(int h, int m) => h * 60 + m;

        void Awake()
        {
            I = this;
            Periods = new List<Period>
            {
                new Period("До звонка", PeriodKind.BeforeSchool, T(7, 50), T(8, 0)),
                new Period("1-й урок", PeriodKind.Class, T(8, 0), T(8, 45)),
                new Period("Перемена", PeriodKind.Passing, T(8, 45), T(8, 55)),
                new Period("2-й урок", PeriodKind.Class, T(8, 55), T(9, 40)),
                new Period("Большая перемена", PeriodKind.Passing, T(9, 40), T(9, 55)),
                new Period("3-й урок", PeriodKind.Class, T(9, 55), T(10, 40)),
                new Period("Конец дня", PeriodKind.AfterSchool, T(10, 40), T(23, 59)),
            };
            Minutes = Periods[0].startMinute;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void Update()
        {
            if (!Running) return;
            Minutes += gameMinutesPerSecond * Time.deltaTime;
            int idx = IndexAt(Minutes);
            if (idx != CurrentIndex)
            {
                CurrentIndex = idx;
                OnPeriodChanged?.Invoke(Current);
            }
        }

        int IndexAt(float minutes)
        {
            for (int i = 0; i < Periods.Count; i++)
                if (minutes < Periods[i].endMinute) return i;
            return Periods.Count - 1;
        }

        /// <summary>Real seconds (at normal speed) until the next bell.</summary>
        public float SecondsToBell
        {
            get
            {
                var p = Current;
                if (p == null || p.kind == PeriodKind.AfterSchool || gameMinutesPerSecond <= 0f) return 0f;
                return Mathf.Max(0f, (p.endMinute - Minutes) / gameMinutesPerSecond);
            }
        }

        public string TimeString
        {
            get
            {
                int total = Mathf.FloorToInt(Minutes);
                int h = total / 60, m = total % 60;
                string ampm = h < 12 ? "AM" : "PM";
                int h12 = h % 12 == 0 ? 12 : h % 12;
                return $"{h12}:{m:00} {ampm}";
            }
        }
    }
}
