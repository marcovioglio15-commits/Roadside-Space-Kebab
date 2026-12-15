using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lets nearby bodies pass through each other during the pull and restores collisions after they separate.</summary>
    internal sealed class BlackHoleTraffic
    {
        #region State

        /// <summary>Stores one body's colliders and current and predicted bounds.</summary>
        private sealed class Participant
        {
            internal readonly BlackHoleBody Entry;
            internal readonly Collider[] Shapes;
            internal readonly uint Identity;
            internal Bounds Current;
            internal Bounds Swept;
            internal bool Valid;
            internal bool Stream;

            #region Methods

            /// <summary>Collects the solid colliders attached to this body.</summary>
            /// <param name="entry">Newly admitted stream participant.</param>
            /// <param name="identity">Unique sequential index within this activation.</param>
            internal Participant(BlackHoleBody entry, uint identity)
            {
                Entry = entry;
                Identity = identity;
                List<Collider> shapes = new List<Collider>();
                foreach (Collider shape in entry.Shapes)
                    if (shape != null && !shape.isTrigger && shape.attachedRigidbody == entry.Body)
                        shapes.Add(shape);
                Shapes = shapes.ToArray();
            }

            /// <summary>Measures the current body and expands its bounds for the next move and rotation.</summary>
            /// <param name="deltaTime">Duration of the next physics step.</param>
            internal void Refresh(float deltaTime)
            {
                Valid = false;
                Stream = false;
                if (Entry.Body == null || !Entry.Body.gameObject.activeInHierarchy)
                    return;
                // Combine each active collider's bounds once before testing pairs.
                foreach (Collider shape in Shapes)
                    if (shape != null && shape.enabled && shape.gameObject.activeInHierarchy)
                    {
                        if (Valid)
                            Current.Encapsulate(shape.bounds);
                        else
                            Current = shape.bounds;
                        Valid = true;
                    }
                Swept = Current;
                Stream = Valid && Entry.InStream;
                if (!Valid || Entry.Body.isKinematic)
                    return;
                Bounds end = Current;
                end.center += Entry.Body.linearVelocity * deltaTime;
                Swept.Encapsulate(end);
                float rotation = Entry.Body.angularVelocity.magnitude * deltaTime;
                float radius = rotation > 0f ? Current.extents.magnitude + (Current.center - Entry.Body.worldCenterOfMass).magnitude : 0f;
                Swept.Expand(0.02f + 2f * radius * Mathf.Min(1f, rotation));
            }

            #endregion
        }

        /// <summary>Stores a collider pair whose collision this pull disabled.</summary>
        private readonly struct Collision
        {
            internal readonly Collider First;
            internal readonly Collider Second;

            #region Methods

            /// <summary>Records the two colliders for later restoration.</summary>
            /// <param name="first">First participant's shape.</param>
            /// <param name="second">Second participant's shape.</param>
            internal Collision(Collider first, Collider second)
            {
                First = first;
                Second = second;
            }

            #endregion
        }

        /// <summary>Stores temporary collider exclusions for two nearby bodies.</summary>
        private sealed class Pair
        {
            internal readonly Participant First;
            internal readonly Participant Second;
            internal readonly ulong Key;
            internal readonly List<Collision> Collisions = new List<Collision>();

            #region Methods

            /// <summary>Disables collisions between the bodies' solid colliders.</summary>
            /// <param name="first">First nearby participant.</param>
            /// <param name="second">Second nearby participant.</param>
            /// <param name="key">Order-independent body identity.</param>
            internal Pair(Participant first, Participant second, ulong key)
            {
                First = first;
                Second = second;
                Key = key;
                foreach (Collider shape in first.Shapes)
                    foreach (Collider other in second.Shapes)
                        if (shape != null && other != null && !Physics.GetIgnoreCollision(shape, other))
                        {
                            Physics.IgnoreCollision(shape, other);
                            Collisions.Add(new Collision(shape, other));
                        }
            }

            /// <summary>Restores the collider pairs that this pull chose to ignore.</summary>
            internal void Restore()
            {
                foreach (Collision collision in Collisions)
                    if (collision.First != null && collision.Second != null)
                        Physics.IgnoreCollision(collision.First, collision.Second, false);
            }

            #endregion
        }

        /// <summary>Sorts the predicted bounds along the chosen sweep axis.</summary>
        private sealed class AxisComparer : IComparer<Participant>
        {
            internal int Axis;

            #region Methods

            /// <summary>Sorts valid bodies before inactive entries, then by their minimum bound.</summary>
            /// <param name="first">First cached participant.</param>
            /// <param name="second">Second cached participant.</param>
            /// <returns>Ascending minimum-bound order for valid participants.</returns>
            public int Compare(Participant first, Participant second)
            {
                if (first.Valid != second.Valid)
                    return first.Valid ? -1 : 1;
                return first.Swept.min[Axis].CompareTo(second.Swept.min[Axis]);
            }

            #endregion
        }

        private readonly List<Participant> participants = new List<Participant>();
        private readonly List<Pair> pairs = new List<Pair>();
        private readonly HashSet<ulong> keys = new HashSet<ulong>();
        private readonly AxisComparer comparer = new AxisComparer();

        #endregion
        #region Properties

        /// <summary>Whether any collider pairs still need to separate.</summary>
        internal bool Pending => pairs.Count > 0;

        #endregion
        #region Methods
        #region Ownership

        /// <summary>Adds a body for proximity checks on later physics steps.</summary>
        /// <param name="entry">Newly acquired body.</param>
        internal void Add(BlackHoleBody entry)
        {
            participants.Add(new Participant(entry, (uint)participants.Count));
        }

        /// <summary>Restores every saved collider pair and clears the participant list.</summary>
        internal void Restore()
        {
            foreach (Pair pair in pairs)
                pair.Restore();
            pairs.Clear();
            keys.Clear();
            participants.Clear();
        }

        #endregion
        #region Proximity

        /// <summary>Updates predicted bounds, restores separated pairs and ignores new overlapping stream pairs.</summary>
        /// <param name="deltaTime">Duration of the next physics step.</param>
        /// <param name="active">Whether attraction can still produce new stream contacts.</param>
        internal void Tick(float deltaTime, bool active)
        {
            if (participants.Count == 0)
                return;
            Bounds spread = default;
            bool initialized = false;
            foreach (Participant participant in participants)
            {
                participant.Refresh(deltaTime);
                if (!participant.Valid)
                    continue;
                if (initialized)
                    spread.Encapsulate(participant.Current.center);
                else
                    spread = new Bounds(participant.Current.center, Vector3.zero);
                initialized = true;
            }
            // Restore pairs that no longer overlap. Fill their list slots from the end.
            for (int index = pairs.Count - 1; index >= 0; index--)
            {
                Pair pair = pairs[index];
                if (pair.First.Valid && pair.Second.Valid
                    && (pair.First.Current.Intersects(pair.Second.Current)
                        || active && pair.First.Stream && pair.Second.Stream
                        && (pair.First.Entry.Attracting || pair.Second.Entry.Attracting)
                        && pair.First.Swept.Intersects(pair.Second.Swept)))
                    continue;
                pair.Restore();
                keys.Remove(pair.Key);
                pairs[index] = pairs[pairs.Count - 1];
                pairs.RemoveAt(pairs.Count - 1);
            }
            if (!active)
                return;
            comparer.Axis = spread.size.x >= spread.size.y && spread.size.x >= spread.size.z ? 0
                : spread.size.y >= spread.size.z ? 1 : 2;
            participants.Sort(comparer);
            // Walk bounds in axis order so distant bodies never reach the collider-pair checks.
            for (int index = 0; index < participants.Count; index++)
            {
                Participant first = participants[index];
                if (!first.Valid)
                    break;
                if (!first.Stream)
                    continue;
                float limit = first.Swept.max[comparer.Axis];
                for (int other = index + 1; other < participants.Count; other++)
                {
                    Participant second = participants[other];
                    if (!second.Valid || second.Swept.min[comparer.Axis] > limit)
                        break;
                    if (!second.Stream || !first.Entry.Attracting && !second.Entry.Attracting
                        || !first.Swept.Intersects(second.Swept))
                        continue;
                    ulong key = first.Identity < second.Identity ? (ulong)first.Identity << 32 | second.Identity
                        : (ulong)second.Identity << 32 | first.Identity;
                    if (keys.Add(key))
                        pairs.Add(new Pair(first, second, key));
                }
            }
        }

        #endregion
        #endregion
    }
}
