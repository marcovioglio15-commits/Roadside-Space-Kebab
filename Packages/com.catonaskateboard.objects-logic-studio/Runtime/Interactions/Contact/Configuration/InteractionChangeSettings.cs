using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lists the interaction types a contact rule can change during play.</summary>
    public enum InteractionRuntimeKind { Hover, Grab, Drop, Throw, Dispenser, Container, Dialogue, Slice, Contact, Outline, Spawn, AssemblyStation, AssemblyProduct, Ambient, AvailableOrders, TriggerAnimation, Eject, ObjectDegradation, GravityGenerator, ElasticDeformation, DirtTrail, SpraySauce, Deathbox, PresenceCap, Unlock, Knockback }
    /// <summary>Lists the ways a contact rule can change an interaction.</summary>
    public enum InteractionChangeOperation { Add, Remove, ApplyPreset, Enable, Disable }

    /// <summary>Identifies a local interaction by type or by type, name and occurrence.</summary>
    [Serializable]
    public sealed class RuntimeInteractionReference
    {
        #region Fields

        [Header("Target Interaction")]
        [Tooltip("Whether an existing interaction was chosen.")]
        public bool Assigned;
        [Tooltip("Type of interaction selected.")]
        public InteractionRuntimeKind Kind;
        [Tooltip("Apply the change to every interaction of the selected type.")]
        public bool AllOfType;
        [Tooltip("Saved name of the selected interaction.")]
        [HideInInspector]
        public string Name = string.Empty;
        [Tooltip("Saved index among interactions with the same type and name.")]
        [HideInInspector]
        public int Occurrence;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Resolves an exact selection on the affected object before changing it.</summary>
        /// <param name="root">Participant receiving the modification.</param>
        /// <returns>The selected interaction, or null if it is missing or marked as removed.</returns>
        internal ObjectInteraction Resolve(GameObject root)
        {
            if (!Assigned)
                return null;
            // Count matching interactions in component order.
            int occurrence = 0;
            foreach (ObjectInteraction feature in root.GetComponents<ObjectInteraction>())
                if (InteractionRuntimeCatalog.KindOf(feature) == Kind && feature.InteractionName == Name && occurrence++ == Occurrence)
                    return InteractionRuntimeState.IsRemoved(feature) ? null : feature;
            return null;
        }

        #endregion

        #endregion
    }

    /// <summary>Sets one interaction change to make on a contact participant.</summary>
    [Serializable]
    public sealed class InteractionChangeSettings
    {
        #region Fields

        [Header("Interaction Change")]
        [Tooltip("Add, remove, enable, disable or update an interaction from a preset.")]
        public InteractionChangeOperation Operation;
        [Tooltip("Interaction type created by Add.")]
        public InteractionRuntimeKind AddKind;
        [Tooltip("Name assigned to the new interaction.")]
        public string Name = "Interaction";
        [Tooltip("Existing interaction or type to change on the affected object.")]
        public RuntimeInteractionReference Target = new RuntimeInteractionReference();
#if UNITY_EDITOR
        [Tooltip("Group presets to copy in list order.")]
        public ScriptableObject[] GroupPresets = Array.Empty<ScriptableObject>();
        [Tooltip("Whether the chosen groups require a start action when adding the interaction.")]
        [HideInInspector]
        public bool RequiresAction = true;
        [Tooltip("Last problem found when preparing the group presets.")]
        [HideInInspector]
        public string GroupWarning = string.Empty;
        [Tooltip("Interaction type used when the groups were last prepared.")]
        [HideInInspector]
        public InteractionRuntimeKind CompiledKind;
#endif
        [Tooltip("Group data built in the Editor for the runtime change.")]
        [HideInInspector]
        public InteractionGroupPatch[] Groups = Array.Empty<InteractionGroupPatch>();
        [Tooltip("Button action to bind when adding an interaction that uses input.")]
        public UnityEngine.InputSystem.InputActionReference Action;
        [Tooltip("Button that advances a new Dialogue.")]
        public UnityEngine.InputSystem.InputActionReference AdvanceAction;

        #endregion

        #region Properties

        /// <summary>Interaction type being added or changed.</summary>
        public InteractionRuntimeKind Kind => Operation == InteractionChangeOperation.Add || Target == null ? AddKind : Target.Kind;

        /// <summary>Whether this operation imports settings groups.</summary>
        public bool UsesGroups => Operation is InteractionChangeOperation.Add or InteractionChangeOperation.ApplyPreset;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the operation, target choice and any group data it needs.</summary>
        /// <param name="warning">Receives a missing target or preset.</param>
        /// <returns>True when the change has the settings needed to prepare it on an object.</returns>
        internal bool TryValidate(out string warning)
        {
            warning = "Choose a supported interaction operation and target.";
            if (Operation is < InteractionChangeOperation.Add or > InteractionChangeOperation.Disable
                || Target == null || Kind is < InteractionRuntimeKind.Hover or > InteractionRuntimeKind.Knockback
                || Operation != InteractionChangeOperation.Add && !Target.Assigned)
                return false;
            // Group imports need one specific interaction to receive their fields.
            if (Operation == InteractionChangeOperation.ApplyPreset && Target.AllOfType)
            {
                warning = "Choose an exact interaction for Apply Preset.";
                return false;
            }
            warning = "Assign matching settings-group presets.";
            if (UsesGroups
                && (Groups == null || Groups.Length == 0 || Array.Exists(Groups, group => group == null || !group.Accepts(Kind))))
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
