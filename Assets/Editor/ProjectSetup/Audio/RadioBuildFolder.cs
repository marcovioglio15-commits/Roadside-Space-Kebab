using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace RoadsideSpaceKebab.Editor
{
    /// <summary>Prepares the player radio folder alongside standalone builds.</summary>
    internal sealed class RadioBuildFolder : IPostprocessBuildWithReport
    {
        #region Properties

        /// <summary>Creates the folder after the player has been written.</summary>
        public int callbackOrder => 0;

        #endregion

        #region Methods

        /// <summary>Creates the Radio folder next to the executable or app bundle.</summary>
        /// <param name="report">Build report containing its target and output path.</param>
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platformGroup == BuildTargetGroup.Standalone)
                Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report.summary.outputPath)), "Radio"));
        }

        #endregion
    }
}
