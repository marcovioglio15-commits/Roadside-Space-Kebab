using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Temporarily skips collisions between nearby pieces released by the same hit.</summary>
    internal static class ShotBurstCollisions
    {
        #region State

        private static readonly List<(Collider First, Collider Second, float Deadline)> pairs = new List<(Collider, Collider, float)>(16);
        private static readonly List<Collider[]> earlier = new List<Collider[]>(16);
        private static int impact;
        private static float checkedStep = float.NegativeInfinity;

        #endregion

        #region Methods

        #region Burst Pairs

        /// <summary>Checks the new piece against earlier outputs from this direct or area hit.</summary>
        /// <param name="output">Shapes on the newly released piece.</param>
        internal static void Add(Collider[] output)
        {
            if (output == null)
                return;
            // A new hit starts a new list of pieces. Its area targets share the impact ID.
            if (impact != InteractionProjectileInput.Impact)
            {
                earlier.Clear();
                impact = InteractionProjectileInput.Impact;
            }
            foreach (Collider[] other in earlier)
                IgnoreBriefly(output, other);
            earlier.Add(output);
            checkedStep = Time.fixedTime;
        }

        /// <summary>Ignores nearby solid pairs for up to 0.3 physics seconds while the pieces separate.</summary>
        /// <param name="output">Shapes on the released piece.</param>
        /// <param name="others">Shapes it needs to clear during launch.</param>
        internal static void IgnoreBriefly(Collider[] output, Collider[] others)
        {
            // Track only pairs changed here so existing collision exclusions stay in place.
            checkedStep = Time.fixedTime;
            float deadline = checkedStep + 0.3f;
            foreach (Collider first in output)
                foreach (Collider second in others)
                    if (first != null && second != null && first != second && !first.isTrigger && !second.isTrigger
                        && first.enabled && second.enabled && first.gameObject.activeInHierarchy && second.gameObject.activeInHierarchy
                        && Close(first, second) && !Physics.GetIgnoreCollision(first, second))
                    {
                        Physics.IgnoreCollision(first, second);
                        pairs.Add((first, second, deadline));
                    }
        }

        /// <summary>Checks whether the starting bounds are close enough to need a grace period.</summary>
        /// <param name="first">New output shape.</param>
        /// <param name="second">Earlier output shape.</param>
        /// <returns>True when their starting bounds are close.</returns>
        private static bool Close(Collider first, Collider second)
        {
            Bounds bounds = first.bounds;
            bounds.Expand(0.9f);
            return bounds.Intersects(second.bounds);
        }

        /// <summary>Clears the output list after the observer handles the impact targets.</summary>
        internal static void EndImpacts() => earlier.Clear();

        /// <summary>Restores the pair when it has separated after the initial grace period or the deadline passes.</summary>
        /// <param name="immediate">Restores every pair when the observer or Play session ends.</param>
        internal static void Restore(bool immediate = false)
        {
            if (immediate)
                EndImpacts();
            // Check pending pairs once per physics step unless shutdown requests immediate restore.
            if (pairs.Count == 0 || !immediate && checkedStep == Time.fixedTime)
                return;
            checkedStep = Time.fixedTime;
            for (int index = pairs.Count - 1; index >= 0; index--)
            {
                (Collider first, Collider second, float deadline) = pairs[index];
                if (first != null && second != null)
                {
                    if (!immediate && checkedStep < deadline && (checkedStep < deadline - 0.2f || first.bounds.Intersects(second.bounds)))
                        continue;
                    Physics.IgnoreCollision(first, second, false);
                }
                pairs[index] = pairs[pairs.Count - 1];
                pairs.RemoveAt(pairs.Count - 1);
            }
        }

        #endregion

        #endregion
    }
}
