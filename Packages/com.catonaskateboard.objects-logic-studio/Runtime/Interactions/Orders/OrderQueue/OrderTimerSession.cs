using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Measures a customer's time from the first visible ticket until the order or visit ends.</summary>
    internal sealed class OrderTimerSession
    {
        #region State

        private static readonly List<OrderTimerSession> visible = new List<OrderTimerSession>();
        private ObjectAvailableOrders owner;
        private double started;
        private double stopped;
        private bool completed;

        #endregion
        #region Properties

        /// <summary>Elapsed game seconds, frozen once the customer finishes.</summary>
        internal double Elapsed => (completed ? stopped : Time.timeAsDouble) - started;
        /// <summary>True when the clock has stopped.</summary>
        internal bool Completed => completed;
        /// <summary>Timer display settings from the customer being measured.</summary>
        internal OrderSettings Settings => owner.Settings;

        #endregion
        #region Methods
        #region Ownership

        /// <summary>Starts the clock when this customer's first ticket appears.</summary>
        /// <param name="customer">Customer whose ticket is now visible.</param>
        internal void Begin(ObjectAvailableOrders customer)
        {
            // Later tickets and a reopened board keep the same start time.
            if (owner != null || !customer.Settings.UseTimer)
                return;
            owner = customer;
            started = Time.timeAsDouble;
            completed = false;
            visible.Add(this);
        }

        /// <summary>Clears the clock when the customer leaves or the session changes.</summary>
        internal void Release()
        {
            visible.Remove(this);
            owner = null;
            completed = false;
        }

        /// <summary>Stops the clock once and keeps the final time for the HUD.</summary>
        internal void Complete()
        {
            if (owner == null || completed)
                return;
            stopped = Time.timeAsDouble;
            completed = true;
        }

        /// <summary>Stops any order clock owned by the visitor that completed its Day Flow condition.</summary>
        /// <param name="visitor">Current visitor root accepted by Day Flow.</param>
        internal static void Complete(GameObject visitor)
        {
            if (visitor == null)
                return;
            // A visitor can own timers on child customer objects.
            foreach (OrderTimerSession timer in visible)
                if (!timer.completed && timer.owner != null && timer.owner.transform.IsChildOf(visitor.transform))
                    timer.Complete();
        }

        /// <summary>Finds the latest clock for this scene or for the chosen customer.</summary>
        /// <param name="scene">Scene containing the HUD.</param>
        /// <param name="customer">Specific customer to follow, if assigned.</param>
        /// <returns>Latest matching timer, or null if none has started.</returns>
        internal static OrderTimerSession Current(Scene scene, ObjectAvailableOrders customer = null)
        {
            // Start at the end because every clock is added when its first ticket appears.
            for (int index = visible.Count - 1; index >= 0; index--)
                if (visible[index].owner != null && visible[index].owner.gameObject.scene == scene
                    && (customer == null || visible[index].owner == customer))
                    return visible[index];
            return null;
        }

        /// <summary>Clears the timer list at Play Mode entry.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            visible.Clear();
        }

        #endregion
        #endregion
    }
}
