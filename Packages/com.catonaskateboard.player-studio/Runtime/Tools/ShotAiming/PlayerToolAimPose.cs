using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Finds an arm position and rotation that let an offset muzzle aim at the target.</summary>
    internal static class PlayerToolAimPose
    {
        #region Methods

        #region Geometry

        /// <summary>Solves the rotation that puts the muzzle's forward ray through the target.</summary>
        /// <param name="position">Proposed world pivot position.</param>
        /// <param name="offset">World offset from the pivot to the muzzle before aiming.</param>
        /// <param name="forward">Muzzle forward direction before aiming.</param>
        /// <param name="target">Exact cursor hit or range endpoint.</param>
        /// <param name="clearance">Minimum forward distance beyond the muzzle.</param>
        /// <param name="correction">Rotation to apply to the arm's starting pose.</param>
        /// <returns>True when the rotated muzzle can point forward through the target.</returns>
        internal static bool Solve(Vector3 position, Vector3 offset, Vector3 forward, Vector3 target, float clearance, out Quaternion correction)
        {
            // Find how far along the muzzle ray the point is before rotating that point to the target.
            correction = Quaternion.identity;
            Vector3 direction = target - position;
            float projection = Vector3.Dot(offset, forward);
            float discriminant = projection * projection + direction.sqrMagnitude - offset.sqrMagnitude;
            if (discriminant < 0f || direction.sqrMagnitude < 0.000001f)
                return false;
            float travel = Mathf.Sqrt(discriminant) - projection;
            if (travel < clearance)
                return false;
            correction = Quaternion.FromToRotation(offset + forward * travel, direction);
            return true;
        }

        /// <summary>Finds a clear aiming offset during normal aim and refines the best choice.</summary>
        /// <param name="query">Current camera, geometry and exact target.</param>
        /// <param name="preferred">Previous horizontal offset to keep when it still works.</param>
        /// <param name="distance">Maximum horizontal displacement.</param>
        /// <returns>Best horizontal offset, or the previous one when every candidate is blocked.</returns>
        internal static Vector2 Find(PlayerToolAimQuery query, Vector2 preferred, float distance)
        {
            // Use the resting pose whenever it has a clear view and aim.
            if (query.Score(Vector2.zero, out _, out _) < float.PositiveInfinity)
                return Vector2.zero;
            Vector2 best = preferred;
            float score = query.Score(preferred, out _, out _);
            // Test rings around the arm only when the previous offset is also blocked.
            if (!float.IsFinite(score))
                for (int ring = 1; ring <= 5; ring++)
                    for (int direction = 0; direction < 8; direction++)
                    {
                        float angle = direction * Mathf.PI * 0.25f;
                        Consider(query, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (distance * ring / 5f), ref best, ref score);
                    }
            // Refine in smaller steps so the arm can respond smoothly to moving obstacles.
            float step = distance * 0.1f;
            for (int pass = 0; pass < 5; pass++, step *= 0.5f)
            {
                Vector2 centre = best;
                for (int direction = 0; direction < 4; direction++)
                {
                    Vector2 candidate = centre + RefinementOffset(direction, step);
                    if (candidate.sqrMagnitude <= distance * distance)
                        Consider(query, candidate, ref best, ref score);
                }
            }
            return best;
        }

        /// <summary>Provides the four step directions shared by normal aim and shot alignment.</summary>
        /// <param name="side">Direction index from zero to three.</param>
        /// <param name="step">Current horizontal refinement distance.</param>
        /// <returns>A right, left, forward or backward displacement.</returns>
        internal static Vector2 RefinementOffset(int side, float step)
        {
            return (side switch
            {
                0 => Vector2.right,
                1 => Vector2.left,
                2 => Vector2.up,
                _ => Vector2.down
            }) * step;
        }

        /// <summary>Replaces the current aiming offset when the candidate has a lower cost.</summary>
        /// <param name="query">Current clearance, visibility, and aim checks.</param>
        /// <param name="candidate">Horizontal displacement to evaluate.</param>
        /// <param name="best">Best offset found so far.</param>
        /// <param name="score">Current lowest cost.</param>
        private static void Consider(PlayerToolAimQuery query, Vector2 candidate, ref Vector2 best, ref float score)
        {
            float cost = query.Score(candidate, out _, out _);
            if (cost >= score)
                return;
            best = candidate;
            score = cost;
        }

        #endregion

        #endregion
    }
}
