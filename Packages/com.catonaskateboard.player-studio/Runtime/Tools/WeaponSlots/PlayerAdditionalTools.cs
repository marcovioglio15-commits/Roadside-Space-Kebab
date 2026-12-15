using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Connects a held object to its additional tool arm, input, and carry pose.</summary>
    internal sealed class PlayerAdditionalTools
    {
        #region Types

        /// <summary>Holds the prepared arm, action, animation, and rack for one additional tool.</summary>
        private sealed class Binding
        {
            internal readonly PlayerAdditionalTool Settings;
            internal readonly Transform Arm;
            internal readonly PlayerToolAnimationRun Animation;
            internal readonly Guid ActionId;
            internal readonly Quaternion Rotation;
            internal readonly PlayerWeaponRack Rack;

            #region Methods

            /// <summary>Prepares the arm and fire action before any matching object is picked up.</summary>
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

        /// <summary>Tool asset for the carried object currently ready to fire.</summary>
        internal PlayerTool Tool => active != null && active.Arm != null && objectRoot != null && weapon.IsEquipped
            ? active.Settings.Tool : null;

        /// <summary>Carried root selected for secondary fire.</summary>
        internal Transform ActiveRoot => objectRoot;
        /// <summary>Whether the active tool supports cycling several held objects.</summary>
        internal bool Rotating => active != null && active.Settings.WeaponRotation;

        /// <summary>Fire action ID for interaction checks on the active carried tool.</summary>
        internal Guid ActionId => Tool != null ? active.ActionId : Guid.Empty;

        #endregion
        #region Methods
        #region Binding

        /// <summary>Prepares the additional arms that can move independently from the main tools and camera.</summary>
        /// <param name="entries">Configured additional weapons.</param>
        /// <param name="player">Player hierarchy owner.</param>
        /// <param name="input">PlayerInput that supplies the action instances.</param>
        /// <param name="camera">Gameplay camera rig.</param>
        /// <param name="mainTargets">Transforms written by the main tool module.</param>
        internal PlayerAdditionalTools(PlayerAdditionalTool[] entries, Transform player, PlayerInput input, PlayerCameraRig camera,
            HashSet<Transform> mainTargets)
        {
            this.input = input;
            this.camera = camera;
            physics = new PlayerToolPhysics(player, 16);
            // Skip arms that overlap the player, view, or main tool targets.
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

        /// <summary>Checks whether this arm shares a branch with any main tool motion.</summary>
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

        /// <summary>Adds a carried object to the rack for its matching additional tool.</summary>
        /// <param name="tool">Additional tool identity selected on the object.</param>
        /// <param name="root">Carried object root.</param>
        /// <param name="source">Object that supplies the firing behavior.</param>
        /// <returns>True when a configured arm accepted this object.</returns>
        internal bool Equip(PlayerTool tool, Transform root, IPlayerAdditionalWeapon source)
        {
            // The carried object can stay in its usual pose if no slot accepts it.
            if (tool == null || root == null || source == null || !bindings.TryGetValue(tool, out Binding next)
                || next.Arm == null || active != null && active != next || !next.Rack.HasSpace)
                return false;
            active = next;
            next.Rack.Add(root, source);
            return true;
        }

        /// <summary>Checks whether a second Grab can use this tool's active rack.</summary>
        /// <param name="tool">Candidate additional tool identity.</param>
        /// <returns>True for an available position on the occupied arm.</returns>
        internal bool CanAdd(PlayerTool tool) => active != null && active.Settings.Tool == tool && active.Rack.HasSpace;

        /// <summary>Releases all held entries and keeps the configured arms available.</summary>
        internal void Clear()
        {
            while (active != null && active.Rack.Count > 0)
                Release(objectRoot);
        }

        /// <summary>Stops all racks and releases their visuals when Player Tools shuts down.</summary>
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

        /// <summary>Reads switch and fire input and starts the use clip when a shot fires.</summary>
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
                // Resolve action IDs again when PlayerInput changes its asset.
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
            // Recheck the tool because firing can cause an interaction to release it.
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

        /// <summary>Reads the next or previous switch request from this frame's input.</summary>
        /// <returns>One for next, minus one for previous, or zero without a new input.</returns>
        private int SwitchStep()
        {
            if (switchAction == null || !switchAction.enabled)
                return 0;
            if (switchAction.type == InputActionType.Button)
                return switchAction.WasPressedThisFrame() ? 1 : 0;
            // Read a scroll axis only when the input system performed it this frame.
            if (!switchAction.WasPerformedThisFrame())
                return 0;
            float direction = switchAction.ReadValue<float>();
            return direction > 0f ? 1 : direction < 0f ? -1 : 0;
        }

        /// <summary>Updates the additional arm and rack before carried objects read their poses.</summary>
        /// <param name="delta">Scaled interval for the animation.</param>
        internal void Present(float delta)
        {
            if (active == null || active.Arm == null)
                return;

            // Several slots may ask for poses in one frame. Advance the shared animation once.
            if (presentedFrame != Time.frameCount)
            {
                presentedFrame = Time.frameCount;
                if (animating)
                    AdvanceAnimation(delta);
            }
            active.Rack.Present(active.Arm, active.Rotation, camera != null && camera.View != null
                ? camera.View.transform : active.Arm);
        }

        /// <summary>Advances the use clip or restores the arm once it finishes.</summary>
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

        /// <summary>Gets the carry pose for an object on the rack.</summary>
        /// <param name="root">Object asking for its own pose.</param>
        /// <param name="pose">Receives the world pose.</param>
        /// <returns>True when the object has a slot on the active rack.</returns>
        internal bool TryPose(Transform root, out Pose pose)
        {
            pose = default;
            return active != null && active.Arm != null && active.Rack.TryPose(root, active.Arm, active.Rotation, out pose);
        }

        /// <summary>Gets the centered aim ray for a carried tool that checks its own target.</summary>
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

        /// <summary>Finds the aim hit or the point at maximum range for the selected carried tool.</summary>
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

        /// <summary>Removes one carried object and disconnects input when its last slot empties.</summary>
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

