using UnityEngine;

namespace HellSchool
{
    /// <summary>Rings on a schedule of the level; groups of students set off, and one can walk along inside them.</summary>
    public class SchoolBell : MonoBehaviour
    {
        float nextAt;

        void Start() => nextAt = LevelMap.Current.FirstBell;

        void Update()
        {
            var gm = GameManager2D.Instance;
            if (gm == null || NetSession.IsClient || gm.WorldStopped || gm.Elapsed < nextAt) return;
            nextAt = gm.Elapsed + LevelMap.Current.BellEvery;
            gm.ShowBanner("Дзынь! Перемена: пригнись (C) и иди внутри толпы", 4f);
            foreach (var student in StudentNPC.All) student.OnBell();
        }
    }
}
