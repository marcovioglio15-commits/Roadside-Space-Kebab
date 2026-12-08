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
            internal readonly PlayerWeaponRack Rack;

            #region Methods

            /// <summary>Caches transforms and input identity shared by every pickup using this entry.</summary>
            /// <param name="settings">Additional weapon entry.</param>
            /// <param name="arm">Resolved arm transform.</param>
            internal Binding(PlayerAdditionalTool settings, Transform arm)
            {
                Settings = settings;
                Rack = new PlayerWeaponRack(settings, arm);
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
        private IPlayerAdditionalWeapon weapon => active?.Rack.Weapon;
        private Transform objectRoot => active?.Rack.Root;
        private InputAction switchAction;
        private InputActionAsset actions;
        private InputAction action;
        private float animationTime;
        private bool animating;
        private int presentedFrame = -1;

        #endregion
        #region Properties

        /// <summary>Identity of the held weapon, if its arm and object still exist.</summary>
        internal PlayerTool Tool => active != null && active.Arm != null && objectRoot != null && weapon.IsEquipped
            ? active.Settings.Tool : null;

        /// <summary>Original object selected for secondary fire and release.</summary>
        internal Transform ActiveRoot => objectRoot;
        internal bool Rotating => active != null && active.Settings.WeaponRotation;

        /// <summary>Stable fire action for the selected weapon.</summary>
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
            // Only one additional tool entry owns the arm at a time.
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
                    binding.Rack.Dispose();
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
            if (tool == null || root == null || source == null || !bindings.TryGetValue(tool, out Binding next)
                || next.Arm == null || active != null && active != next || !next.Rack.HasSpace)
                return false;
            active = next;
            next.Rack.Add(root, source);
            return true;
        }

        /// <summary>Checks compatibility before a second Grab changes body ownership.</summary>
        /// <param name="tool">Candidate additional tool identity.</param>
        /// <returns>True for an available position on the occupied arm.</returns>
        internal bool CanAdd(PlayerTool tool) => active != null && active.Settings.Tool == tool && active.Rack.HasSpace;

        /// <summary>Clears carried objects while preserving the player's configured bindings.</summary>
        internal void Clear()
        {
            while (active != null && active.Rack.Count > 0)
                Release(objectRoot);
        }

        /// <summary>Releases all slots when the player module shuts down.</summary>
        internal void Release()
        {
            active?.Animation.Restore();
            active = null;
            foreach (Binding binding in bindings.Values)
                binding.Rack.Dispose();
            bindings.Clear();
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
                Release(objectRoot);
                return;
            }
            if (input != null && input.actions != actions)
            {
                weapon.StopFire();
                actions = input.actions;
                action = actions != null ? actions.FindAction(active.ActionId) : null;
                switchAction = actions != null && active.Settings.WeaponRotation
                    ? actions.FindAction(active.Settings.SwitchWeapon.action.id) : null;
            }
            if (delta <= 0f || input == null || !input.inputIsActive || action == null || !action.enabled)
            {
                weapon.StopFire();
                return;
            }
            int step = active.Rack.Count > 1 ? SwitchStep() : 0;
            if (step != 0)
            {
                active.Animation.Restore();
                animating = false;
                active.Rack.Switch(step);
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

        /// <summary>Reads one signed switch step from the bound action for this input update.</summary>
        /// <returns>One for next, minus one for previous, or zero without a new input.</returns>
        private int SwitchStep()
        {
            if (switchAction == null || !switchAction.enabled)
                return 0;
            if (switchAction.type == InputActionType.Button)
                return switchAction.WasPressedThisFrame() ? 1 : 0;
            // Scroll deltas reset to zero between input updates.
            if (!switchAction.WasPerformedThisFrame())
                return 0;
            float direction = switchAction.ReadValue<float>();
            return direction > 0f ? 1 : direction < 0f ? -1 : 0;
        }

        /// <summary>Samples the independent arm before Grab reads its pose.</summary>
        /// <param name="delta">Scaled interval for the animation.</param>
        internal void Present(float delta)
        {
            if (active == null || active.Arm == null)
                return;

            // Any slot can follow first. Advance the shared animation only once before solving the rack.
            if (presentedFrame != Time.frameCount)
            {
                presentedFrame = Time.frameCount;
                if (animating)
                    AdvanceAnimation(delta);
            }
            active.Rack.Present(active.Arm, active.Rotation, camera != null && camera.View != null
                ? camera.View.transform : active.Arm);
        }

        /// <summary>Samples or restores the current use animation before slot presentation.</summary>
        /// <param name="delta">Scaled interval since the last presentation.</param>
        private void AdvanceAnimation(float delta)
        {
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
            return active != null && active.Arm != null && active.Rack.TryPose(root, active.Arm, active.Rotation, out pose);
        }

        /// <summary>Gets the gameplay cursor ray for projectiles that query their own receiving geometry.</summary>
        /// <param name="ray">World cursor ray.</param>
        /// <param name="distance">Configured reach within the camera clip range.</param>
        /// <param name="layers">Layers visible to the gameplay camera.</param>
        /// <returns>True while cursor aiming is enabled.</returns>
        internal bool AimRay(out Ray ray, out float distance, out int layers)
        {
            ray = default;
            distance = 0f;
            layers = 0;
            if (Tool == null || !active.Settings.AutoAim || camera == null || camera.View == null || !camera.View.isActiveAndEnabled)
                return false;
            Camera view = camera.View;
            ray = PlayerToolPointer.CenterRay(view);
            distance = Mathf.Min(active.Settings.AimDistance, view.farClipPlane - view.nearClipPlane);
            layers = view.cullingMask;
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
            if (!AimRay(out Ray ray, out float distance, out int visibleLayers))
                return false;
            point = physics.Cast(ray.origin, ray.direction, distance, 0f, layers.value & visibleLayers, false, out RaycastHit hit, objectRoot, accepts)
                ? hit.point : ray.GetPoint(distance);
            return true;
        }

        /// <summary>Releases only the object that currently owns the arm.</summary>
        /// <param name="root">Object being dropped or disabled.</param>
        internal void Release(Transform root)
        {
            if (active == null)
                return;
            Binding previous = active;
            if (objectRoot == root)
            {
                active.Animation.Restore();
                animating = false;
            }
            previous.Rack.Remove(root);
            if (active != previous || previous.Rack.Count > 0)
                return;
            active = null;
            actions = null;
            action = switchAction = null;
        }

        #endregion
        #endregion
    }
}

