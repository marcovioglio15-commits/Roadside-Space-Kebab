using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses whether a label rule checks availability or current use.</summary>
    public enum HoverTextCondition { Available, InUse }

    /// <summary>Changes the Hover text when another card on the same object matches a condition.</summary>
    [Serializable]
    public sealed class HoverInteractionText
    {
        #region Fields

        [Header("Interaction Text")]
        [Tooltip("Card on this object that controls this text.")]
        public LocalInteractionReference Source = new LocalInteractionReference();
        [Tooltip("Available checks whether the card can be used. In Use checks for an active operation or a container with contents.")]
        public HoverTextCondition Condition;
        [Tooltip("Text to show if this is the first rule that matches.")]
        public string Text = string.Empty;

        #endregion

        #region Methods

        #region Resolution

        /// <summary>Checks a card already found when Hover was set up.</summary>
        /// <param name="source">Card named by this rule.</param>
        /// <returns>True if the card's current state matches the rule.</returns>
        internal bool Matches(ObjectInteraction source)
        {
            // A card can hold a channel and still supply a label, like a scoop in progress.
            if (source == null || !source.Available(InteractionChannels.None))
                return false;
            if (Condition == HoverTextCondition.Available)
                return true;
            return source switch
            {
                ObjectContainer container => container.IsScooping || container.FillCount > 0,
                ObjectGravityGenerator gravity => gravity.IsSuspending,
                ObjectGrab grab => grab.IsHeld,
                _ => source.VfxDuration > 0f && source.VfxRunning
            };
        }

        /// <summary>Checks local references and label text before applying a hover draft.</summary>
        /// <param name="rules">Rules in match order.</param>
        /// <param name="owner">Object that owns the referenced cards.</param>
        /// <param name="warning">Message shown when a source or text needs correction.</param>
        /// <returns>True if each rule points to a card and supplies text.</returns>
        internal static bool TryValidate(HoverInteractionText[] rules, GameObject owner, out string warning)
        {
            warning = "Choose another local interaction and enter text for each label rule.";
            if (rules == null)
                return false;
            // A rule can check other cards on the item, including multiple cards of one type.
            foreach (HoverInteractionText rule in rules)
                if (rule == null || string.IsNullOrWhiteSpace(rule.Text)
                    || rule.Condition is not (HoverTextCondition.Available or HoverTextCondition.InUse)
                    || rule.Source?.Resolve(owner) is not ObjectInteraction source || source is ObjectHover)
                    return false;
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
