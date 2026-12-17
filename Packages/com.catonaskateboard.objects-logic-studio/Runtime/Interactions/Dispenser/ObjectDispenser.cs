using System.Collections.Generic;
using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;
using UnityEngine.SceneManagement;
using Guid = System.Guid;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Dispenses prefabs or stored items and supplies portions to held containers.</summary>
    [AddComponentMenu("Objects Logic Studio/Object Dispenser")]
    public sealed class ObjectDispenser : ObjectInventoryInteraction
    {
        #region Serialized Fields

        [Header("Dispenser")]
        [Tooltip("Choose the stock source and how items leave the dispenser.")]
        [SerializeField]
        private DispenserSettings settings = new DispenserSettings();

        #endregion

        #region State

        private int dispensed;
        private int withdrawals;
        private int soundFrame = -1;
        private bool transferring;
        private ObjectContainer scoopOwner;
        private ObjectItem scoopOutput;
        private bool scoopStored;
        private bool destructionPending;
        private ScoopDisplay display;
        private ContactScoopMotion batchMotion;
        private ScoopDisplayAnchor scoopAnchor;
        /// <summary>Raised when Scoop Only stock is empty and no scoop owns it.</summary>
        internal event System.Action<ObjectDispenser> ScoopEmptied;

        #endregion

        #region Properties

        /// <summary>Supply and placement configuration.</summary>
        public DispenserSettings Settings => settings;
        /// <summary>Whether a specific tool can use its own output mode.</summary>
        public bool HasSeparateToolOutput => settings.SeparateToolOutput && ToolRequirement != null
            && DispenserSettings.CanSeparateToolOutput(settings.Mode, ToolRequirement.Mode, ToolRequirement.Tool);
        /// <summary>Prefab portions used, or portions withdrawn from the Scoop Only display.</summary>
        public int DispensedCount => settings.ScoopOnly ? display?.WithdrawnCount ?? 0 : dispensed;
        /// <summary>Stock counter used by the appearance steps.</summary>
        internal int StepCount => settings.StepCounter == DispenseStepCounter.Remaining ? RemainingCount
            : settings.StoredSupply || settings.Unlimited ? withdrawals : Mathf.Max(0, settings.Stock - RemainingCount);
        /// <summary>Stored and unused prefab stock, or the displayed scoop stock. Minus one means unlimited prefab stock.</summary>
        public int RemainingCount => settings.ScoopOnly ? display?.Count ?? 0 : !settings.StoredSupply && settings.Unlimited ? -1
            : (settings.StoredSupply ? 0 : Mathf.Max(0, settings.Stock - dispensed))
                + (UsesStored && Container != null ? Container.StoredCount : 0);
        /// <summary>Whether to try the linked Container before creating a prefab output.</summary>
        private bool UsesStored => !settings.ScoopOnly && (settings.UseContainer || Container != null && Container.Settings.LimitToDispenserSpace && !Container.Settings.RefillDispenser);
        /// <summary>Interaction type used by the workspace and action router.</summary>
        public override SingleInteractionKind Kind => SingleInteractionKind.Dispenser;
        /// <summary>Whether the dispenser takes its own input. Scoop Only uses the held container's action.</summary>
        public override bool UsesInput => !settings.ScoopOnly;
        /// <summary>Range and aiming configuration.</summary>
        public override TransferTargetSettings Target => settings.Target;
        /// <summary>Aim targets on the dispenser and its displayed portions.</summary>
        internal Collider[] AimColliders => display?.Targets() ?? Colliders;
        /// <summary>Displayed portion colliders to skip when checking whether their dispenser is visible.</summary>
        internal ISet<Collider> FloatingColliders => display?.SupplyColliders;
        /// <summary>Supply origin in local space, taken from the loading contact when configured.</summary>
        internal Pose ScoopOrigin => settings.ScoopDisplay.Placement == ScoopMagnetMode.ContactMagnet ? scoopAnchor.LocalPose : new Pose(Vector3.zero, Quaternion.identity);
        /// <summary>Whether an empty Scoop Only display can give way to a new supply.</summary>
        internal bool CanYieldSupply => settings.ScoopOnly && !transferring && RemainingCount == 0;
        /// <summary>Whether a contact can load stock into this Scoop Only display.</summary>
        internal bool SupportsScoopLoading => settings.ScoopOnly && (settings.ScoopDisplay.RestockForNewContainer
            || settings.ScoopDisplay.Placement == ScoopMagnetMode.ContactMagnet);
        /// <summary>Whether the current display can reload its original portion prefab on contact.</summary>
        internal bool CanReloadScoopSupply => isActiveAndEnabled && !IsLocked && display != null
            && SupportsScoopLoading && CanYieldSupply;

        #endregion

        #region Methods

        #region Session

        /// <summary>Resets dispenser stock and reservations at Play Mode entry.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ResetSession()
        {
            // Start a new stock cycle even if Unity kept the existing scene objects.
            foreach (ObjectDispenser dispenser in FindObjectsByType<ObjectDispenser>(FindObjectsInactive.Include))
            {
                dispenser.batchMotion?.Stop();
                dispenser.display?.Stop();
                dispenser.display = null;
                dispenser.scoopAnchor = default;
                dispenser.dispensed = 0;
                dispenser.withdrawals = 0;
                dispenser.soundFrame = -1;
                dispenser.transferring = false;
                dispenser.scoopOwner = null;
                dispenser.scoopOutput = null;
                dispenser.scoopStored = false;
                dispenser.destructionPending = false;
            }
        }

        /// <summary>Starts Scoop Only displays that did not initialize before the scene loaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RestoreDisplays()
        {
            foreach (ObjectDispenser dispenser in FindObjectsByType<ObjectDispenser>())
                if (dispenser.isActiveAndEnabled && dispenser.settings.ScoopOnly && dispenser.display == null)
                    dispenser.RefreshDisplay();
        }

        #endregion

        #region Floating Supply

        /// <summary>Registers the interaction and starts its display if Scoop Only is active.</summary>
        protected override void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            base.OnEnable();
            RefreshDisplay();
        }

        /// <summary>Rebuilds displayed stock after mode or magnet settings change.</summary>
        internal void RefreshDisplay()
        {
            // Clear previous stock before starting a display with the applied settings.
            batchMotion?.Stop();
            display?.Stop();
            display = null;
            if (!settings.ScoopOnly)
                return;
            if (settings.ScoopDisplay.Placement == ScoopMagnetMode.ContactMagnet && scoopAnchor.Source == null)
                Debug.LogWarning("Contact Magnet supply needs a loading contact. Enable this dispenser through Modify By Contact.", this);
            else if (TryValidate(out string warning))
            {
                display = new ScoopDisplay(this, scoopAnchor);
                BeginBatchMotion();
            }
            else
                Debug.LogWarning(warning, this);
        }

        /// <summary>Loads a new stock pack into the existing display and restarts its movement.</summary>
        internal void ReloadScoopSupply()
        {
            // A loading pack uses the starting prefab. A scoop refill may use a different one.
            batchMotion?.Stop();
            display.Restock(initialSupply: true);
            BeginBatchMotion();
        }

        /// <summary>Starts the supply lift from this object's Modify By Contact settings when enabled.</summary>
        private void BeginBatchMotion()
        {
            if (display.Count > 0 && TryGetComponent(out ObjectContactModifier modifier) && modifier.isActiveAndEnabled
                && modifier.Settings.ScoopAnimation is { Motion: { Animate: true } } animation && animation.TryValidate(out _))
                (batchMotion ??= new ContactScoopMotion()).Begin(transform, display, animation);
        }

        /// <summary>Sets the slot used by a Contact Magnet display before loading its stock.</summary>
        /// <param name="anchor">Contact slot saved before the loading item was consumed.</param>
        internal void SetScoopAnchor(ScoopDisplayAnchor anchor)
        {
            if (settings.ScoopDisplay.Placement != ScoopMagnetMode.ContactMagnet)
                return;
            scoopAnchor = anchor;
            display?.SetAnchor(anchor);
        }

        /// <summary>Stops the display and releases its stock when the dispenser is disabled.</summary>
        protected override void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            batchMotion?.Stop();
            display?.Stop();
            display = null;
            NotifyScoopEmpty();
            base.OnDisable();
        }

        /// <summary>Notifies availability rules when the display is empty and idle.</summary>
        internal void NotifyScoopEmpty()
        {
            if (CanYieldSupply)
                ScoopEmptied?.Invoke(this);
        }

        /// <summary>Ignores collisions between the scooping container and displayed portions.</summary>
        /// <param name="pairs">Temporary collision exclusions for this scoop.</param>
        /// <param name="colliders">Colliders belonging to the scooping container.</param>
        internal void IgnoreScoopSupply(CarryCollisions pairs, Collider[] colliders)
        {
            display?.Ignore(pairs, colliders);
        }

        /// <summary>Advances the supply lift and moves the portions at the end of the frame.</summary>
        private void LateUpdate()
        {
            // Move the dispenser first so its stock uses this frame's magnet poses.
            batchMotion?.Tick(Time.deltaTime);
            display?.Tick();
        }

        #endregion

        #region Validation

        /// <summary>Checks the applied supply settings before this interaction binds to input.</summary>
        /// <param name="warning">Receives the first setting or component to fix.</param>
        /// <returns>True when the applied setup passes.</returns>
        protected override bool TryValidateSettings(out string warning)
        {
            return TryValidate(settings, out warning);
        }

        /// <summary>Checks supply settings and the Container or contact magnet links they use.</summary>
        /// <param name="configuration">Settings to check.</param>
        /// <param name="warning">Receives the first setting or component to fix.</param>
        /// <param name="requirement">Tool filter to check. Null uses the current filter.</param>
        /// <returns>True when the settings and their local dependencies pass.</returns>
        public bool TryValidate(DispenserSettings configuration, out string warning, InteractionToolRequirement requirement = null)
        {
            // Check the preset before resolving dependencies on this object.
            warning = "Dispenser settings are missing.";
            if (configuration == null || !configuration.TryValidate(out warning, requirement ?? ToolRequirement))
                return false;
            if (configuration.StoredSupply && GetComponent<ObjectContainer>() == null)
                warning = "Add Container to this same object before linking its stored items.";
            else if (configuration.ScoopOnly && configuration.ScoopDisplay.Placement == ScoopMagnetMode.ContactMagnet && !ScoopDisplayAnchor.HasSetup(this))
                warning = "Contact Magnet supply needs an enabled Modify By Contact with valid magnets on this object.";
            else if (!configuration.ScoopOnly && GetComponent<ObjectContainer>() is ObjectContainer refill && refill.Settings.RefillDispenser
                && (configuration.StoredSupply || configuration.Unlimited))
                warning = "A refill Container needs finite stock from a prefab.";
            else if (!configuration.ScoopOnly && configuration.Unlimited && GetComponent<ObjectContainer>() is ObjectContainer container
                && container.Settings.LimitToDispenserSpace)
                warning = "The linked Container needs finite dispenser stock to count free spaces.";
            else if (configuration.SupportsSteps && !InventoryFillStep.CanBind(configuration.FillSteps, Item, out warning))
                return false;
            return warning.Length == 0;
        }

        #endregion

        #region Supply

        /// <summary>Chooses the output mode for the accepted press or weapon hit.</summary>
        /// <param name="action">Action ID saved with the press or hit.</param>
        /// <returns>The output mode for this use.</returns>
        internal DispenseMode OutputMode(Guid action) => UsesSeparateOutput(action) ? settings.ToolMode : settings.Mode;

        /// <summary>Checks whether the request uses the required tool's own action.</summary>
        /// <param name="action">Action ID supplied by the input router.</param>
        /// <returns>True when the request uses the tool's separate output mode.</returns>
        internal bool UsesSeparateOutput(Guid action)
        {
            // A delayed hit retains the weapon and action that produced it.
            if (!HasSeparateToolOutput || action == Guid.Empty || Action == null || Action.action == null || Action.action.id == action)
                return false;
            return InteractionProjectileInput.Active
                ? InteractionProjectileInput.ActionId == action && InteractionProjectileInput.Tool == ToolRequirement.Tool
                : HoverObserver.ActiveTools is PlayerTools tools && tools.ActiveTool == ToolRequirement.Tool && tools.UseActionId == action;
        }

        /// <summary>Checks whether the whole refill fits in the missing prefab stock.</summary>
        /// <param name="units">Stock units supplied by the deposited item.</param>
        /// <returns>True when the dispenser is idle and has room for every unit.</returns>
        internal bool CanRefill(int units)
        {
            return !transferring && !settings.StoredSupply && !settings.Unlimited && units > 0 && units <= dispensed;
        }

        /// <summary>Restores stock and updates appearance after the Container consumes the refill item.</summary>
        /// <param name="units">Checked number of units to add back.</param>
        internal void Refill(int units)
        {
            dispensed -= units;
            RefreshFill();
        }

        /// <summary>Checks whether a transfer can start and has available stock.</summary>
        /// <returns>True when the dispenser can release or reserve a portion.</returns>
        internal bool CanTake()
        {
            // Use the display count for Scoop Only and check stored or prefab stock for other modes.
            return CanWithdraw() && (settings.ScoopOnly ? display is { Count: > 0 } : UsesStored && Container != null && Container.HasStoredItem()
                    || !settings.StoredSupply && (settings.Unlimited || dispensed < settings.Stock));
        }

        /// <summary>Checks To Hand stock against the actual supply and the player's carry slots.</summary>
        /// <param name="observer">Player receiving the output.</param>
        /// <returns>True when an item can be offered to the hand or the active weapon wheel.</returns>
        internal bool CanTakeToHand(HoverObserver observer)
        {
            if (observer == null || settings.ScoopOnly || !CanWithdraw())
                return false;
            ObjectGrab held = observer.HeldObject;
            if (UsesStored && Container != null && Container.HasStoredItem())
                return Container.FitsHand(held);
            // Prefab components are configured here. Grab checks runtime availability after instantiation.
            GameObject prefab = settings.Prefab;
            return !settings.StoredSupply && (settings.Unlimited || dispensed < settings.Stock)
                && prefab != null && (held == null || prefab.activeSelf
                && prefab.TryGetComponent(out ObjectTemporaryWeapon weapon) && weapon.enabled && held.HasWeaponSlot(weapon));
        }

        /// <summary>Checks availability before taking or restocking supply.</summary>
        /// <returns>True when the Transfer channel is available and the item is free.</returns>
        private bool CanWithdraw()
        {
            return !transferring && Available(InteractionChannels.Transfer) && !Item.IsReserved;
        }

        /// <summary>Checks whether the linked Container has a free dispenser space.</summary>
        /// <param name="stored">Items already stored in the Container.</param>
        /// <returns>True when finite stock leaves space for another deposit.</returns>
        internal bool HasStorageSpace(int stored)
        {
            // Stored supply starts with Stock spaces. Prefab stock frees one space per withdrawal.
            return !transferring && !settings.Unlimited && stored < (settings.UseContainer ? settings.Stock : dispensed);
        }

        /// <summary>Releases one or more items for a weapon hit in the same frame.</summary>
        /// <param name="observer">Player whose interaction reached this dispenser.</param>
        /// <param name="mode">World output mode resolved for the captured action.</param>
        /// <param name="tool">Tool that fired the shot, even if the player has switched tools.</param>
        /// <param name="velocity">Incoming shot velocity captured at contact.</param>
        /// <returns>True when at least one output succeeded.</returns>
        internal bool TryTakeShot(HoverObserver observer, DispenseMode mode, PlayerTool tool, Vector3 velocity)
        {
            // Only the required tool can use the configured batch and scatter.
            InteractionToolRequirement requirement = ToolRequirement;
            bool batch = requirement != null && DispenserSettings.UsesWeaponBatch(mode, requirement.Mode, requirement.Tool)
                && requirement.Tool == tool;
            int outputs = batch ? settings.OutputsPerShot : 1;
            bool scatter = batch && settings.ScatterShotOutputs;
            DispenserShotSpread spread = scatter ? new DispenserShotSpread(velocity, settings.ScatterDistanceMultiplier) : default;
            int taken = 0;
            // Stop the batch at the first failed withdrawal.
            while (taken < outputs && this != null && TryTake(observer, mode, out ObjectGrab output, spread, taken, outputs))
            {
                if (scatter && output != null)
                    ShotBurstCollisions.Add(output.Colliders);
                taken++;
            }
            return taken > 0;
        }

        /// <summary>Tries to dispense one item to the hand or an outlet.</summary>
        /// <param name="observer">Player receiving one object.</param>
        /// <param name="mode">Output selected by the actual input route.</param>
        /// <param name="grab">Receives the new or restored object.</param>
        /// <returns>True when one item was delivered.</returns>
        internal bool TryTake(HoverObserver observer, DispenseMode mode, out ObjectGrab grab) => TryTake(observer, mode, out grab, default, 0, 1);

        /// <summary>Takes one stored item or prefab portion, with optional launch spread.</summary>
        /// <param name="observer">Player receiving the output.</param>
        /// <param name="mode">Output mode selected by the actual request.</param>
        /// <param name="grab">Receives the new or restored object.</param>
        /// <param name="spread">Optional launch fan for this shot.</param>
        /// <param name="index">Slot of this output inside the fan.</param>
        /// <param name="count">Total slots requested for the shot.</param>
        /// <returns>True after the item is held or released into the scene.</returns>
        private bool TryTake(HoverObserver observer, DispenseMode mode, out ObjectGrab grab, DispenserShotSpread spread, int index, int count)
        {
            // Check carry capacity only for To Hand and block other requests while transferring.
            grab = null;
            if (mode == DispenseMode.ScoopOnly)
                return false;
            bool carry = mode == DispenseMode.ToHand;
            if (carry ? !CanTakeToHand(observer) : !CanTake())
                return false;
            transferring = true;
            try
            {
                Vector3 position = transform.position;
                Quaternion rotation = transform.rotation * Quaternion.Euler(settings.OutputRotation);
                if (!carry)
                {
                    // Pick an outlet for world output. To Hand starts at the dispenser root.
                    DispenserOutlet outlet = settings.Outlets[Random.Range(0, settings.Outlets.Length)];
                    position = transform.TransformPoint(outlet.Position);
                    rotation = transform.rotation * Quaternion.Euler(outlet.Rotation);
                }
                // Return an original when linked storage has one. Otherwise use allowed prefab stock.
                if (UsesStored && Container != null && Container.HasStoredItem())
                {
                    if (!Container.TryTake(observer, position, rotation, out grab, transform, settings.PickupDuration, carry))
                        return false;
                }
                else
                {
                    if (settings.UseContainer)
                        return false;
                    GameObject created = ObjectSpawnHistory.Create(settings.Prefab, position, rotation);
                    SceneManager.MoveGameObjectToScene(created, gameObject.scene);
                    ObjectGrab candidate = created.GetComponent<ObjectGrab>();
                    if (candidate == null || carry && (!candidate.Begin(observer, transform, settings.PickupDuration) || !candidate.IsHeld))
                    {
                        created.SetActive(false);
                        Destroy(created);
                        return false;
                    }
                    grab = candidate;
                    dispensed++;
                }
                // Apply the world launch before listeners receive the completion signals.
                if (!carry)
                {
                    spread.GetLaunch(transform.position, position, transform.forward, index, count, out Vector3 velocity, out Vector3 tumble);
                    ObjectSpawnPhysics.Protect(grab.gameObject, velocity, tumble);
                }
                CompleteWithdrawal();
                Signal(InteractionMoment.Started);
                Signal(InteractionMoment.Completed);
                return true;
            }
            finally
            {
                transferring = false;
                DestroyIfExhausted();
            }
        }

        #endregion

        #region Scoop

        /// <summary>Gets the world pose used to start the scoop animation.</summary>
        /// <param name="receiver">Container selecting or already reserving a portion.</param>
        /// <returns>The portion or contact pose in Contact Magnet, or the supply pivot in other modes.</returns>
        internal Pose ScoopPose(ObjectContainer receiver)
        {
            // Custom layouts use the supply pivot, including when several portions are visible.
            if (!settings.ScoopOnly || settings.ScoopDisplay.Placement != ScoopMagnetMode.ContactMagnet)
                return display?.SupplyPose ?? new Pose(transform.position, transform.rotation);
            ObjectItem portion = scoopOwner == receiver ? scoopOutput : display?.Find(receiver, false);
            // Use the chosen portion's current drift and offset when it is available.
            return portion != null ? new Pose(portion.transform.position, portion.transform.rotation)
                : new Pose(transform.TransformPoint(ScoopOrigin.position), transform.rotation * ScoopOrigin.rotation);
        }

        /// <summary>Checks whether the held container can target this supply.</summary>
        /// <param name="receiver">Held container whose accepted flags are checked.</param>
        /// <returns>True for a compatible portion or restock. Stored-only supply also accepts targeting when empty.</returns>
        internal bool MatchesScoop(ObjectContainer receiver)
        {
            // Live portions can change identity without leaving their magnets.
            if (settings.ScoopOnly)
                return display != null && (display.Find(receiver, false) != null || display.CanRestock(receiver));
            // Keep empty stored-only supply as a scoop target so the press does not become Drop.
            ObjectItem stored = UsesStored && Container != null ? Container.PeekStored() : null;
            CatOnASkateboard.StudioIdentity.ObjectIdentity identity = stored != null ? stored.Identity
                : settings.UseContainer ? null : settings.Prefab != null ? settings.Prefab.GetComponent<CatOnASkateboard.StudioIdentity.ObjectIdentity>() : null;
            return identity != null ? identity.Matches(receiver.Settings.AllowedFlags, receiver.Settings.Match) : settings.UseContainer;
        }

        /// <summary>Reserves the dispenser and, if needed, a portion for the scoop's fill step.</summary>
        /// <param name="receiver">Container owning the reservation.</param>
        /// <param name="output">Receives a displayed or stored item, or null for ordinary prefab stock.</param>
        /// <returns>True when the scoop owns the supply it needs.</returns>
        internal bool TryReserveScoop(ObjectContainer receiver, out ObjectItem output)
        {
            output = null;
            // Refill an empty display only after a compatible container reserves the dispenser.
            bool restock = settings.ScoopOnly && display != null && display.CanRestock(receiver);
            if (!(restock ? CanWithdraw() : CanTake())
                || !Item.Acquire(receiver, InteractionChannels.Transfer))
                return false;
            if (restock)
                display.Restock();
            // Reserve the first output before giving control to the scoop animation.
            output = settings.ScoopOnly ? display?.Find(receiver, true) : UsesStored && Container != null ? Container.PeekStored() : null;
            if (settings.ScoopOnly && output == null || output != null && !output.Acquire(receiver, settings.ScoopOnly ? InteractionChannels.Grab : InteractionChannels.None))
            {
                Item.Release(receiver);
                return false;
            }
            scoopOutput = output;
            scoopStored = output != null;
            scoopOwner = receiver;
            transferring = true;
            return true;
        }

        /// <summary>Fills the held container at the scoop keyframe if it still owns the reservation.</summary>
        /// <param name="receiver">Current reservation owner.</param>
        /// <param name="output">Displayed or stored item reserved first, or null for prefab stock.</param>
        /// <returns>Number of portions added to the container.</returns>
        internal int CommitScoop(ObjectContainer receiver, ObjectItem output)
        {
            // Recheck the dispenser and first item before consuming any stock.
            if (scoopOwner != receiver || !isActiveAndEnabled || IsLocked || !Item.IsOwnedBy(receiver)
                || output != scoopOutput || scoopStored && (output == null || !output.IsOwnedBy(receiver)))
                return 0;
            int limit = receiver.ScoopSpace;
            if (settings.ScoopOnly)
            {
                int count = display?.Take(output, receiver, Mathf.Min(limit, settings.ScoopDisplay.ScoopLimit)) ?? 0;
                if (count > 0)
                    PlayDispenseSound();
                return count;
            }

            // Consume stored outputs in stack order and stop at an incompatible item.
            int taken = 0;
            while (taken < limit && this != null && isActiveAndEnabled && !IsLocked)
            {
                ObjectItem next = taken == 0 ? output : UsesStored ? Container?.PeekStored() : null;
                if (next != null)
                {
                    if (Container == null || !next.Identity.Matches(receiver.Settings.AllowedFlags, receiver.Settings.Match)
                        || taken > 0 && next.IsReserved || !Container.ConsumeStored(next))
                        break;
                }
                else
                {
                    if (settings.StoredSupply || !settings.Unlimited && dispensed >= settings.Stock || !MatchesScoop(receiver))
                        break;
                    dispensed++;
                }
                receiver.RecordScoopPortion(next != null ? next.gameObject : settings.Prefab);
                taken++;
            }
            if (taken > 0)
                CompleteWithdrawal(taken);
            return taken;
        }

        /// <summary>Releases the dispenser and reserved item when the scoop ends.</summary>
        /// <param name="receiver">Container that owned the scoop.</param>
        internal void ReleaseScoop(ObjectContainer receiver)
        {
            if (scoopOwner != receiver)
                return;
            if (scoopOutput != null)
                scoopOutput.Release(receiver);
            Item.Release(receiver);
            scoopOutput = null;
            scoopStored = false;
            scoopOwner = null;
            transferring = false;
            NotifyScoopEmpty();
            DestroyIfExhausted();
        }

        /// <summary>Updates the stock count and appearance after a successful withdrawal.</summary>
        /// <param name="amount">Number of portions taken by this action.</param>
        private void CompleteWithdrawal(int amount = 1)
        {
            // Update stock before notifying listeners and queue removal if finite supply is empty.
            withdrawals += amount;
            PlayDispenseSound();
            RefreshFill();
            destructionPending = settings.DestroyWhenEmpty && !settings.Unlimited && RemainingCount == 0;
        }

        /// <summary>Plays the dispense cue at most once per frame and respects the projectile sound setting.</summary>
        private void PlayDispenseSound()
        {
            if (!settings.DispenseSound || !settings.IndirectDispenseSound && InteractionProjectileInput.Active || soundFrame == Time.frameCount)
                return;
            soundFrame = Time.frameCount;
            StudioAudio.Play("sfx_ingredientbox", transform);
        }

        /// <summary>Removes the empty dispenser once its last transfer has ended.</summary>
        private void DestroyIfExhausted()
        {
            // Check stock again in case a completion callback refilled the dispenser.
            if (!destructionPending || transferring || RemainingCount != 0)
                return;
            destructionPending = false;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        #endregion

        #endregion
    }
}
