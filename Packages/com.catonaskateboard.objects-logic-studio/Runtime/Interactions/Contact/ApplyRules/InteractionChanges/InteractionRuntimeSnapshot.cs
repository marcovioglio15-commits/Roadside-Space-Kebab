using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Saves one interaction's settings so a failed contact edit can restore them.</summary>
    internal sealed class InteractionRuntimeSnapshot
    {
        #region State

        internal readonly ObjectInteraction Feature;
        internal readonly bool Enabled;
        private readonly bool removed;
        private readonly object[] sections;
        private readonly string[] values;
        private readonly string name;
        private readonly string tools;
        private readonly string flags;
        private readonly string effects;
        private readonly InputActionReference action;
        private readonly InputActionReference advance;

        #endregion

        #region Methods

        #region Snapshot

        /// <summary>Records the interaction's settings, action links and enable state before an edit.</summary>
        /// <param name="feature">Existing interaction that may change.</param>
        internal InteractionRuntimeSnapshot(ObjectInteraction feature)
        {
            Feature = feature;
            Enabled = feature.enabled;
            removed = InteractionRuntimeState.IsRemoved(feature);
            name = feature.InteractionName;
            tools = JsonUtility.ToJson(feature.ToolRequirement);
            flags = JsonUtility.ToJson(feature.FlagChange);
            effects = JsonUtility.ToJson(feature.VisualEffect);
            action = feature is ObjectSingleInteraction single ? single.Action : feature is ObjectRequestedInteraction request
                ? request.Action : feature is ObjectDialogue dialogue ? dialogue.StartAction : null;
            advance = feature is ObjectDialogue speech ? speech.AdvanceAction : null;
            // Keep each live settings object so rollback can restore its fields in place.
            sections = InteractionRuntimeCatalog.Sections(feature);
            values = new string[sections.Length];
            for (int index = 0; index < sections.Length; index++)
                values[index] = JsonUtility.ToJson(sections[index]);
        }

        /// <summary>Restores the saved fields and optionally rebuilds the interaction's runtime state.</summary>
        /// <param name="refresh">True to restore enable state and refresh affected caches.</param>
        internal void Restore(bool refresh)
        {
            if (Feature == null)
                return;
            for (int index = 0; index < sections.Length; index++)
                JsonUtility.FromJsonOverwrite(values[index], sections[index]);
            Feature.SetRuntimeName(name);
            JsonUtility.FromJsonOverwrite(tools, Feature.ToolRequirement);
            JsonUtility.FromJsonOverwrite(flags, Feature.FlagChange);
            JsonUtility.FromJsonOverwrite(effects, Feature.VisualEffect);
            InteractionRuntimeCatalog.BindActions(Feature, action, advance);
            InteractionRuntimeState.SetRemoved(Feature, removed);
            // A validation check restores fields only. Runtime rollback also restores activation.
            if (!refresh)
                return;
            bool changed = Feature.enabled != Enabled;
            Feature.enabled = Enabled;
            if (!changed)
                InteractionRuntimeCatalog.Refresh(Feature);
        }

        #endregion

        #endregion
    }
}
