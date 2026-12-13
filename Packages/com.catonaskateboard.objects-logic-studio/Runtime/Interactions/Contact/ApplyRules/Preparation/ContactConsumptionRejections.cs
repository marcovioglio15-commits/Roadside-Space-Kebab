using System.Collections.Generic;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Remembers items refused while a dialogue gate was closed.</summary>
    internal sealed class ContactConsumptionRejections
    {
        #region State

        /// <summary>Stores the pickup and release counts from an item's last refusal.</summary>
        private readonly struct Offering
        {
            internal readonly uint Pickup;
            internal readonly uint Release;

            /// <summary>Records the item counters used to detect a new offering.</summary>
            /// <param name="item">Offering whose contact was refused.</param>
            internal Offering(ObjectItem item)
            {
                Pickup = item.PickupRevision;
                Release = item.ReleaseRevision;
            }
        }

        private readonly Dictionary<ObjectItem, Offering> rejected = new Dictionary<ObjectItem, Offering>();
        private readonly List<ObjectItem> expired = new List<ObjectItem>();

        #endregion

        #region Methods

        #region Eligibility

        /// <summary>Records a refusal and checks whether to show the waiting dialogue again.</summary>
        /// <param name="item">Item that passed the contact filters but reached a closed gate.</param>
        /// <returns>True on the first refusal or after another player pickup.</returns>
        internal bool Reject(ObjectItem item)
        {
            // Repeat the waiting line only after a new pickup.
            bool known = rejected.TryGetValue(item, out Offering previous);
            bool announce = !known || previous.Pickup != item.PickupRevision;
            if (!announce && previous.Release == item.ReleaseRevision)
                return false;
            // Drop destroyed items when recording a new refusal.
            expired.Clear();
            foreach (ObjectItem candidate in rejected.Keys)
                if (candidate == null)
                    expired.Add(candidate);
            foreach (ObjectItem candidate in expired)
                rejected.Remove(candidate);
            rejected[item] = new Offering(item);
            return announce;
        }

        /// <summary>Checks whether the player still needs to release this refused item again.</summary>
        /// <param name="item">Offering considered after the consumption gate opens.</param>
        /// <returns>True while the item is held or has no newer Drop or Throw.</returns>
        internal bool Blocks(ObjectItem item)
        {
            // A bounce or separation does not count as another offering.
            if (!rejected.TryGetValue(item, out Offering offering))
                return false;
            if (item.IsCarried || item.ReleaseRevision == offering.Release)
                return true;
            rejected.Remove(item);
            return false;
        }

        /// <summary>Clears refusals at the start of the modifier's next spawn.</summary>
        internal void Clear()
        {
            rejected.Clear();
            expired.Clear();
        }

        #endregion

        #endregion
    }
}
