using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Searches clear arm poses for the shot that best matches the cursor hit.</summary>
    internal static class PlayerToolShotSearch
    {
        #region Types

        /// <summary>Stores one pose's target match, impact error, and movement cost.</summary>
        private readonly struct Candidate
        {
            internal readonly Vector2 Offset;
            internal readonly int Priority;
            internal readonly float Error;
            internal readonly float Cost;

            #region Methods

            /// <summary>Keeps the values used to compare this pose against other test poses.</summary>
            /// <param name="offset">Horizontal pose displacement.</param>
            /// <param name="priority">Rank for hitting the selected collider and fitting an effect.</param>
            /// <param name="error">Squared distance between the predicted impact and cursor hit.</param>
            /// <param name="cost">Arm movement and visibility cost for tied candidates.</param>
            internal Candidate(Vector2 offset, int priority, float error, float cost)
            {
                Offset = offset;
                Priority = priority;
                Error = error;
                Cost = cost;
            }

            #endregion
        }

        #endregion

        #region Methods

        #region Search

        /// <summary>Checks the current and resting poses, then searches nearby positions for a better shot.</summary>
        /// <param name="query">Aim, clearance, and visibility checks for the current view.</param>
        /// <param name="projectiles">Projectile system that predicts the hit and effect.</param>
        /// <param name="settings">Search distance, samples, and shot range.</param>
        /// <param name="current">Currently displayed horizontal displacement.</param>
        /// <param name="target">Physical cursor target position.</param>
        /// <param name="collider">Collider selected by the cursor ray.</param>
        /// <param name="destination">Best offset found by the search.</param>
        /// <returns>True when at least one pose has room and is visible.</returns>
        internal static bool TryFind(PlayerToolAimQuery query, PlayerToolProjectiles projectiles, PlayerToolWeaponSettings settings,
            Vector2 current, Vector3 target, Collider collider, out Vector2 destination)
        {
            Candidate best = Evaluate(query, projectiles, settings.Distance, current, target, collider);
            Consider(Evaluate(query, projectiles, settings.Distance, Vector2.zero, target, collider), ref best);
            // Spread test poses across the allowed circle around the resting arm.
            for (int sample = 0; sample < settings.ShotAlignmentSamples; sample++)
            {
                float angle = sample * 2.39996323f;
                Vector2 candidate = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle))
                    * (settings.RepositionDistance * Mathf.Sqrt((sample + 0.5f) / settings.ShotAlignmentSamples));
                Consider(Evaluate(query, projectiles, settings.Distance, candidate, target, collider), ref best);
            }
            // Take smaller steps around the best pose to refine the result.
            float step = settings.RepositionDistance * 0.1f;
            for (int pass = 0; pass < 3; pass++, step *= 0.5f)
            {
                Vector2 centre = best.Offset;
                for (int side = 0; side < 4; side++)
                {
                    Vector2 candidate = centre + PlayerToolAimPose.RefinementOffset(side, step);
                    if (candidate.sqrMagnitude <= settings.RepositionDistance * settings.RepositionDistance)
                        Consider(Evaluate(query, projectiles, settings.Distance, candidate, target, collider), ref best);
                }
            }
            destination = best.Offset;
            return best.Priority < int.MaxValue;
        }

        /// <summary>Checks the pose and ranks where its projectile and fitted effect would land.</summary>
        /// <param name="query">Current feasible-pose query.</param>
        /// <param name="projectiles">Projectile system that predicts the contact.</param>
        /// <param name="range">Maximum bullet distance.</param>
        /// <param name="candidate">Horizontal pose being tested.</param>
        /// <param name="target">Cursor target position.</param>
        /// <param name="collider">Expected physical target.</param>
        /// <returns>Pose score, with the worst rank when the arm cannot use that position.</returns>
        private static Candidate Evaluate(PlayerToolAimQuery query, PlayerToolProjectiles projectiles, float range,
            Vector2 candidate, Vector3 target, Collider collider)
        {
            float cost = query.Score(candidate, out Vector3 muzzle, out Vector3 direction);
            if (!float.IsFinite(cost))
                return new Candidate(candidate, int.MaxValue, float.PositiveInfinity, cost);
            PlayerToolShotPrediction prediction = projectiles.Preview(muzzle, direction, range);
            // Rank hits on the target collider ahead of hits on an obstacle or misses.
            int priority = prediction.Hit ? (prediction.Contact.collider == collider ? 0 : 2) : 4;
            if (!prediction.HasImpact)
                priority++;
            Vector3 point = prediction.HasImpact ? prediction.Position : prediction.Hit ? prediction.Contact.point : prediction.Position;
            return new Candidate(candidate, priority, (point - target).sqrMagnitude, cost);
        }

        /// <summary>Keeps the better hit and uses arm movement cost to break close ties.</summary>
        /// <param name="candidate">New forecast result.</param>
        /// <param name="best">Receives a better feasible result.</param>
        private static void Consider(Candidate candidate, ref Candidate best)
        {
            if (candidate.Priority < best.Priority || candidate.Priority == best.Priority
                && (candidate.Error < best.Error - 0.000001f || Mathf.Abs(candidate.Error - best.Error) <= 0.000001f && candidate.Cost < best.Cost))
                best = candidate;
        }

        #endregion

        #endregion
    }
}
