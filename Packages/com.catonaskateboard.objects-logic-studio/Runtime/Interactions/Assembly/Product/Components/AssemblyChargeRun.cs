using System.Collections.Generic;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;
using UnityEngine.InputSystem;
using Guid = System.Guid;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Tracks an assembly hold and keeps other actions from reusing that press until it is released.</summary>
    internal sealed class AssemblyChargeRun
    {
        #region State

        private readonly List<(AssemblyDismantleTarget Target, InteractionButton Button)> dismantleButtons
            = new List<(AssemblyDismantleTarget, InteractionButton)>();
        private readonly List<ObjectGrab> ingredients = new List<ObjectGrab>();
        private readonly List<Collider> previewSurfaces = new List<Collider>();
        private readonly HashSet<Collider> ownedSurfaces = new HashSet<Collider>();
        private AssemblyPickup active;
        private AssemblyDismantleTarget dismantle;
        private AssemblyDismantleTarget pendingImpact;
        private Camera impactView;
        private AssemblyChargeHud hud;
        private Guid blockedAction;
        private ulong ingredientRevision;
        private float elapsed;
        private int releaseFrame = -1;

        #endregion

        #region Properties

        /// <summary>Button reserved by the hold through its final release.</summary>
        internal InteractionButton BlockedButton { get; private set; }

        #endregion

        #region Methods

        #region Charging

        /// <summary>Finds dismantle buttons for finished products and stations that allow unfinished stacks.</summary>
        /// <param name="input">Current player's input router.</param>
        internal void BindDismantle(InteractionInputRouter input)
        {
            dismantleButtons.Clear();
            foreach (AssemblyPickup pickup in AssemblyPickup.Registered)
                if (pickup.Owner != null)
                    BindDismantle(input, pickup.Owner, pickup.Owner.Settings);
            foreach (ObjectAssemblyStation station in AssemblyInteractionRegistry.Stations)
                if (station != null && station.Template is ObjectAssemblyProduct template && template.Settings.Dismantle.AllowUnfinished)
                    BindDismantle(input, station, template.Settings);
        }

        /// <summary>Adds the recipe to the dismantle targets if its button exists in the player's actions.</summary>
        /// <param name="input">Current player's input router.</param>
        /// <param name="owner">Possible target of the dismantle command.</param>
        /// <param name="recipe">Settings supplying the action and aim rules.</param>
        private void BindDismantle(InteractionInputRouter input, ObjectInteraction owner, AssemblyProductSettings recipe)
        {
            if (recipe.Dismantle.Action is InputActionReference action && action != null
                && input.Bind(action) is InteractionButton button)
                dismantleButtons.Add((new AssemblyDismantleTarget(owner, recipe), button));
        }

        /// <summary>Starts the hold when pickup targeting chooses a ready recipe that needs charging.</summary>
        /// <param name="pickup">Recipe selected by reach, targeting and input priority.</param>
        /// <param name="button">Private player action currently held.</param>
        /// <param name="observer">Observer supplying the configured shared HUD.</param>
        /// <returns>True if the recipe started charging and reserved the button.</returns>
        internal bool Begin(AssemblyPickup pickup, InteractionButton button, HoverObserver observer)
        {
            // Require a held press and leave an existing hold or strike in control.
            if (active != null || dismantle.Owner != null || pendingImpact.Owner != null || !pickup.Waiting || button == null || !button.Held)
                return false;
            AssemblyChargeSettings settings = pickup.Owner.Settings.Charge;
            if (settings.ShowHud && (observer.AssemblyHud == null || !observer.AssemblyHud.Ready))
            {
                Debug.LogWarning("Create a valid Scene HUD in the gameplay scene before using prolonged assembly.", observer);
                return false;
            }
            active = pickup;
            Capture(button, pickup.Owner.IngredientRevision);
            hud = settings.ShowHud ? observer.AssemblyHud : null;
            if (hud != null)
                hud.Show(settings, observer.View);
            return true;
        }

        /// <summary>Updates the active assembly or dismantle hold before other interactions use the press.</summary>
        /// <param name="observer">Current player, carry slot and view.</param>
        /// <param name="targeting">Shared checks for reach and line of sight.</param>
        /// <param name="input">Player's current action bindings.</param>
        /// <param name="carried">Receives a product grabbed by the completion policy.</param>
        /// <returns>True when an assembly or camera impact owns this pass.</returns>
        internal bool Tick(HoverObserver observer, InteractionTargeting targeting, InteractionInputRouter input, out ObjectGrab carried)
        {
            carried = null;
            if (!ReferenceEquals(pendingImpact.Owner, null))
                return KeepImpact(observer);
            RefreshButton(input);
            if (active == null && dismantle.Owner == null)
                return TryDismantle(observer, targeting, input);
            // Drop the hold if gameplay pauses or its action or HUD is lost.
            if (!input.Usable || Time.timeScale <= 0f || BlockedButton == null || !BlockedButton.Enabled
                || hud != null && !hud.Ready)
            {
                Cancel();
                return false;
            }
            Physics.SyncTransforms();
            if (dismantle.Owner != null)
            {
                // Dismantle only the stack that was under aim when the hold began.
                if (!BlockedButton.Held || dismantle.Revision != ingredientRevision || !Aim(dismantle, observer, targeting, out _))
                    Cancel();
                else if ((elapsed += Time.deltaTime) >= dismantle.Settings.Duration)
                    return FinishDismantle(observer);
                return false;
            }
            if (!active.Eligible(observer, targeting, out _) || active.Owner.IngredientRevision != ingredientRevision)
            {
                Cancel();
                return false;
            }
            AssemblyChargeSettings settings = active.Owner.Settings.Charge;
            if (BlockedButton.Held)
            {
                elapsed = Mathf.Min(settings.Duration, elapsed + Time.deltaTime);
                if (hud != null)
                    hud.SetProgress(elapsed / settings.Duration);
                if (elapsed < settings.Duration || settings.CompleteOnRelease)
                    return false;
            }
            else if (elapsed < settings.Duration)
            {
                Cancel();
                return false;
            }
            // Pick up the result only when Grab shares this action or physical press.
            AssemblyPickup completed = active;
            bool grab = settings.GrabOnComplete && completed.Grab != null
                && BlockedButton.SharesPress(input.Find(completed.Grab.Action));
            Cancel();
            return completed.Execute(observer, out carried, grab);
        }

        #endregion

        #region Dismantling

        /// <summary>Selects the closest aimed composition when a dismantle press arrives.</summary>
        /// <param name="observer">Player supplying aim and an empty carry slot.</param>
        /// <param name="targeting">Shared reach and obstruction queries.</param>
        /// <param name="input">Private input bindings.</param>
        /// <returns>True when dismantling began or completed.</returns>
        private bool TryDismantle(HoverObserver observer, InteractionTargeting targeting, InteractionInputRouter input)
        {
            if (BlockedButton != null || !input.Usable || Time.timeScale <= 0f || InteractionProjectileInput.Active)
                return false;
            AssemblyDismantleTarget selected = default;
            InteractionButton selectedButton = null;
            float distance = float.PositiveInfinity;
            // Test aim only for targets whose dismantle button was pressed.
            foreach ((AssemblyDismantleTarget target, InteractionButton button) in dismantleButtons)
            {
                if (!button.Enabled || (target.Settings.Hold ? !button.Held || !button.Pressed && !button.Pending : !button.Pending)
                    || !Aim(target, observer, targeting, out float score) || score >= distance)
                    continue;
                selected = target;
                selectedButton = button;
                distance = score;
            }
            if (selected.Owner == null)
                return false;

            // Reserve the press through release even if the hold is canceled.
            dismantle = selected;
            Capture(selectedButton, selected.Revision);
            return !selected.Settings.Hold && FinishDismantle(observer);
        }

        /// <summary>Checks aim against a finished product or unfinished station stack.</summary>
        /// <param name="target">Station preview or committed product.</param>
        /// <param name="observer">Player supplying the aim ray.</param>
        /// <param name="targeting">Shared reach and sight checks.</param>
        /// <param name="score">Receives the distance used for arbitration.</param>
        /// <returns>True when this target can be dismantled from the player's aim.</returns>
        private bool Aim(AssemblyDismantleTarget target, HoverObserver observer, InteractionTargeting targeting, out float score)
        {
            bool aimed = target.Aim(observer, targeting, ingredients, previewSurfaces, ownedSurfaces, out score);
            ingredients.Clear();
            previewSurfaces.Clear();
            ownedSurfaces.Clear();
            return aimed;
        }

        /// <summary>Starts the optional camera strike or dismantles the recipe immediately.</summary>
        /// <param name="observer">Player whose camera aimed at the dish.</param>
        /// <returns>True when the strike began or the recipe was dismantled immediately.</returns>
        private bool FinishDismantle(HoverObserver observer)
        {
            AssemblyDismantleTarget target = dismantle;
            Cancel();
            if (!target.Available || target.Revision != ingredientRevision)
                return false;

            // Dismantle immediately when the current camera cannot play the strike.
            AssemblyDismantleSettings settings = target.Settings;
            Camera view = observer.View;
            if (!settings.CameraImpact || observer.Player == null
                || observer.Player.GetComponentInChildren<PlayerCameraRig>() is not PlayerCameraRig rig || !rig.Drives(view))
                return target.Dismantle(ingredients, ingredientRevision, false);
            // Reserve finished products. An unfinished stack stays editable and a change cancels the strike.
            if (target.Owner is ObjectAssemblyProduct product && !product.Item.Acquire(product, InteractionChannels.Assembly))
                return false;

            pendingImpact = target;
            impactView = view;
            if (PlayerCameraImpact.Play(view, target.Center, settings.CameraDuration,
                settings.CameraArcHeight, settings.CameraClearance, ResolveImpact))
                return true;
            ResolveImpact(false);
            return target.Dismantle(ingredients, ingredientRevision, false);
        }

        /// <summary>Keeps the pending strike while the camera and original composition are still valid.</summary>
        /// <param name="observer">Current player and camera context.</param>
        /// <returns>True while the camera owns the interaction pass.</returns>
        private bool KeepImpact(HoverObserver observer)
        {
            if (pendingImpact.Owner != null && pendingImpact.Revision == ingredientRevision
                && (pendingImpact.Owner is ObjectAssemblyProduct product ? product.Item.IsOwnedBy(product) : pendingImpact.Available)
                && impactView != null && impactView.isActiveAndEnabled && observer.View == impactView)
                return true;

            // A lost camera or changed recipe cancels the strike and releases the dish.
            StopImpact();
            return false;
        }

        /// <summary>Releases the dish and scatters it if the camera reached the strike pose.</summary>
        /// <param name="struck">Whether the camera actually reached the bottom pose.</param>
        private void ResolveImpact(bool struck)
        {
            AssemblyDismantleTarget target = pendingImpact;
            pendingImpact = default;
            impactView = null;
            if (target.Owner == null)
                return;

            // A finished product must still belong to this operation when the strike lands.
            if (target.Owner is ObjectAssemblyProduct product)
            {
                struck &= product.Item.IsOwnedBy(product);
                product.Item.Release(product);
            }
            if (struck)
                target.Dismantle(ingredients, ingredientRevision, true);
        }

        /// <summary>Cancels this pending strike and releases any remaining dish reservation.</summary>
        private void StopImpact()
        {
            PlayerCameraImpact.Stop(impactView);
            if (!ReferenceEquals(pendingImpact.Owner, null))
                ResolveImpact(false);
        }

        #endregion

        #region Lifetime

        /// <summary>Captures the input and ingredient revision for either command.</summary>
        /// <param name="button">Private runtime button owning this attempt.</param>
        /// <param name="revision">Composition at the time the command started.</param>
        private void Capture(InteractionButton button, ulong revision)
        {
            ingredientRevision = revision;
            BlockedButton = button;
            blockedAction = button.Id;
            releaseFrame = -1;
            elapsed = 0f;
        }

        /// <summary>Keeps the button reserved through the release frame, even after the dish is picked up.</summary>
        /// <param name="input">Router resolving the same action after unrelated registry changes.</param>
        private void RefreshButton(InteractionInputRouter input)
        {
            // Find the action again by ID in case the observer rebuilt its bindings during the hold.
            if (blockedAction == Guid.Empty)
                return;
            BlockedButton = input.Find(blockedAction);
            if (BlockedButton == null || !BlockedButton.Enabled)
            {
                Reset();
                return;
            }
            if (active != null || dismantle.Owner != null || BlockedButton.Held)
                return;
            if (releaseFrame < 0)
                releaseFrame = Time.frameCount;
            else if (Time.frameCount > releaseFrame)
            {
                BlockedButton = null;
                blockedAction = Guid.Empty;
            }
        }

        /// <summary>Ends the hold and hides its progress while keeping the press reserved.</summary>
        private void Cancel()
        {
            if (hud != null)
                hud.Hide();
            hud = null;
            active = null;
            dismantle = default;
            elapsed = 0f;
        }

        /// <summary>Releases all charging and input ownership when the observer is disabled or replaced.</summary>
        internal void Reset()
        {
            StopImpact();
            Cancel();
            BlockedButton = null;
            blockedAction = Guid.Empty;
            releaseFrame = -1;
        }

        #endregion

        #endregion
    }
}
