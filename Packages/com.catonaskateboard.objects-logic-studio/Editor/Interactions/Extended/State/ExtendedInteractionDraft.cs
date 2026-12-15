using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Stores pending settings for one extended interaction card.</summary>
    [Serializable]
    internal sealed class ExtendedInteractionDraft
    {
        #region Fields

        [Header("Binding")]
        [Tooltip("Name shown on this card.")]
        public string Name = string.Empty;
        [Tooltip("Allow the card to run during Play.")]
        public bool Enabled = true;
        [Tooltip("Show this card's guides when the object is selected.")]
        public bool DrawGizmos = true;
        [Tooltip("Button requested by this card's current mode.")]
        public InputActionReference StartAction;
        [Tooltip("Button that reveals or advances a dialogue page.")]
        public InputActionReference AdvanceAction;
        [Header("Configuration")]
        [Tooltip("Contact rules, timing and effects.")]
        public ContactModificationSettings Contact = new ContactModificationSettings();
        [Tooltip("Look and flag changes driven by time or impacts.")]
        public DegradationSettings ObjectDegradation = new DegradationSettings();
        [Tooltip("Targets and settings for gravity, push and restore.")]
        public GravitySettings GravityGenerator = new GravitySettings();
        [Tooltip("Push caused by a thrown item hitting a target.")]
        public KnockbackSettings Knockback = new KnockbackSettings();
        [Tooltip("How the mesh bends or squashes after a hit.")]
        public ElasticSettings ElasticDeformation = new ElasticSettings();
        [Tooltip("Surface marks left by this object as it moves.")]
        public DirtTrailSettings DirtTrail = new DirtTrailSettings();
        [Tooltip("Objects the death volume affects and where the player returns.")]
        public DeathboxSettings Deathbox = new DeathboxSettings();
        [Tooltip("Limit for flagged objects outside the camera view.")]
        public PresenceCapSettings PresenceCap = new PresenceCapSettings();
        [Tooltip("Nozzle, spray, drops and the marks they leave.")]
        public SpraySauceSettings SpraySauce = new SpraySauceSettings();
        [Tooltip("Additional player weapon this item provides.")]
        public TemporaryWeaponSettings TemporaryWeapon = new TemporaryWeaponSettings();
        [Tooltip("Dialogue trees and their default display and input settings.")]
        public DialogueSettings Dialogue = new DialogueSettings();
        [Tooltip("Slice targeting, appearance changes and outputs at each cut.")]
        public SliceSettings Slice = new SliceSettings();
        [Tooltip("Ambient sound or radio controls and listening range.")]
        public AmbientSettings Ambient = new AmbientSettings();
        [Tooltip("Order catalogs, reveal rules, board and timer.")]
        public OrderSettings Orders = new OrderSettings();
        [Tooltip("Prefab file ID of the card that reveals the orders.")]
        public long OrdersCompletionId;
        [Tooltip("Outline width, color and show conditions.")]
        public OutlineSettings Outline = new OutlineSettings();
        [Tooltip("Availability rules and the cards they affect.")]
        public UnlockInteractionDraft Unlock = new UnlockInteractionDraft();

        [Tooltip("Product prefab and placement on this station.")]
        public AssemblyStationSettings AssemblyStation = new AssemblyStationSettings();
        [Tooltip("Recipes, magnets and product interaction links.")]
        public AssemblyProductDraft AssemblyProduct = new AssemblyProductDraft();

        [Tooltip("Spawn rules and visitor flow for this card.")]
        public SpawnManagementSettings SpawnManagement = new SpawnManagementSettings { Mode = SpawnManagementMode.DayFlow };

        [Tooltip("Effect prefab and timing for this card.")]
        public InteractionVfxSettings VisualEffect = new InteractionVfxSettings();

        [Tooltip("Optional item flag change saved on this card.")]
        public InteractionFlagChange FlagChange = new InteractionFlagChange();

        [Tooltip("Tools allowed to use this card.")]
        public InteractionToolRequirement ToolRequirement = new InteractionToolRequirement();

        #endregion

        #region Methods

        #region Snapshots

        /// <summary>Copies the selected card's settings for editing before Apply.</summary>
        /// <param name="feature">Applied component or null for an empty selection.</param>
        /// <returns>New draft containing the settings used by the selected card.</returns>
        internal static ExtendedInteractionDraft Capture(ObjectExtendedInteraction feature)
        {
            ExtendedInteractionDraft draft = new ExtendedInteractionDraft();
            if (feature == null)
                return draft;
            draft.ToolRequirement = ObjectWorkspace.Copy(feature.ToolRequirement);
            draft.FlagChange = ObjectWorkspace.Copy(feature.FlagChange);
            draft.VisualEffect = ObjectWorkspace.Copy(feature.VisualEffect);
            draft.Name = feature.InteractionName;
            draft.Enabled = feature.enabled;
            draft.DrawGizmos = feature.DrawGizmos;
            if (feature is ObjectRequestedInteraction requested)
                draft.StartAction = requested.Action;
            switch (feature)
            {
                case ObjectElasticDeformation elasticDeformation:
                    draft.ElasticDeformation = ObjectWorkspace.Copy(elasticDeformation.Settings);
                    break;
                case ObjectDirtTrail dirtTrail:
                    draft.DirtTrail = ObjectWorkspace.Copy(dirtTrail.Settings);
                    break;
                case ObjectDeathbox deathbox:
                    draft.Deathbox = ObjectWorkspace.Copy(deathbox.Settings);
                    break;
                case ObjectPresenceCap presenceCap:
                    draft.PresenceCap = ObjectWorkspace.Copy(presenceCap.Settings);
                    break;
                case ObjectTemporaryWeapon temporary:
                    draft.TemporaryWeapon = ObjectWorkspace.Copy(temporary.Settings);
                    break;
                case ObjectSpraySauce spraySauce:
                    draft.SpraySauce = ObjectWorkspace.Copy(spraySauce.Settings);
                    break;
                case ObjectDegradation degradation:
                    draft.ObjectDegradation = ObjectWorkspace.Copy(degradation.Settings);
                    break;
                case ObjectKnockback knockback:
                    draft.Knockback = ObjectWorkspace.Copy(knockback.Settings);
                    break;
                case ObjectGravityGenerator gravity:
                    draft.GravityGenerator = ObjectWorkspace.Copy(gravity.Settings);
                    break;
                case ObjectAvailableOrders orders:
                    // Store the local source by file ID so it can resolve after the prefab reopens.
                    draft.Orders = ObjectWorkspace.Copy(orders.Settings) ?? new OrderSettings();
                    if (draft.Orders.CompletionSource != null)
                        draft.OrdersCompletionId = ObjectWorkspaceTarget.FileId(draft.Orders.CompletionSource);
                    draft.Orders.CompletionSource = null;
                    break;
                case ObjectAmbient ambient:
                    draft.Ambient = ObjectWorkspace.Copy(ambient.Settings);
                    break;
                case ObjectSlice slice:
                    draft.Slice = ObjectWorkspace.Copy(slice.Settings);
                    draft.StartAction = slice.Action;
                    break;
                case ObjectSpawnManager spawn:
                    draft.SpawnManagement = ObjectWorkspace.Copy(spawn.Settings);
                    break;
                case ObjectAssemblyStation station:
                    draft.AssemblyStation = ObjectWorkspace.Copy(station.Settings);
                    draft.StartAction = station.Action;
                    break;
                case ObjectAssemblyProduct product:
                    draft.AssemblyProduct = AssemblyProductDraft.Capture(product.Settings);
                    break;
                case ObjectContactModifier contact:
                    draft.Contact = ObjectWorkspace.Copy(contact.Settings);
                    break;
                case ObjectOutline outline:
                    draft.Outline = ObjectWorkspace.Copy(outline.Settings);
                    break;
                case ObjectInteractionUnlock unlock:
                    draft.Unlock = UnlockInteractionDraft.Capture(unlock.Settings);
                    break;
                case ObjectDialogue dialogue:
                    draft.Dialogue = ObjectWorkspace.Copy(dialogue.Settings);
                    draft.StartAction = dialogue.StartAction;
                    draft.AdvanceAction = dialogue.AdvanceAction;
                    break;
            }
            return draft;
        }

        /// <summary>Gets the card duration that its visual effect can follow.</summary>
        /// <param name="kind">Type of card being edited.</param>
        /// <returns>Contact or spawn animation time, or zero when the effect needs its own time.</returns>
        internal float VfxDuration(ExtendedInteractionKind kind)
        {
            return kind switch
            {
                ExtendedInteractionKind.ModifyByContact => Contact != null ? Contact.MinimumDuration : 0f,
                ExtendedInteractionKind.SpawnManagement => SpawnManagement is { Mode: SpawnManagementMode.CompletionRules, Animation: { Enabled: true } } ? SpawnManagement.Animation.Duration : 0f,
                _ => 0f
            };
        }

        /// <summary>Checks the card against the same settings and object requirements used during Play.</summary>
        /// <param name="feature">Component that will receive the proposal.</param>
        /// <param name="warning">First dependency or setting to fix.</param>
        /// <returns>True if Apply can save the card.</returns>
        internal bool TryValidate(ObjectExtendedInteraction feature, out string warning)
        {
            // Save unfinished settings while the card is disabled.
            warning = string.Empty;
            if (!Enabled)
                return true;
            warning = "Configure the card's tool requirement, visual effect and flag change.";
            if (ToolRequirement == null || VisualEffect == null || FlagChange == null
                || !ToolRequirement.TryValidate(out warning) || !VisualEffect.TryValidate(VfxDuration(feature.Kind) > 0f, out warning)
                || !FlagChange.TryValidate(feature.gameObject, out warning))
                return false;
            return feature switch
            {
                ObjectAvailableOrders orders => ResolveOrders(orders.gameObject).TryValidate(orders.gameObject, out warning),
                ObjectAmbient => Ambient.TryValidate(out warning)
                    && ObjectRequestedInteraction.ValidateInput(Ambient.Mode == AmbientMode.Radio, StartAction, out warning),
                ObjectElasticDeformation elastic => elastic.TryValidate(ElasticDeformation, out warning),
                ObjectDirtTrail => DirtTrail.TryValidate(out warning),
                ObjectDeathbox deathbox => deathbox.TryValidate(Deathbox, out warning),
                ObjectPresenceCap => PresenceCap.TryValidate(out warning),
                ObjectTemporaryWeapon temporary => temporary.TryValidate(TemporaryWeapon, out warning),
                ObjectSpraySauce spray => spray.TryValidate(SpraySauce, StartAction, out warning),
                ObjectSlice slice => slice.TryValidate(Slice, StartAction, out warning),
                ObjectSpawnManager => SpawnSourceAuthoring.Validate(SpawnManagement, out warning),
                ObjectAssemblyStation station => station.TryValidate(AssemblyStation, StartAction, out warning),
                ObjectAssemblyProduct product => AssemblyValidation.TryValidate(product.gameObject, AssemblyProduct.Resolve(product.transform), out warning),
                ObjectOutline outline => Outline.TryValidate(out warning),
                ObjectInteractionUnlock unlock => Unlock.Resolve(unlock.transform.root).TryValidate(unlock.transform.root, out warning),
                ObjectContactModifier contact => contact.TryValidate(Contact, out warning)
                    && ObjectRequestedInteraction.ValidateInput(Contact.RequiresInput, StartAction, out warning),
                ObjectDegradation degradation => degradation.TryValidate(ObjectDegradation, out warning),
                ObjectKnockback knockback => knockback.TryValidate(Knockback, out warning),
                ObjectGravityGenerator => GravityGenerator.TryValidate(out warning)
                    && ObjectRequestedInteraction.ValidateInput(GravityGenerator.UsesRestoreInput, StartAction, out warning),
                ObjectDialogue dialogue => dialogue.TryValidate(Dialogue, StartAction, AdvanceAction, out warning),
                _ => false
            };
        }

        /// <summary>Looks up the order reveal card on the prefab being edited.</summary>
        /// <param name="owner">Current object containing the Available Orders component.</param>
        /// <returns>Copy of the settings with the reveal card assigned if found.</returns>
        internal OrderSettings ResolveOrders(GameObject owner)
        {
            OrderSettings result = ObjectWorkspace.Copy(Orders);
            result.CompletionSource = null;
            if (owner != null && OrdersCompletionId != 0)
                foreach (ObjectInteraction candidate in owner.GetComponents<ObjectInteraction>())
                    if (ObjectWorkspaceTarget.FileId(candidate) == OrdersCompletionId)
                    {
                        result.CompletionSource = candidate;
                        break;
                    }
            return result;
        }

        #endregion

        #endregion
    }
}
