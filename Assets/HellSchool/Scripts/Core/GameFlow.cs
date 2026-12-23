using UnityEngine;

namespace HellSchool
{
    public enum Hero { Leo, Zoe }

    /// <summary>
    /// What is on the screen: the menu or a level, which one and with which hero. Lives between levels.
    /// Requests are carried out by <see cref="LevelBuilder2D"/> at the start of the next frame, so they can
    /// be made from anywhere (buttons, network messages).
    /// </summary>
    public static class GameFlow
    {
        const string DoneKey = "HellSchool.LevelDone.";

        public static bool InMenu { get; private set; } = true;
        public static int LevelIndex { get; private set; }
        /// <summary>Hero of player 0 (the host or the only player); player 1 gets the other one.</summary>
        public static Hero FirstHero = Hero.Leo;
        /// <summary>Two avatars in the level.</summary>
        public static bool Coop { get; private set; }
        /// <summary>Grows with every (re)start; network messages of an earlier run are ignored.</summary>
        public static int RunId { get; private set; }
        /// <summary>A line for the menu, e.g. why the network game ended.</summary>
        public static string MenuMessage = "";
        public static bool RebuildPending { get; private set; }

        public static LevelDefinition Level => Levels.All[LevelIndex];
        public static bool HasNextLevel => LevelIndex + 1 < Levels.All.Count;

        public static Hero HeroOf(int slot) => slot == 0 ? FirstHero : FirstHero == Hero.Leo ? Hero.Zoe : Hero.Leo;

        // The editor can keep statics between two plays.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            InMenu = true;
            LevelIndex = 0;
            FirstHero = Hero.Leo;
            Coop = false;
            RunId = 0;
            MenuMessage = "";
            RebuildPending = false;
        }

        /// <summary>Starts a level on this device; when hosting, for the partner too.</summary>
        public static void StartLevel(int index)
        {
            if (NetSession.IsClient) return; // the host decides
            RunId++;
            Begin(index, NetSession.HasPartner);
            NetSession.AnnounceLevel();
        }

        /// <summary>The host started a level.</summary>
        public static void StartFromHost(int index, Hero hostHero, int runId)
        {
            FirstHero = hostHero;
            RunId = runId;
            Begin(index, true);
        }

        static void Begin(int index, bool coop)
        {
            LevelIndex = Mathf.Clamp(index, 0, Levels.All.Count - 1);
            Coop = coop;
            InMenu = false;
            MenuMessage = "";
            RebuildPending = true;
        }

        /// <summary>The host goes on alone; also when a level for two is only about to be built.</summary>
        public static void PartnerLeft() => Coop = false;

        public static void Restart() => StartLevel(LevelIndex);

        /// <summary>When hosting, the partner goes to the menu too and stays connected.</summary>
        public static void ToMenu(string message = "")
        {
            NetSession.AnnounceMenu();
            InMenu = true;
            Coop = false;
            MenuMessage = message;
            RebuildPending = true;
        }

        public static void RebuildDone() => RebuildPending = false;

        public static bool IsDone(int index) => PlayerPrefs.GetInt(DoneKey + index, 0) != 0;

        public static void MarkDone()
        {
            PlayerPrefs.SetInt(DoneKey + LevelIndex, 1);
            PlayerPrefs.Save();
        }
    }
}
