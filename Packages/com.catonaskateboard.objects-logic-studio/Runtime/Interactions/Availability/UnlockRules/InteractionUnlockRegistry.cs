using System.Collections.Generic;
using UnityEngine;
using Guid = System.Guid;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Routes player input to the active unlock rules before other interactions.</summary>
    internal static class InteractionUnlockRegistry
    {
        #region State

        private static readonly List<ObjectInteractionUnlock> items = new List<ObjectInteractionUnlock>();
        private static readonly List<Guid> consumed = new List<Guid>();
        private static readonly InteractionInputRouter input = new InteractionInputRouter();
        private static bool dirty = true;
        private static int revision = -1;

        #endregion

        #region Properties

        /// <summary>Commands consumed by unlock rules during the current observer pass.</summary>
        internal static IReadOnlyList<Guid> Consumed => consumed;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Rebuilds the list of active rules and resets input at Play Mode entry.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            // Reconnect scene rules even when Unity keeps them across Play sessions.
            Reset();
            items.Clear();
            foreach (ObjectInteractionUnlock rule in Object.FindObjectsByType<ObjectInteractionUnlock>())
                if (rule.isActiveAndEnabled)
                {
                    items.Add(rule);
                    rule.Initialize();
                }
        }

        /// <summary>Registers a rule when it enables and queues an input refresh.</summary>
        /// <param name="rule">Rule to add to the active list.</param>
        internal static void Register(ObjectInteractionUnlock rule)
        {
            if (!items.Contains(rule))
                items.Add(rule);
            dirty = true;
        }

        /// <summary>Unregisters a rule and queues an input refresh.</summary>
        /// <param name="rule">Rule being disabled or destroyed.</param>
        internal static void Unregister(ObjectInteractionUnlock rule)
        {
            // Rebinding drops actions no other rule needs.
            items.Remove(rule);
            dirty = true;
        }

        /// <summary>Releases input ownership when the observer loses its player.</summary>
        internal static void Reset()
        {
            // Clear input state. Each rule keeps its own progress.
            input.Reset();
            consumed.Clear();
            dirty = true;
            revision = -1;
        }

        #endregion

        #region Evaluation

        /// <summary>Refreshes changed input bindings and tests this pass's commands against active rules.</summary>
        /// <param name="observer">Single active observer supplying the player.</param>
        internal static void Tick(HoverObserver observer)
        {
            // Skip player input setup when there are no active unlock rules.
            consumed.Clear();
            if (items.Count == 0)
                return;
            input.Refresh(observer.Player);
            // Rebind after a rule or player input context changes.
            if (dirty || revision != input.Revision)
            {
                input.ClearBindings();
                foreach (ObjectInteractionUnlock rule in items)
                    if (rule != null)
                        rule.Bind(input);
                dirty = false;
                revision = input.Revision;
            }
            input.PrepareToolAction();
            if (input.Usable && Time.timeScale > 0f)
                foreach (ObjectInteractionUnlock rule in items)
                    if (rule != null && InteractionProjectileInput.Allows(rule))
                        rule.Tick(observer.Player, input);
            input.ClearSignals();
        }

        /// <summary>Marks an action as used before later interaction drivers run.</summary>
        /// <param name="action">Action that satisfied an unlock condition.</param>
        internal static void Consume(Guid action)
        {
            // Several unlock rules can read the same press, but it is recorded only once.
            if (!consumed.Contains(action))
                consumed.Add(action);
        }

        #endregion

        #endregion
    }
}
