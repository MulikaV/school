#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace HellSchool.EditorTools
{
    /// <summary>The network game uses plain sockets, which Unity does not notice: asks for the Android
    /// internet permission explicitly, otherwise a phone could neither host nor join.</summary>
    public class AndroidNetworkPermission : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.Android) PlayerSettings.Android.forceInternetPermission = true;
        }
    }
}
#endif
