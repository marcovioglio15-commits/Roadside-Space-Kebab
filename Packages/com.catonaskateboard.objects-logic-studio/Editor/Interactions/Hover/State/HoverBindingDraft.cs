using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps the selected object's Hover references and card settings until Apply.</summary>
    [Serializable]
    internal sealed class HoverBindingDraft
    {
        #region Fields

        [Header("Binding")]
        [Tooltip("Name shown for this Hover card in the interaction stack.")]
        public string Name = "First Person Hover";
        [Tooltip("Enable this card when the draft is applied.")]
        public bool Enabled = true;
        [Tooltip("Show reach and the label anchor in the Scene view when selected.")]
        public bool DrawGizmos = true;
        [Tooltip("Anchor path inside this prefab.")]
        public string AnchorPath = "-";

        [Tooltip("Text rules based on the state of other cards on this object.")]
        public HoverInteractionText[] InteractionText = Array.Empty<HoverInteractionText>();

        [Tooltip("Effect prefab and timing used when this Hover starts.")]
        public InteractionVfxSettings VisualEffect = new InteractionVfxSettings();

        [Tooltip("Optional flag changes this Hover can apply to the item.")]
        public InteractionFlagChange FlagChange = new InteractionFlagChange();

        [Tooltip("Player tools that allow this Hover to show.")]
        public InteractionToolRequirement ToolRequirement = new InteractionToolRequirement();

        #endregion

        #region Methods

        #region Capture

        /// <summary>Copies the applied card references and options into an editable draft.</summary>
        /// <param name="hover">Selected Hover card, if there is one.</param>
        /// <returns>Independent draft or default settings for a new card.</returns>
        internal static HoverBindingDraft Capture(ObjectHover hover)
        {
            // Preset editing can start before an object has a card.
            return hover == null ? new HoverBindingDraft() : ObjectWorkspace.Copy(new HoverBindingDraft
            {
                InteractionText = hover.InteractionText,
                ToolRequirement = hover.ToolRequirement,
                FlagChange = hover.FlagChange,
                VisualEffect = hover.VisualEffect,
                Name = hover.InteractionName,
                Enabled = hover.enabled,
                DrawGizmos = hover.DrawGizmos,
                AnchorPath = HoverHierarchy.Path(hover.transform, hover.Anchor)
            });
        }

        #endregion

        #endregion
    }
}
