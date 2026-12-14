using System.Collections.Generic;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps suspended pages and the most recent activation of each interruption block.</summary>
    internal sealed class DialogueInterruptionRun
    {
        #region State

        private readonly Stack<DialogueSession.PageProgress> suspended = new Stack<DialogueSession.PageProgress>();
        private readonly Dictionary<DialogueNode, double> activations = new Dictionary<DialogueNode, double>();

        #endregion

        #region Methods

        #region Activation

        /// <summary>Checks whether the interruption can take over at the current time.</summary>
        /// <param name="current">Block being interrupted.</param>
        /// <param name="target">Interruption block reached by the alternative pin.</param>
        /// <param name="policy">Settings that govern the target's cooldown and self-interruption.</param>
        /// <param name="now">Current game time in seconds.</param>
        /// <returns>True if the interruption can open without reentering a suspended block.</returns>
        internal bool CanStart(DialogueNode current, DialogueNode target, DialoguePolicy policy, double now)
        {
            if (target == current && !policy.AllowSelfInterruption
                || activations.TryGetValue(target, out double last) && now - last < policy.InterruptionCooldown)
                return false;
            return !IsSuspended(target);
        }

        /// <summary>Saves the current page and records the time when the new interruption starts.</summary>
        /// <param name="target">Interruption block taking over.</param>
        /// <param name="session">Session whose page is being replaced.</param>
        /// <param name="now">Current game time in seconds.</param>
        internal void Start(DialogueNode target, DialogueSession session, double now)
        {
            if (session.Block != target)
                suspended.Push(new DialogueSession.PageProgress(session));
            activations[target] = now;
        }

        /// <summary>Restores the suspended source when the return is implicit or names that source.</summary>
        /// <param name="session">Session advancing past the final interruption page.</param>
        /// <param name="destination">The named return block, or null to return to the source.</param>
        /// <returns>True if the source page or block was restored.</returns>
        internal bool Resume(DialogueSession session, DialogueNode destination)
        {
            if (suspended.Count == 0 || destination != null && suspended.Peek().Block != destination)
                return false;
            suspended.Pop().Restore(session);
            return true;
        }

        /// <summary>Updates suspended pages when an interruption returns to an explicit block.</summary>
        /// <param name="destination">Block that will open from its entry point.</param>
        internal void Redirect(DialogueNode destination)
        {
            if (destination.End || destination.Type != DialogueBlockType.Interruption)
                suspended.Clear();
            else if (IsSuspended(destination))
            {
                // This return starts the destination over, abandoning its saved page and the pages above it.
                while (suspended.Peek().Block != destination)
                    suspended.Pop();
                suspended.Pop();
            }
        }

        /// <summary>Discards suspended pages when the conversation resets.</summary>
        internal void Clear()
        {
            suspended.Clear();
        }

        /// <summary>Checks whether an interruption already has a page on the stack.</summary>
        /// <param name="block">Block to look for.</param>
        /// <returns>True when the block has a saved position waiting to resume.</returns>
        private bool IsSuspended(DialogueNode block)
        {
            foreach (DialogueSession.PageProgress page in suspended)
                if (page.Block == block)
                    return true;
            return false;
        }

        #endregion

        #endregion
    }
}
