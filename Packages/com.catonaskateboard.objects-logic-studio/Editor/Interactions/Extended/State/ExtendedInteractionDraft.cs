using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Retains detached contact or dialogue settings independently of the native prefab stage.</summary>
    [Serializable]
    internal sealed class ExtendedInteractionDraft
    {
        #region Fields

        [Header("Binding")]
        [Tooltip("Name identifying this feature card on the selected prefab object.")]
        public string Name = string.Empty;
        [Tooltip("Allow this interaction to run on spawned instances.")]
        public bool Enabled = true;
        [Tooltip("Show selected-object range or contact guides.")]
        public bool DrawGizmos = true;
        [Tooltip("Player action used for dialogue activation, assembly or advancing Slice.")]
        public InputActionReference StartAction;
        [Tooltip("Dialogue page-advance action.")]
        public InputActionReference AdvanceAction;
        [Header("Configuration")]
        [Tooltip("Detached contact timing and effect settings.")]
        public ContactModificationSettings Contact = new ContactModificationSettings();
        [Tooltip("Timed or impact-driven appearance and identity stages.")]
        public DegradationSettings ObjectDegradation = new DegradationSettings();
        [Tooltip("Scene-body filtering, suspension, impulse and restoration settings.")]
        public GravitySettings GravityGenerator = new GravitySettings();
        [Tooltip("Detached response to a player throw collision.")]
        public KnockbackSettings Knockback = new KnockbackSettings();
        [Tooltip("Detached elastic deformation configuration.")]
        public ElasticSettings ElasticDeformation = new ElasticSettings();
        [Tooltip("Detached dirt trail configuration.")]
        public DirtTrailSettings DirtTrail = new DirtTrailSettings();
        [Tooltip("Death volume contact and player return policy.")]
        public DeathboxSettings Deathbox = new DeathboxSettings();
        [Tooltip("Offscreen identity population limit.")]
        public PresenceCapSettings PresenceCap = new PresenceCapSettings();
        [Tooltip("Detached spray sauce configuration.")]
        public SpraySauceSettings SpraySauce = new SpraySauceSettings();
        [Tooltip("Detached additional weapon identity.")]
        public TemporaryWeaponSettings TemporaryWeapon = new TemporaryWeaponSettings();
        [Tooltip("Detached dialogue pages, conditions and flow settings.")]
        public DialogueSettings Dialogue = new DialogueSettings();
        [Tooltip("Detached Slice targeting and ordered appearance/output steps.")]
        public SliceSettings Slice = new SliceSettings();
        [Tooltip("Detached ambient event and listening radius.")]
        public AmbientSettings Ambient = new AmbientSettings();
        [Tooltip("Selected consuming components and order text retained across prefab stages.")]
        public OrderSettings Orders = new OrderSettings();
        [Tooltip("Stable prefab component identity required before orders appear on the board.")]
        public long OrdersCompletionId;
        [Tooltip("Detached outline shader settings.")]
        public OutlineSettings Outline = new OutlineSettings();
        [Tooltip("Existing target and unlock conditions retained by stable prefab identity.")]
        public UnlockInteractionDraft Unlock = new UnlockInteractionDraft();

        [Tooltip("Product prefab and table placement retained independently of its player action.")]
        public AssemblyStationSettings AssemblyStation = new AssemblyStationSettings();
        [Tooltip("Recipe, magnets and stable references to existing product interactions.")]
        public AssemblyProductDraft AssemblyProduct = new AssemblyProductDraft();

        [Tooltip("Independent source-instance completion progress and randomized prefab outputs.")]
        public SpawnManagementSettings SpawnManagement = new SpawnManagementSettings { Mode = SpawnManagementMode.DayFlow };

        [Tooltip("Independent optional start effect retained on this exact interaction, including its own prefab and timing.")]
        public InteractionVfxSettings VisualEffect = new InteractionVfxSettings();

        [Tooltip("Optional item flag change retained independently of reusable settings presets.")]
        public InteractionFlagChange FlagChange = new InteractionFlagChange();

        [Tooltip("Allowed active tools, independent of the interaction's action binding.")]
        public InteractionToolRequirement ToolRequirement = new InteractionToolRequirement();

        #endregion

        #region Methods

        #region Snapshots

        /// <summary>Copies the selected component's data without retaining mutable configuration references.</summary>
        /// <param name="feature">Applied component or null for an empty selection.</param>
        /// <returns>A detached proposal containing only the selected feature's meaningful configuration.</returns>
        internal static ExtendedInteractionDraft Capture(ObjectExtendedInteraction feature)
        {
            // Preset import never replaces these per-item name, input and enabled bindings.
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
                    draft.Orders = ObjectWorkspace.Copy(orders.Settings);
                    draft.OrdersCompletionId = orders.Settings.CompletionSource != null ? ObjectWorkspaceTarget.FileId(orders.Settings.CompletionSource) : 0;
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

        /// <summary>Resolves automatic effect timing from the current detached settings.</summary>
        /// <param name="kind">Feature represented by this draft.</param>
        /// <returns>Positive predefined duration, or zero when timing must remain manual.</returns>
        internal float VfxDuration(ExtendedInteractionKind kind)
        {
            // Unused feature payloads never determine the selected card's timing.
            return kind switch
            {
                ExtendedInteractionKind.ModifyByContact => Contact != null ? Contact.MinimumDuration : 0f,
                ExtendedInteractionKind.SpawnManagement => SpawnManagement is { Mode: SpawnManagementMode.CompletionRules, Animation: { Enabled: true } } ? SpawnManagement.Animation.Duration : 0f,
                _ => 0f
            };
        }

        /// <summary>Validates a proposal against existing prefab dependencies using runtime validation rules.</summary>
        /// <param name="feature">Component that will receive the proposal.</param>
        /// <param name="warning">Receives the first missing dependency or invalid setting.</param>
        /// <returns>True when Apply can commit this feature.</returns>
        internal bool TryValidate(ObjectExtendedInteraction feature, out string warning)
        {
            // A disabled unfinished feature may be saved without becoming eligible at runtime.
            warning = string.Empty;
            if (!Enabled)
                return true;
            if (!ToolRequirement.TryValidate(out warning) || !VisualEffect.TryValidate(VfxDuration(feature.Kind) > 0f, out warning)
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

        /// <summary>Restores the local completion reference after a prefab stage has been reopened.</summary>
        /// <param name="owner">Current object containing the Available Orders component.</param>
        /// <returns>A resolved copy ready for validation or Apply.</returns>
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
