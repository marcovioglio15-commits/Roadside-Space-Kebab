using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Holds cut pieces as one body until they are thrown, dropped or released on cancellation.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class SliceCarryGroup : MonoBehaviour
    {
        #region State

        private SliceCarryPart[] parts;
        private ObjectGrab grab;
        private Rigidbody body;
        private Vector3 carryCenter;
        private int count;
        private bool throwAsShuriken;
        private bool released;

        #endregion

        #region Methods

        #region Construction

        /// <summary>Builds an inactive carry group that uses the source's Grab, Drop and Throw settings.</summary>
        /// <param name="source">Held source replaced by this cut.</param>
        /// <param name="capacity">Number of outputs the group will receive.</param>
        /// <param name="throwAsShuriken">True to throw one piece per press.</param>
        /// <returns>Inactive group ready to receive the new pieces.</returns>
        internal static SliceCarryGroup Create(ObjectGrab source, int capacity, bool throwAsShuriken)
        {
            GameObject root = new GameObject("Slice Outputs · " + source.name);
            root.SetActive(false);
            SceneManager.MoveGameObjectToScene(root, source.gameObject.scene);
            root.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            SliceCarryGroup group = root.AddComponent<SliceCarryGroup>();
            group.parts = new SliceCarryPart[capacity];
            group.throwAsShuriken = throwAsShuriken && capacity > 1;
            group.body = root.AddComponent<Rigidbody>();
            root.AddComponent<ObjectItem>();
            group.grab = root.AddComponent<ObjectGrab>();
            // Copy settings onto new cards. The source keeps its own state until the transfer.
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(source.Settings), group.grab.Settings);
            group.grab.Settings.Instant = true;
            group.grab.Settings.PickupSound = false;
            group.grab.BindAction(source.Action);
            CopyRelease(source.GetComponent<ObjectDrop>(), root);
            CopyRelease(source.GetComponent<ObjectThrow>(), root);
            return group;
        }

        /// <summary>Adds a release card to the group with the same physics and button as the source.</summary>
        /// <param name="source">Optional release action set on the replaced item.</param>
        /// <param name="root">Inactive carry group that receives the new card.</param>
        private static void CopyRelease(ObjectRelease source, GameObject root)
        {
            if (source == null || !source.enabled)
                return;
            ObjectRelease target = source is ObjectThrow ? root.AddComponent<ObjectThrow>() : root.AddComponent<ObjectDrop>();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(source.PhysicsSettings), target.PhysicsSettings);
            target.BindAction(source.Action);
            if (source is ObjectThrow original && target is ObjectThrow throwing)
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(original.Trajectory), throwing.Trajectory);
        }

        /// <summary>Suspends the new slice and includes its mass in the group.</summary>
        /// <param name="created">New piece with a Rigidbody under this inactive group.</param>
        internal void Add(GameObject created)
        {
            parts[count] = new SliceCarryPart(created);
            body.mass = count == 0 ? parts[count].Body.mass : body.mass + parts[count].Body.mass;
            count++;
        }

        /// <summary>Activates the group, arranges its pieces and takes the source's carry slot.</summary>
        /// <param name="source">Still-held source about to be consumed.</param>
        internal void Take(ObjectGrab source)
        {
            // Enable the collider copies only after all piece bodies and interactions are suspended.
            gameObject.SetActive(true);
            SliceCarryLayout.Arrange(parts, count);
            if (throwAsShuriken)
                carryCenter = transform.InverseTransformPoint(SliceCarryLayout.Center(parts, count));
            if (!HoverObserver.ReplaceHeld(source, grab))
            {
                ReleaseMembers(null);
                return;
            }
            // Pass on pickup history so pieces can play impact sounds after release.
            for (int index = 0; index < count; index++)
                parts[index].RecordCarryTransfer();
        }

        #endregion

        #region Release

        /// <summary>Checks whether Grab can accept a suspended body as one of this group's pieces.</summary>
        /// <param name="candidate">Child body found during Grab validation.</param>
        /// <returns>True if the body is in this group's piece list.</returns>
        internal bool Owns(Rigidbody candidate)
        {
            for (int index = 0; index < count; index++)
                if (parts[index].Body == candidate)
                    return true;
            return false;
        }

        /// <summary>Releases the front piece and centres the rest in the hand.</summary>
        /// <param name="direction">World-space launch direction.</param>
        /// <param name="profile">Physics settings from the Throw card.</param>
        /// <param name="piece">Released Rigidbody ready for the launch.</param>
        /// <returns>True if one piece was released for an individual throw.</returns>
        internal bool TryReleasePiece(Vector3 direction, ReleaseSettings profile, out Rigidbody piece)
        {
            piece = null;
            if (!throwAsShuriken || released || count == 0)
                return false;

            // Pick the piece farthest along the launch direction. Keep list order on a tie.
            int front = 0;
            float distance = Vector3.Dot(parts[0].Body.transform.position, direction);
            for (int index = 1; index < count; index++)
            {
                float candidate = Vector3.Dot(parts[index].Body.transform.position, direction);
                if (candidate <= distance)
                    continue;
                distance = candidate;
                front = index;
            }

            // Remove the slice from the list before restoring its components.
            SliceCarryPart part = parts[front];
            piece = part.Body;
            count--;
            System.Array.Copy(parts, front + 1, parts, front, count - front);
            parts[count] = null;
            if (count > 0)
                body.mass -= piece.mass;
            part.Release(Vector3.zero, Vector3.zero, piece.position, profile);

            // Rebuild the remaining shapes after moving them to the group's original centre.
            if (count == 0)
                ReleaseMembers(null);
            else if (!released)
            {
                part.RemoveMirror();
                Vector3 offset = transform.TransformPoint(carryCenter) - SliceCarryLayout.Center(parts, count);
                for (int index = 0; index < count; index++)
                    parts[index].Move(offset);
                grab.RefreshCarryGeometry();
            }

            // Let the launched slice clear the hand and the pieces moved into its path.
            Physics.SyncTransforms();
            if (!released)
                ShotBurstCollisions.IgnoreBriefly(part.Colliders, grab.Colliders);
            if (HoverObserver.ActivePlayer is Transform player)
                ShotBurstCollisions.IgnoreBriefly(part.Colliders, player.GetComponentsInChildren<Collider>());
            return true;
        }

        /// <summary>Releases all remaining pieces and removes their temporary group.</summary>
        /// <param name="profile">Drop or Throw settings, or null when carry is cancelled.</param>
        internal void ReleaseMembers(ReleaseSettings profile)
        {
            if (released)
                return;
            released = true;
            // Record motion and centre of mass before any piece leaves.
            Vector3 velocity = body != null ? body.linearVelocity : Vector3.zero;
            Vector3 spin = body != null ? body.angularVelocity : Vector3.zero;
            Vector3 centre = body != null ? body.worldCenterOfMass : transform.position;
            // Detach the real pieces before destroying their temporary parent.
            for (int index = 0; index < count; index++)
                parts[index].Release(velocity, spin, centre, profile);
            count = 0;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        /// <summary>Releases the pieces if the group is disabled while held.</summary>
        private void OnDisable()
        {
            ReleaseMembers(null);
        }

        #endregion

        #endregion
    }
}
