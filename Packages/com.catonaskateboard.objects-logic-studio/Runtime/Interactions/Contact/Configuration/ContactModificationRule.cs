using CatOnASkateboard.StudioIdentity;
using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Replaces one authored mesh at completion while leaving its transform and materials intact.</summary>
    [Serializable]
    public sealed class ContactMeshReplacement
    {
        #region Fields

        [Header("Mesh Replacement")]
        [Tooltip("Child path relative to the affected item, such as Visual/Body. Empty selects its root.")]
        public string Path = string.Empty;
        [Tooltip("Replace the item's unique directly owned visible mesh, regardless of its child name. Use a path when several meshes qualify.")]
        public bool PrimaryMesh;
        [Tooltip("Mesh assigned to the existing MeshFilter or SkinnedMeshRenderer at completion.")]
        public Mesh Mesh;
        [Tooltip("Also replace an existing MeshCollider's mesh on this same child. Primitive colliders keep their authored dimensions.")]
        public bool UpdateCollider;

        #endregion
    }

    /// <summary>Effects applied to one participant; mesh changes and consumption commit only at completion.</summary>
    [Serializable]
    public sealed class ContactEffects
    {
        #region Fields

        [Header("Appearance")]
        [Tooltip("Multiply the current material color without changing the shared material asset or texture.")]
        public bool Tint;
        [Tooltip("Multiplicative final color. White preserves the current color.")]
        public Color Multiplier = Color.white;
        [Tooltip("Shader color property receiving the multiplier, usually _BaseColor for URP or _Color for built-in shaders.")]
        public string ColorProperty = "_BaseColor";
        [Tooltip("Renderer branch relative to the affected item. Empty includes all owned renderers.")]
        public string RendererPath = string.Empty;
        [Tooltip("Material slot to tint; -1 includes every material slot with the selected color property.")]
        public int MaterialSlot = -1;
        [Tooltip("Mesh substitutions applied when the modification finishes.")]
        public ContactMeshReplacement[] Meshes = Array.Empty<ContactMeshReplacement>();
        [Header("Consumption")]
        [Tooltip("Deactivate this item at completion. The other participant records its flag once. Only one participant can be consumed.")]
        public bool Consume;
        [Header("Interactions")]
        [Tooltip("Ordered runtime-only card additions, removals and preset imports at completion.")]
        public InteractionChangeSettings[] Interactions = Array.Empty<InteractionChangeSettings>();

        #endregion

        #region Properties

        /// <summary>Whether this participant needs exclusive appearance ownership.</summary>
        public bool HasAppearance => Tint || Meshes != null && Meshes.Length > 0;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks reusable effect data before binding it to either participant.</summary>
        /// <param name="warning">Receives invalid color or mesh data.</param>
        /// <returns>True when all enabled effects have usable settings.</returns>
        public bool TryValidate(out string warning)
        {
            // Validation reports errors without changing authored values or shared assets.
            warning = string.Empty;
            if (Tint && (string.IsNullOrWhiteSpace(ColorProperty) || MaterialSlot < -1
                || !InteractionValues.Finite(new Vector3(Multiplier.r, Multiplier.g, Multiplier.b)) || !InteractionValues.Finite(Multiplier.a)))
                warning = "Tint needs a shader color property, finite multiplier and a material slot of -1 or greater.";
            else if (Meshes == null)
                warning = "Mesh replacements are missing.";
            else if (Interactions == null || Consume && Interactions.Length > 0)
                warning = "Interaction edits require a surviving participant and a complete operation list.";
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
                if (change == null || !change.TryValidate(out warning))
                    return false;
            return true;
        }

        #endregion

        #endregion
    }

    /// <summary>Configures continuous flag-based contact and independently chosen effects on both participants.</summary>
    [Serializable]
    public sealed class ContactModificationRule
    {
        #region Fields

        [Header("Modification")]
        [Tooltip("Name identifying this independent flag-filtered modification in the interaction.")]
        public string Name = "Modification";
        [Tooltip("Play sfx_foodcooked after this modification commits successfully. Interrupted or failed attempts stay silent.")]
        public bool CookedSound;
        [Tooltip("Optional snap, confirmation and owner or counterpart transform animation before effects begin.")]
        public ContactPreparationSettings Preparation = new ContactPreparationSettings();
        [Header("Contact")]
        [Tooltip("Accept contact with an item bearing any of these identity flags.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Uninterrupted contact time in seconds before effects begin.")]
        [Range(0f, 10f)]
        public float ContactDuration = 1f;
        [Tooltip("Maximum separation counted as contact, in metres. Include the carry collision padding when held objects should activate this interaction.")]
        [Range(0.001f, 0.1f)]
        public float ContactTolerance = 0.02f;
        [Tooltip("Seconds between contact queries. Effect animation still updates every frame.")]
        [Range(0.01f, 0.5f)]
        public float QueryInterval = 0.02f;
        [Tooltip("Allow trigger volumes to count as contact.")]
        public bool IncludeTriggers;
        [Tooltip("Ignore contact while Black Hole is pulling either item.")]
        public bool IgnoreBlackHole = true;
        [Tooltip("Ignore contact while Gravity Generator controls either item. A recent player release can still allow contact.")]
        public bool IgnoreGravityGenerator;
        [Tooltip("Seconds after a player Throw or Drop during which that item bypasses the Gravity Generator filter. Zero disables the exception.")]
        [Range(0f, 10f)]
        public float GravityReleaseGrace = 0.75f;
        [Tooltip("Allow this interaction while its own item is carried by the player.")]
        public bool AllowCarriedSelf = true;
        [Tooltip("Allow contact with an item currently carried by the player.")]
        public bool AllowCarriedOther = true;
        [Header("Modification")]
        [Tooltip("Seconds for the color transition. Zero commits all effects immediately after the contact delay.")]
        [Range(0f, 60f)]
        public float Duration = 1f;
        [Tooltip("Tint and change flags on each contact independently. Only permanent effects on the contacted item are supported.")]
        public bool ParallelOther;
        [Tooltip("Finish a started modification after separation. Carried-item eligibility still applies.")]
        public bool CompleteAfterSeparation;
        [Tooltip("Without controlled counterpart motion, pause appearance and resume when contact returns. Snapped or animated counterpart processes instead cancel and restore their original pose when interrupted.")]
        public bool ResumeAfterInterruption;
        [Tooltip("Allow this pair to run again after a completed interaction and a subsequent separation.")]
        public bool RepeatAfterSeparation;
        [Tooltip("Restore active or completed effects after contact ends and Revert Delay expires. This mode replaces interruption/repeat settings and does not support consumption.")]
        public bool WhileContact;
        [Tooltip("Scaled seconds after separation before restoring both participants. Contact returning during this delay cancels the pending restoration.")]
        [Range(0f, 10f)]
        public float RevertDelay = 0.25f;
        [Tooltip("Effects applied to the item owning this interaction.")]
        public ContactEffects Self = new ContactEffects();
        [Tooltip("Effects applied to the matching item in contact.")]
        public ContactEffects Other = new ContactEffects();
        [Header("Contact Item Flag")]
        [Tooltip("Assign a new flag to the contacted item only after this modification completes. Interrupted or cancelled effects do not change its flag.")]
        public bool ChangeContactFlag;
        [Tooltip("Project flag assigned to the contacted item's root at completion. Consumption receipts retain the flag recorded before this change.")]
        public ObjectFlag ContactFlag;
        [Tooltip("Replace, add, remove or toggle a flag on the contacted item, or clear its flags.")]
        public ObjectFlagOperation ContactFlagOperation;
        [Header("Temporary Restrictions")]
        [Tooltip("Interaction families suspended on this item while effects run. Blocking Grab releases an already held item safely.")]
        public InteractionChannels BlockSelf = InteractionChannels.Grab;
        [Tooltip("Interaction families suspended on the matching item while effects run.")]
        public InteractionChannels BlockOther = InteractionChannels.Grab;

        #endregion

        #region Properties

        /// <summary>Whether independent contacts can run without exclusive appearance snapshots.</summary>
        public bool IdentityOnly => WhileContact && Self != null && Other != null && !Self.HasAppearance && !Other.HasAppearance
            && Self.Interactions.Length == 0 && Other.Interactions.Length == 0;

        /// <summary>Whether effects can run independently without claiming the source.</summary>
        public bool SupportsParallelEffects => !WhileContact && !ResumeAfterInterruption && BlockSelf == InteractionChannels.None
            && Preparation is { Snap: false, Animate: false }
            && Self is { HasAppearance: false, Consume: false, Interactions: { Length: 0 } }
            && Other is { Consume: false, Interactions: { Length: 0 }, Meshes: { Length: 0 } };

        /// <summary>Whether magnets can prepare independent counterparts without competing source effects.</summary>
        internal bool SupportsMagnetParallel => !WhileContact && Self is { HasAppearance: false, Consume: false, Interactions: { Length: 0 } }
            && Other is { Consume: false } && Preparation != null && (!Preparation.Animate || Preparation.AnimateOther);

        #endregion

        #region Methods

        #region Validation

        /// <summary>Validates timing and effect ownership before any item is reserved.</summary>
        /// <param name="warning">Receives the first configuration error.</param>
        /// <returns>True when this contact configuration is complete.</returns>
        public bool TryValidate(out string warning)
        {
            // Both items cannot disappear because the surviving item owns the consumption receipt.
            warning = string.Empty;
            if (Preparation == null || !Preparation.TryValidate(out warning))
                return false;
            if (WhileContact && (Preparation.Snap || Preparation.Animate) || Preparation.Animate && Preparation.Return
                && (Self != null && Self.Consume || Preparation.AnimateOther && Other != null && Other.Consume))
            {
                warning = "Preparation requires permanent effects; return animation cannot consume the owner or the animated participant before returning.";
                return false;
            }
            if (!ObjectFlagRules.TryValidate(Flags, false, out warning))
            {
                warning = "Contact Flags: " + warning;
                return false;
            }
            if (!InteractionValues.Finite(ContactDuration) || ContactDuration < 0f
                || !InteractionValues.Positive(ContactTolerance) || !InteractionValues.Positive(QueryInterval)
                || !InteractionValues.Finite(Duration) || Duration < 0f)
                warning = "Choose a flag, non-negative finite durations, and positive finite contact tolerance and query interval.";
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
                warning = "While Contact requires reversible effects without consumption and a finite non-negative Revert Delay.";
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

        /// <summary>Accepts known restriction flags and Unity's Everything selection without rewriting the mask.</summary>
        /// <param name="channels">Authored participant restriction mask.</param>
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
