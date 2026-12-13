using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps eligible collision hits until the contact modifier can process them.</summary>
    internal sealed class ContactImpactBuffer
    {
        #region State

        /// <summary>Stores the item and counters used to check whether a queued collision is still current.</summary>
        private readonly struct Offering
        {
            internal readonly ObjectItem Item;
            internal readonly uint Pickup;
            internal readonly uint Release;
            internal readonly int Frame;

            /// <summary>Records the frame and item counters for this collision.</summary>
            /// <param name="item">Contact item accepted during the collision callback.</param>
            internal Offering(ObjectItem item)
            {
                Item = item;
                Pickup = item.PickupRevision;
                Release = item.ReleaseRevision;
                Frame = Time.frameCount;
            }
        }

        private readonly Queue<Offering> pending = new Queue<Offering>();
        private readonly HashSet<ObjectItem> recorded = new HashSet<ObjectItem>();

        #endregion
        #region Methods
        #region Buffering

        /// <summary>Queues one hit per item, even if several colliders report it.</summary>
        /// <param name="item">Eligible contact item to keep until LateUpdate.</param>
        internal void Record(ObjectItem item)
        {
            if (recorded.Add(item))
                pending.Enqueue(new Offering(item));
        }

        /// <summary>Takes the next hit whose item and counters still match.</summary>
        /// <param name="item">Receives a valid contact item, or null when none remain.</param>
        /// <returns>True when a hit from this frame is still usable.</returns>
        internal bool TryTake(out ObjectItem item)
        {
            // Discard hits from earlier frames and items changed by pickup, release or consumption.
            while (pending.Count > 0)
            {
                Offering offering = pending.Dequeue();
                recorded.Remove(offering.Item);
                if (offering.Frame != Time.frameCount || offering.Item == null || !offering.Item.isActiveAndEnabled
                    || offering.Item.IsConsumed || offering.Pickup != offering.Item.PickupRevision
                    || offering.Release != offering.Item.ReleaseRevision)
                    continue;
                item = offering.Item;
                return true;
            }
            item = null;
            return false;
        }

        /// <summary>Clears queued hits when the modifier stops.</summary>
        internal void Clear()
        {
            pending.Clear();
            recorded.Clear();
        }

        #endregion
        #endregion
    }
}
