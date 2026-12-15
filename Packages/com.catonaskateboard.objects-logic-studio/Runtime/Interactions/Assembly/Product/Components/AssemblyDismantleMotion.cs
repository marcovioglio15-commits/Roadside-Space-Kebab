using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Scatters restored ingredients when a recipe is dismantled.</summary>
    internal static class AssemblyDismantleMotion
    {
        #region Constants

        private const float impactLift = 3.8f;
        private const float impactSpread = 4.5f;
        private const float edgePadding = 0.15f;

        #endregion

        #region Methods

        #region Physics

        /// <summary>Requires a player release before the originals can enter another recipe.</summary>
        /// <param name="ingredients">Original Grab components about to be detached.</param>
        internal static void BlockReinsertion(IReadOnlyList<ObjectGrab> ingredients)
        {
            // Block reinsertion before the ingredients become active near the station again.
            foreach (ObjectGrab ingredient in ingredients)
                if (ingredient != null)
                    ingredient.RequiresAssemblyRelease = true;
        }

        /// <summary>Launches the detached ingredients. A camera strike sends them farther and adds tumble.</summary>
        /// <param name="ingredients">Original Grab components released from the recipe.</param>
        /// <param name="center">World-space origin of the dismantled recipe.</param>
        /// <param name="settings">Upward and outward launch speeds.</param>
        /// <param name="station">Station providing the physical worktop footprint.</param>
        /// <param name="struck">Whether a camera strike reached the recipe.</param>
        internal static void Launch(IReadOnlyList<ObjectGrab> ingredients, Vector3 center, AssemblyDismantleSettings settings,
            ObjectAssemblyStation station, bool struck)
        {
            // Update physics so the worktop check uses the restored ingredient shapes.
            Physics.SyncTransforms();
            Bounds worktop = struck ? Worktop(station, center) : default;
            float lift = struck ? Mathf.Max(settings.Lift * 1.5f, impactLift) : settings.Lift;
            float spread = struck ? Mathf.Max(settings.Spread * 1.5f, impactSpread) : settings.Spread;
            for (int index = 0; index < ingredients.Count; index++)
            {
                ObjectGrab ingredient = ingredients[index];
                if (ingredient == null || ingredient.Body == null)
                    continue;
                Rigidbody body = ingredient.Body;
                // Fan out a strike evenly even if the ingredients all shared the same position.
                Vector3 outward = struck ? Vector3.zero : Vector3.ProjectOnPlane(body.position - center, Vector3.up);
                if (outward.sqrMagnitude < 0.0001f)
                    outward = Quaternion.Euler(0f, station.transform.eulerAngles.y + 360f * index / ingredients.Count, 0f) * Vector3.forward;
                outward.Normalize();
                body.isKinematic = false;
                body.useGravity = true;
                body.detectCollisions = true;
                body.WakeUp();
                float speed = spread;
                if (struck)
                {
                    // Give the ingredient enough speed to clear the worktop before it falls.
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                    speed = Mathf.Max(spread, ClearSpeed(ingredient, worktop, outward, lift));
                    body.AddTorque(Vector3.Cross(Vector3.up, outward) * 7f, ForceMode.VelocityChange);
                }
                body.AddForce(Vector3.up * lift + outward * speed, ForceMode.VelocityChange);
            }
        }

        /// <summary>Measures the bounds of the station's solid colliders.</summary>
        /// <param name="station">Table supporting the recipe.</param>
        /// <param name="center">Output fallback when the table has no solid shapes.</param>
        /// <returns>World-space bounds of the table geometry.</returns>
        private static Bounds Worktop(ObjectAssemblyStation station, Vector3 center)
        {
            // Skip triggers because contact ranges can extend past the worktop.
            Bounds bounds = new Bounds(center, Vector3.zero);
            foreach (Collider shape in station.GetComponentsInChildren<Collider>())
                if (shape.enabled && !shape.isTrigger)
                    bounds.Encapsulate(shape.bounds);
            return bounds;
        }

        /// <summary>Estimates the horizontal speed needed to move the ingredient beyond the worktop.</summary>
        /// <param name="ingredient">Restored body and collision shapes.</param>
        /// <param name="worktop">Solid station footprint.</param>
        /// <param name="outward">Horizontal direction of travel.</param>
        /// <param name="lift">Upward launch speed.</param>
        /// <returns>Estimated launch speed needed in the chosen direction.</returns>
        private static float ClearSpeed(ObjectGrab ingredient, Bounds worktop, Vector3 outward, float lift)
        {
            // Leave room for the ingredient to turn as it clears the edge.
            Vector3 position = ingredient.Body.position;
            float radius = edgePadding;
            foreach (Collider shape in ingredient.Colliders)
                if (shape != null && shape.enabled && !shape.isTrigger)
                    radius = Mathf.Max(radius, (shape.bounds.center - position).magnitude + shape.bounds.extents.magnitude + edgePadding);
            float x = Mathf.Abs(outward.x) > 0.001f
                ? (worktop.extents.x + radius + Mathf.Sign(outward.x) * (worktop.center.x - position.x)) / Mathf.Abs(outward.x) : float.PositiveInfinity;
            float z = Mathf.Abs(outward.z) > 0.001f
                ? (worktop.extents.z + radius + Mathf.Sign(outward.z) * (worktop.center.z - position.z)) / Mathf.Abs(outward.z) : float.PositiveInfinity;
            float travelTime = lift / Mathf.Max(0.01f, -Physics.gravity.y);
            return Mathf.Min(x, z) * (1f / travelTime + ingredient.Body.linearDamping);
        }

        #endregion

        #endregion
    }
}
