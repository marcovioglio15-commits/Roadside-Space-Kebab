using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits a Day Flow Plan asset in its own window.</summary>
    public sealed class SpawnFlowPlanWindow : StudioAssetWindow
    {
        #region Properties

        /// <summary>Asset type the window edits.</summary>
        protected override System.Type AssetType => typeof(SpawnFlowPlan);

        #endregion

        #region Methods
        #region Window

        /// <summary>Opens the plan's draft from the main tool.</summary>
        /// <param name="asset">Day Flow Plan to edit.</param>
        public static void Open(SpawnFlowPlan asset)
        {
            GetWindow<SpawnFlowPlanWindow>("Day Flow Plan").Select(asset);
        }

        /// <summary>Checks the draft's days and visit settings before saving the asset.</summary>
        /// <param name="proposal">Plan draft that will be applied.</param>
        /// <param name="issue">First setting that needs a correction.</param>
        /// <returns>True if the plan passes validation.</returns>
        protected override bool Validate(ScriptableObject proposal, out string issue)
        {
            return ((SpawnFlowPlan)proposal).TryValidate(out issue);
        }

        #endregion
        #endregion
    }
}
