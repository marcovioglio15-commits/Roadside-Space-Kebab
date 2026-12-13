using System.Collections.Generic;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Returns players to their starting pose for death volumes and day changes.</summary>
    internal static class PlayerSceneReturn
    {
        #region State

        private static readonly Dictionary<Transform, Pose> origins = new Dictionary<Transform, Pose>();
        private static readonly List<Transform> removed = new List<Transform>();
        private static readonly HashSet<GameObject> blockers = new HashSet<GameObject>();

        #endregion
        #region Methods
        #region Registration

        /// <summary>Clears saved poses on Play entry and registers the scene load callback once.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            origins.Clear();
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }

        /// <summary>Records loaded players before their first movement update.</summary>
        /// <param name="scene">Scene Unity just loaded.</param>
        /// <param name="mode">Whether Unity loaded the scene on its own or additively.</param>
        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            removed.Clear();
            // Collect dead keys first so the dictionary can be cleaned after enumeration.
            foreach (Transform root in origins.Keys)
                if (root == null)
                    removed.Add(root);
            foreach (Transform root in removed)
                origins.Remove(root);
            foreach (PlayerHost host in Object.FindObjectsByType<PlayerHost>())
                Capture(host.transform);
        }

        /// <summary>Saves the first pose seen for a player, including players spawned during Play.</summary>
        /// <param name="player">Root transform of the player to record.</param>
        internal static void Capture(Transform player)
        {
            if (player != null && !origins.ContainsKey(player))
                origins.Add(player, new Pose(player.position, player.rotation));
        }

        #endregion
        #region Return

        /// <summary>Checks whether a death-volume contact belongs to a recorded player.</summary>
        /// <param name="shape">Collider entering a death volume.</param>
        /// <param name="player">Root of the player hit by the volume.</param>
        /// <returns>True when the collider belongs to a recorded player.</returns>
        internal static bool TryPlayer(Collider shape, out Transform player)
        {
            foreach (Transform root in origins.Keys)
                if (root != null && shape.transform.IsChildOf(root))
                {
                    player = root;
                    return true;
                }
            player = null;
            return false;
        }

        /// <summary>Returns the observed player to its starting pose during a day change.</summary>
        internal static void ReturnActive()
        {
            if (HoverObserver.ActivePlayer != null)
                Return(HoverObserver.ActivePlayer);
        }

        /// <summary>Drops the carried item, clears space to respawn, and restarts the player at the saved pose.</summary>
        /// <param name="player">Recorded player to return.</param>
        internal static void Return(Transform player)
        {
            if (player == null || !origins.TryGetValue(player, out Pose origin))
                return;
            // Stop the current interaction before moving its player.
            HoverObserver.ReleasePlayer(player);
            CharacterController controller = player.GetComponent<CharacterController>();
            bool enabled = controller != null && controller.enabled;
            if (enabled)
                controller.enabled = false;
            ClearSpace(player, controller, origin);
            player.SetPositionAndRotation(origin.position, origin.rotation);
            if (player.TryGetComponent(out Rigidbody body) && !body.isKinematic)
                body.linearVelocity = body.angularVelocity = Vector3.zero;
            if (enabled)
                controller.enabled = true;
            // Reset the movement and camera state after teleporting.
            if (player.TryGetComponent(out PlayerCharacterControllerMotor motor) && motor.isActiveAndEnabled)
                motor.TryInitialize(out _);
            if (player.TryGetComponent(out PlayerCameraRig rig) && rig.isActiveAndEnabled)
                rig.TryInitialize(out _);
            Physics.SyncTransforms();
        }

        /// <summary>Removes loose objects that overlap the player's respawn space.</summary>
        /// <param name="player">Player to exclude from the overlap.</param>
        /// <param name="controller">Character capsule, or null to use a default size.</param>
        /// <param name="origin">Saved respawn pose.</param>
        private static void ClearSpace(Transform player, CharacterController controller, Pose origin)
        {
            Vector3 scale = player.lossyScale;
            float radius = controller != null ? controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) : 0.35f;
            float height = controller != null ? Mathf.Max(controller.height * Mathf.Abs(scale.y), radius * 2f) : 1.8f;
            Vector3 centre = origin.position + origin.rotation * (controller != null ? Vector3.Scale(controller.center, scale) : Vector3.up * 0.9f);
            Vector3 axis = origin.rotation * Vector3.up * (height * 0.5f - radius);
            blockers.Clear();
            // Check every overlap on respawn so a filled buffer cannot leave an object in the way.
            foreach (Collider shape in Physics.OverlapCapsule(centre - axis, centre + axis, radius * 0.98f, ~0, QueryTriggerInteraction.Ignore))
            {
                GameObject candidate = ObjectDespawn.Root(shape);
                if (shape.transform.IsChildOf(player) || player.IsChildOf(candidate.transform) || candidate.isStatic
                    || candidate.GetComponentInChildren<PlayerHost>() != null
                    || !candidate.TryGetComponent(out ObjectGrab _) && shape.attachedRigidbody == null)
                    continue;
                blockers.Add(candidate);
            }
            // Multiple colliders can point to the same object. Remove each root once.
            foreach (GameObject candidate in blockers)
                ObjectDespawn.Remove(candidate);
            blockers.Clear();
        }

        #endregion
        #endregion
    }
}
