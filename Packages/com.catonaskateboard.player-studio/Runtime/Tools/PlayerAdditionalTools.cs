using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Owns the independent arm and input binding used by the current carried weapon.</summary>
    internal sealed class PlayerAdditionalTools
    {
        #region Types

        /// <summary>Prepares one arm and its reusable fire animation at player startup.</summary>
        private sealed class Binding
        {
            internal readonly PlayerAdditionalTool Settings;
            internal readonly Transform Arm;
            internal readonly PlayerToolAnimationRun Animation;
            internal readonly Guid ActionId;
            internal readonly Quaternion Rotation;

            #region Methods

            /// <summary>Caches transforms and input identity shared by every pickup using this entry.</summary>
            /// <param name="settings">Additional weapon entry.</param>
            /// <param name="arm">Resolved arm transform.</param>
            internal Binding(PlayerAdditionalTool settings, Transform arm)
            {
                Settings = settings;
                Arm = arm;
                ActionId = settings.Fire.action.id;
                Rotation = Quaternion.Euler(settings.Rotation);
                Animation = new PlayerToolAnimationRun(settings.Tool.UseAnimation, arm);
            }

            #endregion
        }

        #endregion
        #region State

        private readonly Dictionary<PlayerTool, Binding> bindings = new Dictionary<PlayerTool, Binding>();
        private readonly PlayerInput input;
        private readonly PlayerCameraRig camera;
        private readonly PlayerToolPhysics physics;
        private Binding active;
        private IPlayerAdditionalWeapon weapon;
        private Transform objectRoot;
        private InputActionAsset actions;
        private InputAction action;
        private float animationTime;
        private bool animating;

        #endregion
        #region Properties

        /// <summary>Identity of the held weapon, if its arm and object still exist.</summary>
        internal PlayerTool Tool => active != null && active.Arm != null && objectRoot != null && weapon.IsEquipped
            ? active.Settings.Tool : null;

        /// <summary>Stable fire action for the currently equipped weapon.</summary>
        internal Guid ActionId => Tool != null ? active.ActionId : Guid.Empty;

        #endregion
        #region Methods
        #region Binding

        /// <summary>Caches additional arms and rejects bindings shared with main tools or the camera.</summary>
        /// <param name="entries">Configured additional weapons.</param>
        /// <param name="player">Player hierarchy owner.</param>
        /// <param name="input">Private player input source.</param>
        /// <param name="camera">Gameplay camera rig.</param>
        /// <param name="mainTargets">Transforms written by the main tool module.</param>
        internal PlayerAdditionalTools(PlayerAdditionalTool[] entries, Transform player, PlayerInput input, PlayerCameraRig camera,
            HashSet<Transform> mainTargets)
        {
            this.input = input;
            this.camera = camera;
            physics = new PlayerToolPhysics(player, 16);
            // Additional entries can share a separate arm because only one object is held at a time.
            foreach (PlayerAdditionalTool entry in entries)
            {
                Transform arm = PlayerHierarchy.Resolve(player, entry.ArmPath);
                if (arm == null || arm == player || camera != null && camera.View != null && camera.View.transform.IsChildOf(arm)
                    || OverlapsMainArm(arm, mainTargets))
                {
                    Debug.LogWarning("Choose an independent arm for additional tool " + entry.Tool.DisplayName + ".", player);
                    continue;
                }
                Binding binding = new Binding(entry, arm);
                if (!binding.Animation.CollectTargets(new HashSet<Transform>(), player))
                {
                    Debug.LogWarning("Resolve the additional tool's Use Animation paths below its arm.", entry.Tool);
                    continue;
                }
                bindings.Add(entry.Tool, binding);
            }
        }

        /// <summary>Checks whether another tool animates an ancestor or descendant of this arm.</summary>
        /// <param name="arm">Proposed independent arm.</param>
        /// <param name="targets">Main tool animation and model bindings.</param>
        /// <returns>True when both tool systems would write the same branch.</returns>
        private static bool OverlapsMainArm(Transform arm, HashSet<Transform> targets)
        {
            foreach (Transform target in targets)
                if (arm.IsChildOf(target) || target.IsChildOf(arm))
                    return true;
            return false;
        }

        /// <summary>Claims the configured arm for one carried object.</summary>
        /// <param name="tool">Additional tool identity selected on the object.</param>
        /// <param name="root">Carried object root.</param>
        /// <param name="source">Behavior supplying projectiles.</param>
        /// <returns>True when a configured arm accepted this object.</returns>
        internal bool Equip(PlayerTool tool, Transform root, IPlayerAdditionalWeapon source)
        {
            // Stale arms or a missing entry leave the object on its ordinary carry pose.
            if (Tool != null || tool == null || root == null || source == null
                || !bindings.TryGetValue(tool, out Binding next) || next.Arm == null)
                return false;
            Release();
            active = next;
            weapon = source;
            objectRoot = root;
            return true;
        }

        /// <summary>Stops input and restores the independent arm as soon as the object is released.</summary>
        internal void Release()
        {
            // Clear ownership first so callbacks cannot keep this weapon's input alive.
            IPlayerAdditionalWeapon previous = weapon;
            active?.Animation.Restore();
            active = null;
            weapon = null;
            objectRoot = null;
            action = null;
            actions = null;
            animating = false;
            previous?.Unequipped();
        }

        #endregion
        #region Input And Pose

        /// <summary>Samples the private action and plays the tool's use animation on a fresh shot.</summary>
        /// <param name="delta">Scaled interval since the last update.</param>
        internal void Update(float delta)
        {
            if (active == null)
                return;
            if (Tool == null)
            {
                Release();
                return;
            }
            if (input != null && input.actions != actions)
            {
                weapon.StopFire();
                actions = input.actions;
                action = actions != null ? actions.FindAction(active.ActionId) : null;
            }
            if (delta <= 0f || input == null || !input.inputIsActive || action == null || !action.enabled)
            {
                weapon.StopFire();
                return;
            }
            bool fired = weapon.UpdateFire(action);
            // Firing can trigger an interaction that releases the carried object.
            if (Tool == null)
                return;
            if (fired && active.Animation.Duration > 0f)
            {
                active.Animation.Restore();
                active.Animation.Begin();
                animationTime = 0f;
                animating = true;
            }
        }

        /// <summary>Samples the independent arm before Grab reads its pose.</summary>
        /// <param name="delta">Scaled interval for the animation.</param>
        internal void Present(float delta)
        {
            if (!animating)
                return;
            animationTime += delta;
            if (animationTime < active.Animation.Duration)
                active.Animation.Sample(animationTime);
            else
            {
                active.Animation.Restore();
                animating = false;
            }
        }

        /// <summary>Resolves the held object's pose in metres without parenting its Rigidbody.</summary>
        /// <param name="root">Object asking for its own pose.</param>
        /// <param name="pose">Receives the world pose.</param>
        /// <returns>True when the object owns the current arm.</returns>
        internal bool TryPose(Transform root, out Pose pose)
        {
            pose = default;
            if (root != objectRoot || Tool == null)
                return false;
            Transform arm = active.Arm;
            pose = new Pose(arm.position + arm.rotation * active.Settings.Position, arm.rotation * active.Rotation);
            return true;
        }

        /// <summary>Finds the cursor destination without targeting the shooter or the firing object.</summary>
        /// <param name="layers">Physical layers the projectile can hit.</param>
        /// <param name="point">Receives the hit point or the end of the cursor ray.</param>
        /// <param name="accepts">Optional contact filter for the equipped projectile.</param>
        /// <returns>True when this weapon uses cursor aiming.</returns>
        internal bool TryAim(LayerMask layers, out Vector3 point, Predicate<RaycastHit> accepts)
        {
            point = default;
            if (Tool == null || !active.Settings.AutoAim || camera == null)
                return false;
            Camera view = camera.View;
            if (view == null || !view.isActiveAndEnabled)
                return false;
            Ray ray = PlayerToolPointer.CenterRay(view);
            float distance = Mathf.Min(active.Settings.AimDistance, view.farClipPlane - view.nearClipPlane);
            point = physics.Cast(ray.origin, ray.direction, distance, 0f, layers.value & view.cullingMask, false, out RaycastHit hit, objectRoot, accepts)
                ? hit.point : ray.GetPoint(distance);
            return true;
        }

        /// <summary>Releases only the object that currently owns the arm.</summary>
        /// <param name="root">Object being dropped or disabled.</param>
        internal void Release(Transform root)
        {
            if (objectRoot == root)
                Release();
        }

        #endregion
        #endregion
    }
}

