using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses one enabled Hover card for the observer's shared label.</summary>
    internal static class HoverRegistry
    {
        #region State

        private static readonly List<ObjectHover> interactions = new List<ObjectHover>();
        private static readonly List<ObjectHover> frame = new List<ObjectHover>();
        private static HoverLabel presentation;

        #endregion

        #region Methods

        #region Registration

        /// <summary>Refreshes observers and Hover cards when Play starts, including without reload.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            // Clear prior scene bindings because OnEnable can be skipped with scene reload off.
            interactions.Clear();
            frame.Clear();
            presentation = null;
            foreach (HoverObserver observer in Object.FindObjectsByType<HoverObserver>())
                observer.RefreshContext();
            foreach (ObjectHover interaction in Object.FindObjectsByType<ObjectHover>())
                if (interaction.isActiveAndEnabled)
                {
                    interaction.Refresh();
                    Register(interaction);
                }
        }

        /// <summary>Adds an enabled Hover card to the observer's list.</summary>
        /// <param name="interaction">Component becoming available.</param>
        internal static void Register(ObjectHover interaction)
        {
            if (!interactions.Contains(interaction))
                interactions.Add(interaction);
        }

        /// <summary>Removes a Hover card from future aim checks.</summary>
        /// <param name="interaction">Card that is disabled or being destroyed.</param>
        internal static void Unregister(ObjectHover interaction)
        {
            interactions.Remove(interaction);
        }

        #endregion

        #region Dispatch

        /// <summary>Checks whether a pickup candidate has the currently selected Hover.</summary>
        /// <param name="target">Pickup candidate being compared.</param>
        /// <returns>True if a Hover on the same transform or item is selected and available.</returns>
        internal static bool IsHovered(ObjectInteraction target)
        {
            // Fading labels have already lost selection and cannot give pickup priority.
            foreach (ObjectHover interaction in interactions)
                if (interaction != null && (interaction.transform == target.transform || target.Item != null && interaction.Item == target.Item) && interaction.IsHovered
                    && interaction.Available(InteractionChannels.Hover))
                    return true;
            return false;
        }

        /// <summary>Chooses the Hover label for the current camera frame.</summary>
        /// <param name="observer">Observer that owns the camera and label.</param>
        internal static void Tick(HoverObserver observer)
        {
            // Take a copy of the active cards so signals can change the registry during this pass.
            float time = Time.unscaledTime;
            frame.Clear();
            for (int index = interactions.Count - 1; index >= 0; index--)
                if (interactions[index] == null)
                    interactions.RemoveAt(index);
                else
                    frame.Add(interactions[index]);

            // Update collider poses after objects moved with their transforms.
            if (frame.Count > 0)
                Physics.SyncTransforms();

            // Compare live anchor positions while each card keeps its own aim-check interval.
            ObjectHover selected = null;
            ObjectHover availableHud = null;
            float score = float.PositiveInfinity;
            foreach (ObjectHover interaction in frame)
                if (interaction != null && interaction.Evaluate(observer, time))
                {
                    // Keep the fixed HUD through a brief miss so it does not flash another label.
                    if (interaction.IsHovered && interaction.Settings.FixedHud && !interaction.Detected)
                        availableHud = interaction;
                    float candidate = interaction.Settings.TargetMode != HoverTargetMode.ViewCenter ? 0f
                        : ((Vector2)observer.View.WorldToScreenPoint(interaction.WorldAnchor) - observer.View.pixelRect.center).sqrMagnitude;
                    if (Closer(interaction, selected, candidate, score))
                    {
                        selected = interaction;
                        score = candidate;
                    }
                }
            if (availableHud != null)
                selected = availableHud;

            // Send signals to the winning card, then draw it if it stayed selected.
            foreach (ObjectHover interaction in frame)
                if (interaction != null && interaction != selected)
                    interaction.Present(false);
            if (selected != null)
                selected.Present(true);
            // Hide the old HUD if a scene reload replaced the label reference.
            if (!ReferenceEquals(presentation, observer.HoverHud))
            {
                if (presentation != null)
                    presentation.Hide();
                presentation = observer.HoverHud;
            }
            if (presentation != null)
                presentation.Present(observer, selected, time);
        }

        /// <summary>Ranks aim matches using screen distance, hit depth and the previous winner.</summary>
        /// <param name="candidate">Eligible Hover card being tested.</param>
        /// <param name="selected">Best candidate so far.</param>
        /// <param name="score">Candidate squared pixel distance from viewport centre.</param>
        /// <param name="best">Previously selected squared pixel distance.</param>
        /// <returns>True if this candidate should own the label.</returns>
        private static bool Closer(ObjectHover candidate, ObjectHover selected, float score, float best)
        {
            // Prefer a live hit over a card that only has time left on its release delay.
            if (selected == null)
                return true;
            if (candidate.Detected != selected.Detected)
                return candidate.Detected;
            if (score != best)
                return score < best;
            if (candidate.Settings.TargetMode != HoverTargetMode.ViewCenter && selected.Settings.TargetMode != HoverTargetMode.ViewCenter
                && candidate.HitDistance != selected.HitDistance)
                return candidate.HitDistance < selected.HitDistance;
            if (candidate.IsHovered != selected.IsHovered)
                return candidate.IsHovered;
            return EntityId.ToULong(candidate.GetEntityId()) < EntityId.ToULong(selected.GetEntityId());
        }

        /// <summary>Asks the shared HUD to clear this card if it owns the label.</summary>
        /// <param name="interaction">Interaction being hidden or removed.</param>
        internal static void Release(ObjectHover interaction)
        {
            if (presentation != null)
                presentation.Release(interaction);
        }

        /// <summary>Clears the shared label and aim history when the observer stops.</summary>
        internal static void HideAll()
        {
            if (presentation != null)
                presentation.Hide();
            foreach (ObjectHover interaction in interactions)
                if (interaction != null)
                    interaction.Hide();
        }

        #endregion

        #endregion
    }
}
