using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores one customer's ticket before and after it gets a board slot.</summary>
    internal sealed class OrderTicket
    {
        #region State

        internal readonly ObjectAvailableOrders Owner;
        internal readonly OrderCandidate Candidate;
        internal OrderEntry Entry => Candidate.Entry;
        internal string Name => Candidate.Name;
        internal readonly string Destination;
        internal OrderBoard Board;
        internal int Slot = -1;
        internal bool Completed;
        internal bool Incorrect;

        #endregion
        #region Methods

        /// <summary>Creates a waiting ticket for the customer's chosen board.</summary>
        /// <param name="owner">Customer that placed the order.</param>
        /// <param name="entry">Order, variant or combo drawn for the ticket.</param>
        /// <param name="destination">ID of the board that can show it.</param>
        internal OrderTicket(ObjectAvailableOrders owner, OrderCandidate entry, string destination)
        {
            Owner = owner;
            Candidate = entry;
            Destination = destination;
        }

        #endregion
    }

    /// <summary>Gives waiting tickets a free slot on their chosen board in arrival order.</summary>
    internal static class OrderQueue
    {
        #region State

        private static readonly List<OrderTicket> tickets = new List<OrderTicket>();
        private static readonly Dictionary<string, OrderBoard> boards = new Dictionary<string, OrderBoard>();
        internal static event System.Action BoardAvailable;
        /// <summary>Changes each Play session so boards and customers can register again.</summary>
        internal static int Generation { get; private set; }

        #endregion
        #region Methods
        #region Membership

        /// <summary>Registers a board and gives its free slots to waiting tickets.</summary>
        /// <param name="board">Board taking orders.</param>
        /// <returns>True if the board could claim its ID.</returns>
        internal static bool Add(OrderBoard board)
        {
            if (!boards.TryAdd(board.Identity, board))
            {
                Debug.LogWarning("Another active Order Board already uses ID: " + board.Identity, board);
                return false;
            }
            Fill();
            BoardAvailable?.Invoke();
            return true;
        }

        /// <summary>Gets the board's total slot count for a new customer's draw.</summary>
        /// <param name="identity">Destination board ID.</param>
        /// <param name="capacity">Configured number of slots, including occupied slots.</param>
        /// <returns>True if the board exists and has slots.</returns>
        internal static bool TryCapacity(string identity, out int capacity)
        {
            capacity = boards.TryGetValue(identity, out OrderBoard board) ? board.Capacity : 0;
            return capacity > 0;
        }

        /// <summary>Adds a waiting ticket and tries to assign a slot.</summary>
        /// <param name="ticket">Customer order to add.</param>
        internal static void Add(OrderTicket ticket)
        {
            tickets.Add(ticket);
            Fill();
        }

        /// <summary>Frees a disabled board's tickets so another board with the same ID can pick them up.</summary>
        /// <param name="board">Board leaving the active scene.</param>
        internal static void Remove(OrderBoard board)
        {
            if (boards.TryGetValue(board.Identity, out OrderBoard current) && current == board)
                boards.Remove(board.Identity);
            foreach (OrderTicket ticket in tickets)
                if (ticket.Board == board)
                    board.Release(ticket);
        }

        /// <summary>Removes a departing customer's tickets and offers the slots to the next tickets.</summary>
        /// <param name="owner">Customer whose orders should be removed.</param>
        internal static void Remove(ObjectAvailableOrders owner)
        {
            // Free every slot first so the next tickets are assigned in order.
            for (int index = tickets.Count - 1; index >= 0; index--)
                if (tickets[index].Owner == owner)
                {
                    OrderTicket ticket = tickets[index];
                    if (ticket.Board != null)
                        ticket.Board.Release(ticket);
                    tickets.RemoveAt(index);
                }
            Fill();
        }

        /// <summary>Tries to place each waiting ticket on the board it named.</summary>
        private static void Fill()
        {
            foreach (OrderTicket ticket in tickets)
                if (ticket.Board == null && ticket.Owner != null && boards.TryGetValue(ticket.Destination, out OrderBoard board))
                    board.TryAssign(ticket);
        }

        #endregion
        #region Play Entry

        /// <summary>Clears tickets, boards and listeners when a Play session starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            tickets.Clear();
            boards.Clear();
            BoardAvailable = null;
            Generation++;
        }

        /// <summary>Registers boards first and customers second when Play starts, including without scene reload.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            foreach (OrderBoard board in Object.FindObjectsByType<OrderBoard>())
                if (board.isActiveAndEnabled)
                    board.Initialize();
            foreach (ObjectAvailableOrders owner in Object.FindObjectsByType<ObjectAvailableOrders>())
                if (owner.isActiveAndEnabled)
                    owner.Initialize();
        }

        #endregion
        #endregion
    }
}
