using System;
using System.Collections;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shows reserved slots one by one when the board uses delayed reveals.</summary>
    internal sealed class OrderBoardReveal
    {
        #region State

        private OrderBoard board;
        private OrderTicket[] pending = Array.Empty<OrderTicket>();
        private double[] deadlines = Array.Empty<double>();
        private double latest = double.NegativeInfinity;
        private int count;
        private Coroutine routine;

        #endregion

        #region Methods
        #region Scheduling

        /// <summary>Prepares fixed slot storage when a board joins the queue.</summary>
        /// <param name="owner">Board that draws each ticket when its delay ends.</param>
        /// <param name="capacity">Number of existing text slots.</param>
        internal void Initialize(OrderBoard owner, int capacity)
        {
            board = owner;
            pending = new OrderTicket[capacity];
            deadlines = new double[capacity];
            latest = double.NegativeInfinity;
        }

        /// <summary>Sets the slot's reveal time. The first slot of a new sequence can appear at once.</summary>
        /// <param name="ticket">Already assigned ticket.</param>
        /// <param name="interval">Delay after the preceding slot.</param>
        /// <returns>True when the caller can draw immediately.</returns>
        internal bool Schedule(OrderTicket ticket, float interval)
        {
            // Use game time so reveals pause with gameplay.
            latest = Math.Max(Time.timeAsDouble, latest + interval);
            if (latest <= Time.timeAsDouble)
                return true;
            pending[ticket.Slot] = ticket;
            deadlines[ticket.Slot] = latest;
            count++;
            routine ??= board.StartCoroutine(Reveal());
            return false;
        }

        /// <summary>Checks if an assigned slot is still hidden by its reveal delay.</summary>
        /// <param name="slot">Assigned text-slot index.</param>
        /// <returns>True while the ticket is waiting to appear.</returns>
        internal bool IsPending(int slot)
        {
            return slot >= 0 && slot < pending.Length && pending[slot] != null;
        }

        /// <summary>Cancels a released ticket before its slot can be reused.</summary>
        /// <param name="slot">Slot leaving the board.</param>
        internal void Cancel(int slot)
        {
            if (!IsPending(slot))
                return;
            pending[slot] = null;
            count--;
            // The next ticket follows the last reveal that is still scheduled.
            latest = Time.timeAsDouble;
            for (int index = 0; index < pending.Length; index++)
                if (pending[index] != null)
                    latest = Math.Max(latest, deadlines[index]);
        }

        /// <summary>Cancels delayed reveals before the board restores its scene slots.</summary>
        internal void Clear()
        {
            // Unity can keep the coroutine running when only the component is disabled.
            if (routine != null && board != null)
                board.StopCoroutine(routine);
            routine = null;
            count = 0;
            latest = double.NegativeInfinity;
            Array.Clear(pending, 0, pending.Length);
        }

        #endregion
        #region Reveals

        /// <summary>Draws due tickets and lets each customer start its timer when the first slot appears.</summary>
        /// <returns>Coroutine that checks hidden slots until all are shown or released.</returns>
        private IEnumerator Reveal()
        {
            // Let the queue finish assigning the slot before the first check.
            while (count > 0)
            {
                yield return null;
                // A draw can notify scene objects, so remove the pending entry first.
                for (int index = 0; index < pending.Length; index++)
                {
                    OrderTicket ticket = pending[index];
                    if (ticket == null || Time.timeAsDouble < deadlines[index])
                        continue;
                    pending[index] = null;
                    count--;
                    board.Draw(ticket);
                    if (ticket.Board == board && ticket.Owner != null)
                        ticket.Owner.NotifyDisplayed();
                }
            }
            routine = null;
        }

        #endregion
        #endregion
    }
}
