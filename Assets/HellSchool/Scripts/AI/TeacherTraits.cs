using System;

namespace HellSchool
{
    /// <summary>Personal habits of a teacher; the behaviour lives in <see cref="TeacherAI"/> and TrickSystem.</summary>
    [Flags]
    public enum TeacherTrait
    {
        None = 0,
        /// <summary>Hears a ringing phone anywhere in her own room (Миссис Миллер).</summary>
        PhoneInRoom = 1,
        /// <summary>Messes (tap, tray) keep him busy twice as long, a puddle 9 s (Мистер Петерсон).</summary>
        Messy = 2,
        /// <summary>Hearing running, blows the whistle and calls the nearest colleague (Мистер Петерсон).</summary>
        Whistle = 4,
        /// <summary>Narrower cone while walking (Мистер Брэдли).</summary>
        ReadsOnTheGo = 8,
        /// <summary>A chatty student holds him twice as long (Мистер Брэдли).</summary>
        LongTalker = 16,
        /// <summary>Slow, never runs, ignores ball / coin / phone, shorter traps, radios everybody (Томпсон).</summary>
        Strict = 32,
        /// <summary>Cannot resist a rubber duck (Охранник Кларк).</summary>
        DuckFan = 64,
        /// <summary>Never goes further than <see cref="TeacherConfig.leashRadius"/> from the post (Охранник Кларк).</summary>
        Leashed = 128,
    }

    /// <summary>Kinds of tricks; habituation is counted per teacher and per kind.</summary>
    public enum TrickKind { Ball, Coin, Phone, Water, Tray, ChattyStudent, FireAlarm, Soap, Puddle, Glue, Bucket, Duck, PrincipalVoice, RcCar }
}
