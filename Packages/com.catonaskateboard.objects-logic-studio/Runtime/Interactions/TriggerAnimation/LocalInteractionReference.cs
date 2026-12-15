using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Identifies an interaction on the same object by type, name and occurrence.</summary>
    [Serializable]
    public sealed class LocalInteractionReference
    {
        #region Fields

        [Tooltip("Whether an interaction was chosen in the local menu.")]
        public bool Assigned;
        [Tooltip("Type of the selected interaction on this object.")]
        public InteractionTemplateKind Kind;
        [Tooltip("Name shown on the selected interaction.")]
        public string Name = string.Empty;
        [Tooltip("Index among interactions of the same type and name.")]
        [Range(0, 100)]
        public int Occurrence;
        [Tooltip("Optional dialogue step. Leave empty to wait for the full interaction.")]
        public DialogueStepReference Step = new DialogueStepReference();

        #endregion

        #region Properties

        /// <summary>Whether the saved choice has a supported interaction type and index.</summary>
        public bool IsValid => Assigned && Kind is >= InteractionTemplateKind.Hover and <= InteractionTemplateKind.TemporaryWeapon
            && Name != null && Occurrence >= 0;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Finds the interaction chosen on this object.</summary>
        /// <param name="owner">Object that should contain the selected interaction.</param>
        /// <returns>The matching component, or null when the saved choice cannot be found.</returns>
        public ObjectInteraction Resolve(GameObject owner)
        {
            // Count only components with the chosen type and name.
            if (owner == null || !IsValid)
                return null;
            int occurrence = 0;
            foreach (ObjectInteraction candidate in owner.GetComponents<ObjectInteraction>())
                if (InteractionTemplateKinds.Of(candidate) == Kind && candidate.InteractionName == Name && occurrence++ == Occurrence)
                    return candidate;
            return null;
        }

        /// <summary>Saves the selected component as a local lookup that can travel with a prefab or preset.</summary>
        /// <param name="source">Component selected from the same object.</param>
        /// <returns>The saved choice, or an unassigned reference for an unsupported component.</returns>
        public static LocalInteractionReference Capture(ObjectInteraction source)
        {
            if (source == null || InteractionTemplateKinds.Of(source) is not InteractionTemplateKind kind)
                return new LocalInteractionReference();
            LocalInteractionReference reference = new LocalInteractionReference { Assigned = true, Kind = kind, Name = source.InteractionName };
            // Save the number of matching components before the selected one.
            foreach (ObjectInteraction candidate in source.GetComponents<ObjectInteraction>())
            {
                if (candidate == source)
                    break;
                if (InteractionTemplateKinds.Of(candidate) == kind && candidate.InteractionName == reference.Name)
                    reference.Occurrence++;
            }
            return reference;
        }

        #endregion

        #endregion
    }
}
