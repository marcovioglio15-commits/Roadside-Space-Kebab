using CatOnASkateboard.StudioIdentity;
using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses a mesh to replace when the contact rule completes.</summary>
    [Serializable]
    public sealed class ContactMeshReplacement
    {
        #region Fields

        [Header("Mesh Replacement")]
        [Tooltip("Path to the mesh under this item. Leave empty to use the root.")]
        public string Path = string.Empty;
        [Tooltip("Use this item's only visible mesh. Choose a child path if several meshes qualify.")]
        public bool PrimaryMesh;
        [Tooltip("New mesh to assign when the modification completes.")]
        public Mesh Mesh;
        [Tooltip("Also replace the existing MeshCollider mesh on the same transform.")]
        public bool UpdateCollider;

        #endregion
    }

    /// <summary>Sets the appearance, consumption and interaction changes for one participant.</summary>
    [Serializable]
    public sealed class ContactEffects
    {
        #region Fields

        [Header("Appearance")]
        [Tooltip("Multiply this item's current material color.")]
        public bool Tint;
        [Tooltip("Color multiplier at completion. White keeps the current color.")]
        public Color Multiplier = Color.white;
        [Tooltip("Shader color property to tint, such as _BaseColor or _Color.")]
        public string ColorProperty = "_BaseColor";
        [Tooltip("Child path to tint. Leave empty to tint all renderers owned by this item.")]
        public string RendererPath = string.Empty;
        [Tooltip("Material slot to tint. Set −1 to tint every slot that uses the color property.")]
        public int MaterialSlot = -1;
        [Tooltip("Meshes to replace when the modification finishes.")]
        public ContactMeshReplacement[] Meshes = Array.Empty<ContactMeshReplacement>();
        [Header("Consumption")]
        [Tooltip("Consume this item at completion. The other item records the receipt.")]
        public bool Consume;
        [Header("Interactions")]
        [Tooltip("Interaction changes applied in list order when the rule completes.")]
        public InteractionChangeSettings[] Interactions = Array.Empty<InteractionChangeSettings>();

        #endregion

        #region Properties

        /// <summary>Whether this participant has a tint or mesh change.</summary>
        public bool HasAppearance => Tint || Meshes != null && Meshes.Length > 0;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks effect settings before resolving their targets on the participant.</summary>
        /// <param name="warning">Receives the first tint, mesh or interaction setting to fix.</param>
        /// <returns>True when all enabled effects pass.</returns>
        public bool TryValidate(out string warning)
        {
            // Check the optional tint and the lists needed for later changes.
            warning = string.Empty;
            if (Tint && (string.IsNullOrWhiteSpace(ColorProperty) || MaterialSlot < -1
                || !InteractionValues.Finite(new Vector3(Multiplier.r, Multiplier.g, Multiplier.b)) || !InteractionValues.Finite(Multiplier.a)))
                warning = "Choose a shader color property, a valid multiplier and a material slot of −1 or higher.";
            else if (Meshes == null)
                warning = "Mesh replacements are missing.";
            else if (Interactions == null || Consume && Interactions.Length > 0)
                warning = "Add interaction changes only on a participant that survives this rule.";
            else
                foreach (ContactMeshReplacement replacement in Meshes)
                    if (replacement == null || replacement.Mesh == null)
                    {
                        warning = "Assign a mesh to each replacement or remove its unused entry.";
                        break;
                    }
            if (warning.Length > 0)
                return false;
            foreach (InteractionChangeSettings change in Interactions)
            {
                if (change == null)
                {
                    warning = "Fill in or remove the empty interaction change.";
                    return false;
                }
                if (!change.TryValidate(out warning))
                    return false;
            }
            return true;
        }

        #endregion

        #endregion
    }

    /// <summary>Sets when contact counts and what changes on each item.</summary>
    [Serializable]
    public sealed class ContactModificationRule
    {
        #region Fields

        [Header("Modification")]
        [Tooltip("Name used for this rule in the modifier.")]
        public string Name = "Modification";
        [Tooltip("Play sfx_foodcooked when the rule completes successfully.")]
        public bool CookedSound;
        [Tooltip("Snap, button confirmation and movement before effects begin.")]
        public ContactPreparationSettings Preparation = new ContactPreparationSettings();
        [Header("Contact")]
        [Tooltip("Accept a contacted item with any of these flags.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Seconds the items must stay in contact before effects begin.")]
        [Range(0f, 10f)]
        public float ContactDuration = 1f;
        [Tooltip("Largest gap counted as contact, in metres. Include carry padding for held items.")]
        [Range(0.001f, 0.1f)]
        public float ContactTolerance = 0.02f;
        [Tooltip("Seconds between checks for contact.")]
        [Range(0.01f, 0.5f)]
        public float QueryInterval = 0.02f;
        [Tooltip("Allow trigger volumes to count as contact.")]
        public bool IncludeTriggers;
        [Tooltip("Ignore contact while Black Hole is pulling either item.")]
        public bool IgnoreBlackHole = true;
        [Tooltip("Ignore contact while a Gravity Generator controls either item. A recent Drop or Throw can override this.")]
        public bool IgnoreGravityGenerator;
        [Tooltip("Seconds after Drop or Throw that the gravity filter lets the item through. Zero turns off the grace period.")]
        [Range(0f, 10f)]
        public float GravityReleaseGrace = 0.75f;
        [Tooltip("Allow the rule while the player holds this item.")]
        public bool AllowCarriedSelf = true;
        [Tooltip("Allow the rule while the player holds the contacted item.")]
        public bool AllowCarriedOther = true;
        [Header("Modification")]
        [Tooltip("Seconds to reach the final tint and complete the rule. Zero applies the effects immediately.")]
        [Range(0f, 60f)]
        public float Duration = 1f;
        [Tooltip("Run lasting tint or flag changes on several contacted items at once.")]
        public bool ParallelOther;
        [Tooltip("Keep running after separation while the items still pass the carry filters.")]
        public bool CompleteAfterSeparation;
        [Tooltip("Pause until contact returns. A snapped or animated counterpart cancels and returns to its saved pose.")]
        public bool ResumeAfterInterruption;
        [Tooltip("Let the same pair run this rule again after it completes and they separate.")]
        public bool RepeatAfterSeparation;
        [Tooltip("Revert the changes after contact ends. Consuming an item requires a lasting rule.")]
        public bool WhileContact;
        [Tooltip("Seconds to wait before reverting after separation. Renewed contact cancels the reset.")]
        [Range(0f, 10f)]
        public float RevertDelay = 0.25f;
        [Tooltip("Effects applied to the item owning this interaction.")]
        public ContactEffects Self = new ContactEffects();
        [Tooltip("Effects applied to the matching item in contact.")]
        public ContactEffects Other = new ContactEffects();
        [Header("Contact Item Flag")]
        [Tooltip("Change the contacted item's flag when the rule completes.")]
        public bool ChangeContactFlag;
        [Tooltip("Flag used by the operation. Receipts keep the flags from before this change.")]
        public ObjectFlag ContactFlag;
        [Tooltip("Replace, add, remove or toggle a flag on the contacted item, or clear its flags.")]
        public ObjectFlagOperation ContactFlagOperation;
        [Header("Temporary Restrictions")]
        [Tooltip("Interactions to block on this item while the effects run. Blocking Grab releases it if held.")]
        public InteractionChannels BlockSelf = InteractionChannels.Grab;
        [Tooltip("Interactions to block on the contacted item while the effects run.")]
        public InteractionChannels BlockOther = InteractionChannels.Grab;

        #endregion

        #region Properties

        /// <summary>Whether a While Contact rule can run using only flag changes.</summary>
        public bool IdentityOnly => WhileContact && Self != null && Other != null && !Self.HasAppearance && !Other.HasAppearance
            && Self.Interactions.Length == 0 && Other.Interactions.Length == 0;

        /// <summary>Whether the rule can affect several counterparts without reserving the owner.</summary>
        public bool SupportsParallelEffects => !WhileContact && !ResumeAfterInterruption && BlockSelf == InteractionChannels.None
            && Preparation is { Snap: false, Animate: false }
            && Self is { HasAppearance: false, Consume: false, Interactions: { Length: 0 } }
            && Other is { Consume: false, Interactions: { Length: 0 }, Meshes: { Length: 0 } };

        /// <summary>Whether magnet contacts can work in parallel without changing the owner.</summary>
        internal bool SupportsMagnetParallel => !WhileContact && Self is { HasAppearance: false, Consume: false, Interactions: { Length: 0 } }
            && Other is { Consume: false } && Preparation != null && (!Preparation.Animate || Preparation.AnimateOther);

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the rule's preparation, timing, effects and participant restrictions.</summary>
        /// <param name="warning">Receives the first configuration error.</param>
        /// <returns>True when this contact configuration is complete.</returns>
        public bool TryValidate(out string warning)
        {
            // Validate preparation before checking the values that depend on it.
            warning = "Assign contact preparation settings.";
            if (Preparation == null || !Preparation.TryValidate(out warning))
                return false;
            if (WhileContact && (Preparation.Snap || Preparation.Animate) || Preparation.Animate && Preparation.Return
                && (Self != null && Self.Consume || Preparation.AnimateOther && Other != null && Other.Consume))
            {
                warning = "Snap and preparation animation need lasting effects. Keep the owner and animated item alive for the return.";
                return false;
            }
            if (!ObjectFlagRules.TryValidate(Flags, false, out warning))
            {
                warning = "Contact Flags. " + warning;
                return false;
            }
            if (!InteractionValues.Finite(ContactDuration) || ContactDuration < 0f
                || !InteractionValues.Positive(ContactTolerance) || !InteractionValues.Positive(QueryInterval)
                || !InteractionValues.Finite(Duration) || Duration < 0f)
                warning = "Use durations of zero or more and positive values for Contact Tolerance and Query Interval.";
            else if (IgnoreGravityGenerator && !(GravityReleaseGrace is >= 0f and <= 10f))
                warning = "Set Gravity Release Grace between 0 and 10 seconds.";
            else if (Self == null || Other == null)
                warning = "Both participant effect settings are required.";
            else if (!Self.TryValidate(out warning) || !Other.TryValidate(out warning))
                return false;
            else if (ParallelOther && !SupportsParallelEffects)
                warning = "Parallel contacts support permanent tint or flag changes on the counterpart, with no restrictions on the source.";
            else if (Self.Consume && Other.Consume)
                warning = "Consume only one participant so the other can retain its receipt.";
            else if (WhileContact && (Self.Consume || Other.Consume || !float.IsFinite(RevertDelay) || RevertDelay < 0f))
                warning = "While Contact needs reversible effects and a Revert Delay of zero or more.";
            else if (WhileContact && Array.Exists(Self.Interactions, change => change.Operation != InteractionChangeOperation.Add && change.Kind == InteractionRuntimeKind.Contact))
                warning = "While Contact must keep its own contact interaction available to detect separation and restore the effects.";
            else if (!ValidChannels(BlockSelf) || !ValidChannels(BlockOther))
                warning = "Choose supported interaction families for temporary restrictions.";
            else if (ChangeContactFlag && (!ObjectFlagRules.IsValidOperation(ContactFlagOperation)
                || ContactFlagOperation != ObjectFlagOperation.Clear && ContactFlag == null))
                warning = "Choose a project flag for the contacted item.";
            else if (!ChangeContactFlag && !Self.Tint && Self.Meshes.Length == 0 && !Self.Consume && !Other.Tint && Other.Meshes.Length == 0 && !Other.Consume
                && Self.Interactions.Length == 0 && Other.Interactions.Length == 0)
                warning = "Enable at least one modification effect.";
            return warning.Length == 0;
        }

        /// <summary>Checks whether the mask uses supported interaction channels or Everything.</summary>
        /// <param name="channels">Configured participant restriction mask.</param>
        /// <returns>True when the mask represents supported interactions.</returns>
        private static bool ValidChannels(InteractionChannels channels)
        {
            // Enum flag controls may serialize Everything as all bits set, including unused bits.
            return channels == (InteractionChannels)(-1) || (channels & ~(InteractionChannels.Grab | InteractionChannels.Release
                | InteractionChannels.Hover | InteractionChannels.Dialogue | InteractionChannels.Passive
                | InteractionChannels.Assembly | InteractionChannels.Transfer | InteractionChannels.Spawn | InteractionChannels.Slice
                | InteractionChannels.Animation | InteractionChannels.Eject | InteractionChannels.Continuous)) == 0;
        }

        #endregion

        #endregion
    }
}
