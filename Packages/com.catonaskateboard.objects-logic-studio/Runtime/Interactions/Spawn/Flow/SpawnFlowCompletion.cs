using System;
using System.Collections.Generic;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Tracks which cards or dialogue steps still need to finish on the current visitor.</summary>
    internal sealed class SpawnFlowCompletion
    {
        #region State

        private readonly List<(ObjectInteraction Source, DialogueStepReference Step)> pending = new List<(ObjectInteraction, DialogueStepReference)>();
        private bool requireAll;

        #endregion

        #region Methods

        #region Progress

        /// <summary>Links the required prefab cards to their copies before the visitor activates.</summary>
        /// <param name="step">Visit settings with its completion list and match mode.</param>
        /// <param name="original">Cards on the prefab, in hierarchy order.</param>
        /// <param name="generated">Cards in the same order on the visitor instance.</param>
        /// <returns>True if there is at least one condition and every card was found.</returns>
        internal bool Bind(SpawnFlowStep step, ObjectInteraction[] original, ObjectInteraction[] generated)
        {
            // Each visitor starts with a fresh list of required completions.
            Clear();
            requireAll = step.RequireAll;
            for (int selected = 0; selected < step.Completions.Length; selected++)
            {
                ObjectInteraction source = step.Completions[selected];
                int index = Array.IndexOf(original, source);
                if (index < 0 || index >= generated.Length || generated[index] == null)
                    return false;
                pending.Add((generated[index], step.CompletionAt(selected)));
            }
            return pending.Count > 0;
        }

        /// <summary>Marks all outstanding conditions matched by this event.</summary>
        /// <param name="source">Card that published the signal.</param>
        /// <param name="moment">Signal type, such as a dialogue step or card completion.</param>
        /// <returns>True if this event meets the visit's Any or All requirement.</returns>
        internal bool Observe(ObjectInteraction source, InteractionMoment moment)
        {
            bool matched = false;
            // One dialogue event can match both an entry and its broader block. Remove each match once.
            for (int index = pending.Count - 1; index >= 0; index--)
                if (pending[index].Source == source && (pending[index].Step?.Matches(source, moment) ?? moment == InteractionMoment.Completed))
                {
                    pending.RemoveAt(index);
                    matched = true;
                }
            return matched && (!requireAll || pending.Count == 0);
        }

        /// <summary>Clears the required cards when the visitor leaves or the day stops.</summary>
        internal void Clear()
        {
            pending.Clear();
        }

        #endregion

        #endregion
    }
}
