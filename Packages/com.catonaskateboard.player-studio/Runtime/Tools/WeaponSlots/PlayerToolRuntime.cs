using System;
using System.Collections.Generic;
using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Runs one player's tool actions, magazine, aim, and shot playback.</summary>
    internal sealed class PlayerToolRuntime : IDisposable
    {
        #region State

        private readonly PlayerTool tool;
        private readonly PlayerToolActionRun action;
        private readonly PlayerToolAim aim;
        private readonly PlayerToolPhysics physics;
        private readonly PlayerCameraRig camera;
        private readonly Transform root;
        private readonly PlayerToolMagazine magazine;
        private readonly PlayerToolCursorTravel cursorTravel;
        private PlayerToolProjectiles projectiles;
        private PlayerToolWeaponEffects effects;
        private PlayerTools owner;
        private float nextUse;
        private float nextShot;
        private int remainingShots;
        private bool autoReloadPending;
        private bool preparingShot;
        private bool alignmentReady;

        #endregion

        #region Properties

        /// <summary>Whether the current burst has a shot left to fire.</summary>
        private bool PendingShot => remainingShots > 0;
        /// <summary>Rounds available in this player's magazine, or minus one for unlimited use.</summary>
        internal int Ammunition => magazine.Remaining;
        /// <summary>Whether use, firing, or reload is still in progress.</summary>
        internal bool IsBusy => action.IsBusy || PendingShot || autoReloadPending;
        /// <summary>Whether the reload combo is playing.</summary>
        internal bool IsReloading => action.IsReloading;
        /// <summary>Whether another use is available under cooldown and pool limits.</summary>
        internal bool CanUse => !IsBusy && magazine.CanFire && Time.time >= nextUse && (projectiles == null || projectiles.CanFire);
        /// <summary>Whether the tool is idle and can start a reload.</summary>
        internal bool CanReload => !IsBusy && tool.ReloadEnabled && (!magazine.Limited || magazine.NeedsReload);

        #endregion

        #region Methods

        #region Binding

        /// <summary>Finds animation, muzzle, and aim targets before preparing the tool's effects.</summary>
        /// <param name="identity">Tool identity and behavior.</param>
        /// <param name="root">Tools hierarchy root.</param>
        /// <param name="player">Player root used to exclude self collisions.</param>
        /// <param name="camera">Existing camera rig used by optional auto aim.</param>
        internal PlayerToolRuntime(PlayerTool identity, Transform root, Transform player, PlayerCameraRig camera)
        {
            tool = identity;
            this.root = root;
            this.camera = camera;
            magazine = new PlayerToolMagazine(identity);
            action = new PlayerToolActionRun(identity, root);
            if (!identity.IsWeapon)
                return;
            physics = new PlayerToolPhysics(player, identity.Weapon.Capacity);
            aim = new PlayerToolAim(identity.Weapon, root, camera, physics);
            if (identity.Weapon.Mode == PlayerToolWeaponMode.CursorInteraction && identity.Weapon.DelayCursorImpact)
                cursorTravel = new PlayerToolCursorTravel();
        }

        /// <summary>Checks that every enabled clip, muzzle, and aim target can be bound.</summary>
        /// <param name="moved">Unique transforms restored when the module stops.</param>
        /// <param name="player">Protected player root.</param>
        /// <returns>True when all enabled bindings resolve.</returns>
        internal bool CollectTargets(HashSet<Transform> moved, Transform player)
        {
            // Cursor shots need a camera even when Auto Aim is off.
            return action.CollectTargets(moved, player) && (aim == null || aim.CollectTargets(moved, player))
                && (!tool.IsWeapon || (tool.Weapon.Mode != PlayerToolWeaponMode.CursorInteraction || camera != null && camera.View != null)
                    && (tool.Weapon.MuzzleEffect?.Prefab == null || PlayerHierarchy.Resolve(root, tool.Weapon.MuzzleEffect.Path) != null));
        }

        /// <summary>Creates shot effects and the projectile pool after the player setup passes validation.</summary>
        /// <param name="player">Player whose scene owns the pools.</param>
        internal void Prepare(Transform player)
        {
            if (tool.IsWeapon)
            {
                owner = player.GetComponent<PlayerTools>();
                effects = new PlayerToolWeaponEffects(tool.Weapon, root, player, physics, camera);
                if (tool.Weapon.Mode == PlayerToolWeaponMode.Projectile)
                    projectiles = new PlayerToolProjectiles(tool, player, physics, effects.Impacts, owner);
            }
        }

        /// <summary>Stops firing, restores poses, and releases this tool's effects.</summary>
        public void Dispose()
        {
            // Clear pending shots and reload before releasing their visual state.
            remainingShots = 0;
            autoReloadPending = preparingShot = alignmentReady = false;
            aim?.Restore();
            action.Stop();
            projectiles?.Dispose();
            cursorTravel?.Clear();
            effects?.Dispose();
        }

        #endregion

        #region Commands and Playback

        /// <summary>Starts the use clip and queues any burst for the next aim update.</summary>
        internal void Use()
        {
            // Mark automatic reload now for unlimited tools. Limited tools wait until empty.
            nextUse = Time.time + tool.UseInterval;
            remainingShots = tool.IsWeapon ? tool.Weapon.ShotsPerUse : 0;
            nextShot = Time.time;
            preparingShot = tool.IsWeapon && tool.Weapon.UsesShotAlignment;
            alignmentReady = false;
            autoReloadPending = tool.ReloadEnabled && tool.AutoReload && !magazine.Limited;
            action.Begin(false);
        }

        /// <summary>Starts a manual reload when the tool is ready for one.</summary>
        /// <returns>True when the combo started.</returns>
        internal bool Reload()
        {
            if (!CanReload)
                return false;
            BeginReload();
            return true;
        }

        /// <summary>Starts the reload clips and plays their start sound.</summary>
        private void BeginReload()
        {
            action.Begin(true);
            if (tool.IsWeapon && tool.Weapon.PlayReloadSound)
                StudioAudio.Play("sfx_reload", root);
            if (!action.IsReloading)
                magazine.Refill();
        }

        /// <summary>Removes the old aim offset before the next animation pose is applied.</summary>
        internal void RestoreAim()
        {
            aim?.Restore();
        }

        /// <summary>Resets arm aim when the tool is parked.</summary>
        internal void Park()
        {
            aim?.Reset();
        }

        /// <summary>Advances use or reload and starts automatic reload once the last shot fires.</summary>
        /// <param name="delta">Scaled frame duration.</param>
        internal void Advance(float delta)
        {
            // Hold the first use pose while the arm moves into shot alignment.
            if (preparingShot)
            {
                if (alignmentReady)
                {
                    preparingShot = false;
                    nextUse = Time.time + tool.UseInterval;
                }
                return;
            }
            bool reloading = action.IsReloading;
            action.Advance(delta);
            if (reloading && !action.IsReloading)
                magazine.Refill();
            // Wait for the burst to finish before reload can move the muzzle.
            if (!autoReloadPending || action.IsBusy || PendingShot)
                return;
            autoReloadPending = false;
            BeginReload();
        }

        /// <summary>Updates aim and fires from the final muzzle pose when the next shot is due.</summary>
        /// <param name="delta">Scaled frame duration.</param>
        internal void Present(float delta)
        {
            alignmentReady = aim == null || aim.Sample(delta, PendingShot && tool.Weapon.UsesShotAlignment ? projectiles : null);
            if (PendingShot && tool.Weapon.UsesShotAlignment && !alignmentReady)
                preparingShot = true;
            if (preparingShot)
                return;
            if (!PendingShot || Time.time < nextShot)
                return;
            // Fire at most once per frame so a slow frame does not release several shots together.
            if (aim != null && aim.TryGetShot(out Vector3 position, out Quaternion rotation))
            {
                if (projectiles != null && !projectiles.Fire(position, rotation))
                {
                    remainingShots = 0;
                    return;
                }
                // Use a round and play audio after the muzzle and pool accepted the shot.
                if (tool.Weapon.PlayShootSound)
                    StudioAudio.PlayAt("sfx_shoot", position);
                magazine.Spend();
                remainingShots = magazine.CanFire ? remainingShots - 1 : 0;
                nextShot = Time.time + tool.Weapon.ShotInterval;
                autoReloadPending |= tool.ReloadEnabled && tool.AutoReload && !magazine.CanFire;
                if (tool.Weapon.Mode == PlayerToolWeaponMode.CursorInteraction)
                    FireCursor(position, rotation);
                else
                    effects.Emit(position, rotation);
            }
            else
                remainingShots = 0;
            aim?.FinishShotAlignment();
        }

        /// <summary>Aims the muzzle burst with the cursor ray and records any hit it finds.</summary>
        /// <param name="position">Current world muzzle position.</param>
        /// <param name="rotation">Muzzle orientation available when the cursor ray is unavailable.</param>
        private void FireCursor(Vector3 position, Quaternion rotation)
        {
            RaycastHit contact = default;
            Camera view = camera != null && camera.isActiveAndEnabled ? camera.View : null;
            Vector3 direction = rotation * Vector3.forward;
            // Aim the burst at the hit point or maximum range.
            if (PlayerToolPointer.TryRay(view, out Ray ray))
            {
                Physics.SyncTransforms();
                float distance = Mathf.Min(tool.Weapon.Distance, view.farClipPlane - view.nearClipPlane);
                Vector3 endpoint = physics.CastPointer(ray, distance, tool.Weapon.Layers.value & view.cullingMask,
                    tool.Weapon.HitTriggers, out contact) ? contact.point : ray.GetPoint(distance);
                Vector3 travel = endpoint - position;
                // When a held object is behind the muzzle, use the camera ray to keep the burst facing forward.
                Vector3 shot = Vector3.Dot(travel, ray.direction) > 0.001f ? travel.normalized : ray.direction;
                rotation = Quaternion.FromToRotation(direction, shot) * rotation;
                direction = shot;
            }
            effects.Emit(position, rotation);
            if (contact.collider == null)
                return;
            PlayerToolHit hit = new PlayerToolHit(owner, tool, owner.UseActionId, true, contact, position, direction,
                tool.Weapon.Speed, true, tool.Weapon.IgnoreInteractionRange);
            // Keep the contact and its original tool, action, and layers for travel.
            int layers = tool.Weapon.Layers.value & view.cullingMask;
            if (cursorTravel != null && tool.Weapon.DelayCursorImpact)
                cursorTravel.Add(hit, layers, Mathf.Min(0.75f,
                    Vector3.Distance(position, contact.point) / tool.Weapon.Speed * tool.Weapon.CursorTravelMultiplier));
            else
                ResolveCursorImpact(hit, layers);
        }

        /// <summary>Delivers the recorded cursor hit if its collider still exists and is active.</summary>
        /// <param name="hit">Shot captured at the muzzle.</param>
        /// <param name="layers">Target layers visible at emission.</param>
        internal void ResolveCursorImpact(PlayerToolHit hit, int layers)
        {
            if (hit.Contact.collider is not Collider collider || collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy)
                return;
            if (tool.Weapon.ImpactOnCursorContact)
                EmitCursorImpact(hit);
            physics.DispatchImpact(tool.Weapon, hit, layers);
        }

        /// <summary>Plays the deferred impact effect when an interaction accepts the cursor hit.</summary>
        /// <param name="hit">Captured cursor shot confirmed by the interaction package.</param>
        internal void ConfirmCursorHit(PlayerToolHit hit)
        {
            // Contact mode already played the impact before looking for an interaction.
            if (!tool.Weapon.ImpactOnCursorContact)
                EmitCursorImpact(hit);
        }

        /// <summary>Plays a pooled effect at the recorded cursor hit.</summary>
        /// <param name="hit">Cursor shot with its recorded contact and travel direction.</param>
        private void EmitCursorImpact(PlayerToolHit hit)
        {
            effects?.Impacts.Emit(hit.Origin, hit.Contact.point, hit.Contact.normal, hit.Direction);
        }

        /// <summary>Expires visual bursts and resolves arriving cursor shots before new emissions.</summary>
        /// <param name="now">Scaled frame time.</param>
        internal void AdvanceEffects(double now)
        {
            effects?.Advance(now);
            cursorTravel?.Advance(now, this);
        }

        /// <summary>Advances projectile physics even while another tool is selected.</summary>
        /// <param name="delta">Scaled physics step.</param>
        internal void Simulate(float delta)
        {
            projectiles?.Advance(delta);
        }

        #endregion

        #endregion
    }
}
