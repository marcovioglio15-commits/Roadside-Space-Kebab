using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Collects nearby bodies and queues them nearest first for the Black Hole to check.</summary>
    internal sealed class BlackHoleCandidates
    {
        #region State

        /// <summary>Stores the distance and ID used to sort one body.</summary>
        private readonly struct Candidate : IComparable<Candidate>
        {
            internal readonly Rigidbody Body;
            private readonly float distance;
            private readonly EntityId identity;

            #region Methods

            /// <summary>Saves the body's distance to the collector and its Unity ID.</summary>
            /// <param name="body">Distinct physical root.</param>
            /// <param name="destination">Collector point used for the distance check.</param>
            internal Candidate(Rigidbody body, Vector3 destination)
            {
                Body = body;
                distance = (body.worldCenterOfMass - destination).sqrMagnitude;
                identity = body.GetEntityId();
            }

            /// <summary>Sorts by distance and breaks ties with the body's ID.</summary>
            /// <param name="other">Candidate being ordered.</param>
            /// <returns>Nearest-first order followed by instance identity.</returns>
            public int CompareTo(Candidate other)
            {
                int order = distance.CompareTo(other.distance);
                return order != 0 ? order : identity.CompareTo(other.identity);
            }

            #endregion
        }

        private readonly List<Candidate> pending = new List<Candidate>();
        private readonly HashSet<Rigidbody> unique = new HashSet<Rigidbody>();
        private Collider[] hits = new Collider[64];
        private int cursor;

        #endregion
        #region Properties

        /// <summary>Whether the snapshot still contains candidates to inspect.</summary>
        internal bool Pending => cursor < pending.Count;

        #endregion
        #region Methods
        #region Collection

        /// <summary>Collects matching Rigidbody candidates from the configured area or radius.</summary>
        /// <param name="owner">Source defining the optional area.</param>
        /// <param name="point">Collector point for fallback radius and nearest-first priority.</param>
        /// <param name="run">Pull that excludes finished or already tracked bodies.</param>
        internal void Scan(ObjectEject owner, Vector3 point, BlackHoleRun run)
        {
            Clear();
            BlackHoleSettings settings = owner.Settings.BlackHole;
            int count;
            // Grow the reusable buffer when it fills so sorting sees every candidate.
            while (true)
            {
                count = settings.Area.Enabled ? settings.Area.Overlap(owner.transform, hits)
                    : Physics.OverlapSphereNonAlloc(point, settings.Radius, hits, ~0, QueryTriggerInteraction.Collide);
                if (count < hits.Length)
                    break;
                Array.Resize(ref hits, checked(hits.Length * 2));
            }
            // Count each Rigidbody once even when several of its colliders overlap.
            for (int index = 0; index < count; index++)
            {
                Rigidbody body = hits[index].attachedRigidbody;
                hits[index] = null;
                if (body != null && unique.Add(body) && run.CanConsider(body))
                    pending.Add(new Candidate(body, point));
            }
            pending.Sort();
        }

        /// <summary>Takes the next body in the sorted overlap results.</summary>
        /// <returns>Next physical root, possibly destroyed since collection.</returns>
        internal Rigidbody Take()
        {
            return pending[cursor++].Body;
        }

        /// <summary>Clears the candidates and keeps the buffers for the next scan.</summary>
        internal void Clear()
        {
            pending.Clear();
            unique.Clear();
            cursor = 0;
        }

        #endregion
        #endregion
    }
}
