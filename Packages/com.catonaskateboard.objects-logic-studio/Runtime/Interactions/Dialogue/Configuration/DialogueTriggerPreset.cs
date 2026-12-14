using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Saves a dialogue entry trigger for reuse across graphs.</summary>
    [CreateAssetMenu(menuName = "Objects Logic Studio/Dialogue Trigger Preset")]
    public sealed class DialogueTriggerPreset : ScriptableObject
    {
        #region Fields

        [Header("Trigger")]
        [Tooltip("Event that starts this entry. Contact checks collisions or spray hits. Ejection needs Self-Ejection.")]
        public DialogueTrigger Type;
        [Tooltip("Button for Input Action entries. Leave it empty to use Start Action from Dialogue.")]
        public InputActionReference Action;
        [Tooltip("Checks order progress or the amount of an item, group or sauce used.")]
        public DialogueConsumptionFilter Consumption = new DialogueConsumptionFilter();
        [Tooltip("Select which collisions and spray hits can start this entry.")]
        public DialogueContactFilter Contact = new DialogueContactFilter();
        [Tooltip("Use this entry's distances for Proximity or Input Action.")]
        public bool OverrideRange;
        [Tooltip("Farthest distance in metres at which the entry can start.")]
        [Range(0.1f, 20f)]
        public float Distance = 3f;
        [Tooltip("Distance in metres beyond which the dialogue closes. Use at least the start distance.")]
        [Range(0.1f, 25f)]
        public float ExitDistance = 4f;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the fields used by the selected trigger.</summary>
        /// <param name="orders">Available Orders settings on the destination, if present.</param>
        /// <param name="bound">True when the preset has a destination object.</param>
        /// <param name="warning">First trigger setting to fix, or an empty string when valid.</param>
        /// <returns>True if the trigger is ready to use.</returns>
        public bool TryValidate(OrderSettings orders, bool bound, out string warning)
        {
            warning = "Choose a supported dialogue trigger.";
            if (Type is not (DialogueTrigger.Proximity or DialogueTrigger.InputAction or DialogueTrigger.Consumption
                or DialogueTrigger.SpawnArrival or DialogueTrigger.OnEnter or DialogueTrigger.Ejection or DialogueTrigger.Contact))
                return false;
            // Only player-triggered entries can use their own range.
            warning = "Range needs finite positive distances; Exit Distance must be at least Distance.";
            if (OverrideRange && (Type is DialogueTrigger.Proximity or DialogueTrigger.InputAction)
                && (!InteractionValues.Positive(Distance) || !InteractionValues.Positive(ExitDistance) || ExitDistance < Distance))
                return false;
            warning = "Choose a Button action for this trigger.";
            if (Type == DialogueTrigger.InputAction && Action != null && Action.action is not { type: InputActionType.Button })
                return false;
            warning = "Configure the Consumption trigger.";
            if (Type == DialogueTrigger.Consumption && (Consumption == null || !Consumption.TryValidate(orders, out warning, !bound)))
                return false;
            warning = "Configure the Contact trigger.";
            if (Type == DialogueTrigger.Contact && (Contact == null || !Contact.TryValidate(out warning)))
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks that an Ejection entry has self-ejection on the destination object.</summary>
        /// <param name="destination">Object receiving this trigger, or null for a portable preset.</param>
        /// <param name="warning">Missing self-ejection warning, or an empty string when valid.</param>
        /// <returns>True when the preset can be used on this object.</returns>
        internal bool TryValidateDestination(GameObject destination, out string warning)
        {
            warning = string.Empty;
            if (Type == DialogueTrigger.Ejection && destination != null && !ObjectEject.SupportsDialogueTrigger(destination))
                warning = "Ejection requires Self-Ejection on this object.";
            return warning.Length == 0;
        }

        #endregion

        #endregion
    }
}
