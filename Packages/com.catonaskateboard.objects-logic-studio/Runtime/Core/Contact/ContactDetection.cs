using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Finds nearby items whose shapes are touching, including carried items with no collision callback.</summary>
    internal sealed class ContactDetection
    {
        #region State

        private readonly Collider[] buffer = new Collider[128];
        private Collider[] owned;
        private static int synchronizedFrame = -1;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Caches the item's own colliders when it activates or its geometry changes.</summary>
        /// <param name="item">Item whose owned collider hierarchy is queried.</param>
        internal void Bind(ObjectItem item)
        {
            // Stop ownership at child items so their colliders stay with them.
            List<Collider> colliders = new List<Collider>();
            foreach (Collider collider in item.GetComponentsInChildren<Collider>(true))
                if (collider.GetComponentInParent<ObjectItem>() == item)
                    colliders.Add(collider);
            owned = colliders.ToArray();
        }

        #endregion

        #region Queries

        /// <summary>Collects physical contacts for a contact rule before checking its target flags.</summary>
        /// <param name="item">Owner excluded from results.</param>
        /// <param name="settings">Distance tolerance and trigger policy.</param>
        /// <param name="contacts">Reusable destination cleared before the query.</param>
        internal void Query(ObjectItem item, ContactModificationRule settings, HashSet<ObjectItem> contacts)
        {
            // Keep checking a touching item after the effect changes its flags.
            Query(item, settings.ContactTolerance, settings.IncludeTriggers, contacts, filters: settings);
        }

        /// <summary>Collects touching items from the owner's shapes and any extra contact surfaces.</summary>
        /// <param name="item">Owner excluded from the results.</param>
        /// <param name="tolerance">Allowed surface separation.</param>
        /// <param name="includeTriggers">Whether trigger surfaces participate.</param>
        /// <param name="contacts">Reusable result set.</param>
        /// <param name="extensions">Temporary surfaces that contribute contacts for this owner.</param>
        /// <param name="filters">Optional rules for excluding bodies controlled by other interactions.</param>
        internal void Query(ObjectItem item, float tolerance, bool includeTriggers, HashSet<ObjectItem> contacts,
            IReadOnlyList<Collider> extensions = null, ContactModificationRule filters = null)
        {
            // Push transforms into physics once for the frame's passive contact checks.
            contacts.Clear();
            if (synchronizedFrame != Time.frameCount)
            {
                Physics.SyncTransforms();
                synchronizedFrame = Time.frameCount;
            }
            PhysicsScene scene = item.gameObject.scene.GetPhysicsScene();
            foreach (Collider collider in owned)
                if (!Scan(scene, item, collider, tolerance, includeTriggers, contacts, filters))
                {
                    contacts.Clear();
                    return;
                }
            if (extensions != null)
                for (int index = 0; index < extensions.Count; index++)
                    if (!Scan(scene, item, extensions[index], tolerance, includeTriggers, contacts, filters))
                    {
                        contacts.Clear();
                        return;
                    }
        }

        /// <summary>Finds items touching one collider using an overlap search followed by a shape test.</summary>
        /// <param name="scene">Physics scene containing both shapes.</param>
        /// <param name="item">Primary owner excluded from the results.</param>
        /// <param name="surface">Shape temporarily contributing to the owner.</param>
        /// <param name="tolerance">Maximum separation in metres.</param>
        /// <param name="includeTriggers">Whether trigger shapes participate.</param>
        /// <param name="contacts">Unique candidates found so far.</param>
        /// <param name="filters">Optional rules for excluding bodies controlled by other interactions.</param>
        /// <returns>False if the overlap buffer filled and results cannot be trusted.</returns>
        private bool Scan(PhysicsScene scene, ObjectItem item, Collider surface, float tolerance, bool includeTriggers,
            HashSet<ObjectItem> contacts, ContactModificationRule filters)
        {
            if (!Usable(surface, includeTriggers) || filters != null && ExcludesMotion(surface, item, filters))
                return true;
            Bounds bounds = surface.bounds;
            int count = scene.OverlapSphere(bounds.center, bounds.extents.magnitude + tolerance, buffer, ~0,
                includeTriggers ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore);
            if (count == buffer.Length)
                return false;

            // Record an item once even if multiple colliders are touching it.
            int layer = surface.gameObject.layer;
            for (int index = 0; index < count; index++)
            {
                Collider other = buffer[index];
                if (other == surface || !Usable(other, includeTriggers)
                    || other.GetComponentInParent<ObjectItem>() is not ObjectItem candidate
                    || candidate == item || !candidate.isActiveAndEnabled || candidate.IsConsumed || contacts.Contains(candidate)
                    || Physics.GetIgnoreLayerCollision(layer, other.gameObject.layer) || Physics.GetIgnoreCollision(surface, other))
                    continue;
                if ((filters == null || !ExcludesMotion(other, candidate, filters)) && Touches(surface, other, tolerance))
                    contacts.Add(candidate);
            }
            return true;
        }

        /// <summary>Checks whether gravity or Black Hole motion excludes this body from the rule.</summary>
        /// <param name="shape">Collider on either side of the contact.</param>
        /// <param name="item">Item owning this contact shape and its release history.</param>
        /// <param name="settings">Independent exclusions and the Gravity Generator release grace.</param>
        /// <returns>True when an enabled filter excludes the current physical owner.</returns>
        internal static bool ExcludesMotion(Collider shape, ObjectItem item, ContactModificationRule settings)
        {
            // The release grace applies to the Gravity Generator filter only.
            if (!settings.IgnoreBlackHole && !settings.IgnoreGravityGenerator)
                return false;
            Rigidbody body = shape.attachedRigidbody;
            return body != null && (settings.IgnoreBlackHole && BlackHoleRun.Contains(body)
                || settings.IgnoreGravityGenerator && !body.isKinematic && GravitySuspension.Contains(body)
                    && (settings.GravityReleaseGrace <= 0f || Time.timeAsDouble - item.LastPlayerReleaseTime >= settings.GravityReleaseGrace));
        }

        /// <summary>Checks whether a collider is active and supported by the contact test.</summary>
        /// <param name="collider">Potential contact shape.</param>
        /// <param name="triggers">Whether trigger shapes are eligible.</param>
        /// <returns>True for active primitive, convex or static concave mesh geometry.</returns>
        internal static bool Usable(Collider collider, bool triggers)
        {
            return Supported(collider, triggers) && ActiveHierarchy(collider.transform);
        }

        /// <summary>Checks supported shapes inside a prefab or staged root using local activation.</summary>
        /// <param name="collider">Collider inside the interaction owner.</param>
        /// <param name="triggers">Whether trigger surfaces are accepted.</param>
        /// <param name="root">Owner whose external activation is ignored.</param>
        /// <returns>True when the configured shape and descendant switches are usable.</returns>
        internal static bool Configured(Collider collider, bool triggers, Transform root)
        {
            return Supported(collider, triggers) && InteractionHierarchy.ActiveWithin(collider.transform, root);
        }

        /// <summary>Checks whether the collider type and body can take part in the contact test.</summary>
        /// <param name="collider">Proposed contact shape.</param>
        /// <param name="triggers">Whether trigger surfaces are accepted.</param>
        /// <returns>True for supported primitive, convex or static concave geometry.</returns>
        private static bool Supported(Collider collider, bool triggers)
        {
            // Concave meshes must be solid and either static or on a kinematic body.
            return collider != null && collider.enabled && (triggers || !collider.isTrigger)
                && (collider is BoxCollider or SphereCollider or CapsuleCollider
                    || collider is MeshCollider { sharedMesh: not null } mesh
                        && (mesh.convex || !mesh.isTrigger && (mesh.attachedRigidbody == null || mesh.attachedRigidbody.isKinematic)));
        }

        /// <summary>Checks scene activation or the saved parent switches of a prefab asset.</summary>
        /// <param name="target">Collider transform being validated.</param>
        /// <returns>True for an active hierarchy, including an enabled prefab asset outside a scene.</returns>
        private static bool ActiveHierarchy(Transform target)
        {
            if (target.gameObject.activeInHierarchy)
                return true;
            if (Application.isPlaying || target.gameObject.scene.IsValid())
                return false;
            for (Transform branch = target; branch != null; branch = branch.parent)
                if (!branch.gameObject.activeSelf)
                    return false;
            return true;
        }

        /// <summary>Checks shape overlap or a surface gap within the configured tolerance.</summary>
        /// <param name="first">Owned shape.</param>
        /// <param name="second">Matching participant's shape.</param>
        /// <param name="tolerance">Maximum contact separation in metres.</param>
        /// <returns>True when shapes overlap or their surface points are within tolerance.</returns>
        internal static bool Touches(Collider first, Collider second, float tolerance)
        {
            // Concave surfaces need penetration probes because ClosestPoint cannot sample them.
            if (first is MeshCollider { convex: false } || second is MeshCollider { convex: false })
                return ContactMeshProximity.Touches(first, second, tolerance);
            // Check overlap first. Refine closest points to find small gaps between separate shapes.
            if (Physics.ComputePenetration(first, first.transform.position, first.transform.rotation,
                second, second.transform.position, second.transform.rotation, out _, out _))
                return true;
            Vector3 point = first.ClosestPoint(second.bounds.center);
            for (int pass = 0; pass < 4; pass++)
            {
                Vector3 other = second.ClosestPoint(point);
                point = first.ClosestPoint(other);
                if ((point - other).sqrMagnitude <= tolerance * tolerance)
                    return true;
            }
            return false;
        }

        #endregion

        #endregion
    }
}
