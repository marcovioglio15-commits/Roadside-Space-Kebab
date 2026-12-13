using CatOnASkateboard.StudioIdentity;
using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Changes the item's flags when a selected interaction event succeeds.</summary>
    [Serializable]
    public sealed class InteractionFlagChange
    {
        #region Fields

        [Header("Flag Change")]
        [Tooltip("Enable the flag change for the selected interaction event.")]
        public bool Enabled;
        [Tooltip("Flag used by the operation. Clear applies to the whole item and needs no flag.")]
        public ObjectFlag Flag;
        [Tooltip("Replace, add, remove or toggle a flag, or clear all flags on this item.")]
        public ObjectFlagOperation Operation;
        [Tooltip("Apply when the interaction starts successfully or completes.")]
        public InteractionMoment Moment = InteractionMoment.Completed;

        #endregion

        #region State

        [NonSerialized]
        private bool reported;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the event, flag and target used by an enabled change.</summary>
        /// <param name="owner">Object used to validate the flag through its configured identity.</param>
        /// <param name="warning">Receives an undefined flag or unsupported event.</param>
        /// <returns>True when the optional change can be applied.</returns>
        public bool TryValidate(GameObject owner, out string warning)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            if (Moment is not (InteractionMoment.Started or InteractionMoment.Completed))
            {
                warning = "Choose an existing project flag and a valid flag-change event.";
                return false;
            }
            return TryValidateFlag(owner, Flag, out warning, Operation);
        }

        /// <summary>Checks that the owner or contact target has an identity and the operation has its required flag.</summary>
        /// <param name="owner">Object used for membership validation.</param>
        /// <param name="flag">Proposed project flag.</param>
        /// <param name="warning">Receives a missing owner or undefined flag.</param>
        /// <param name="operation">Flag operation. Clear accepts an empty flag reference.</param>
        /// <returns>True if the identity, operation and required flag are valid.</returns>
        internal static bool TryValidateFlag(GameObject owner, ObjectFlag flag, out string warning, ObjectFlagOperation operation = ObjectFlagOperation.Replace)
        {
            warning = "Assign an Object Identity and a valid flag operation to the target.";
            if (owner == null || owner.GetComponent<ObjectIdentity>() == null || !ObjectFlagRules.IsValidOperation(operation))
                return false;
            if (operation != ObjectFlagOperation.Clear && (flag == null || !flag.TryValidate(out warning)))
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion

        #region Application

        /// <summary>Applies the change for the matching event and reports a repeated failure once.</summary>
        /// <param name="owner">Owning item root receiving the flag.</param>
        /// <param name="moment">Lifecycle boundary reached by the interaction.</param>
        internal void Apply(GameObject owner, InteractionMoment moment)
        {
            if (!Enabled || moment != Moment)
                return;
            if (!TryApplyFlag(owner, Flag, out string warning, Operation))
            {
                if (!reported)
                    Debug.LogWarning(warning, owner);
                reported = true;
                return;
            }
            reported = false;
        }

        /// <summary>Validates the flag operation and applies it to the target's active identity.</summary>
        /// <param name="owner">Item root receiving the flag.</param>
        /// <param name="flag">New flag from the project catalog.</param>
        /// <param name="warning">Receives an invalid target or flag.</param>
        /// <param name="operation">Membership operation applied at this boundary.</param>
        /// <returns>True if the change was accepted in Play.</returns>
        internal static bool TryApplyFlag(GameObject owner, ObjectFlag flag, out string warning, ObjectFlagOperation operation = ObjectFlagOperation.Replace)
        {
            return TryValidateFlag(owner, flag, out warning, operation)
                && owner.GetComponent<ObjectIdentity>().Change(flag, operation);
        }

        #endregion

        #endregion
    }
}
