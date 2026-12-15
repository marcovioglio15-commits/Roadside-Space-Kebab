using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses what happens when all compatible contact magnets are occupied.</summary>
    public enum ContactMagnetOverflow { Reject, ShareNearestCompletion }

    /// <summary>Sets the contact magnet slots and how items move into them.</summary>
    [Serializable]
    public sealed class ContactMagnetSettings
    {
        #region Fields

        [Header("Lock Item With Magnets")]
        [Tooltip("Hold matching items at a magnet until the modification ends or the item is picked up.")]
        public bool Enabled;
        [Tooltip("Move items to the magnet immediately.")]
        public bool Instant;
        [Tooltip("Seconds to move and turn into the magnet pose.")]
        [Range(0.01f, 5f)]
        public float Duration = 0.35f;
        [Tooltip("Reject new items, or apply their rule beside the occupied magnet that will finish first.")]
        public ContactMagnetOverflow WhenOccupied;
        [Tooltip("Slots for items that pass both the contact rule and the magnet's flag filter.")]
        public ContactMagnet[] Magnets = Array.Empty<ContactMagnet>();
#if UNITY_EDITOR
        [Tooltip("Model shown behind the magnet layout. Leave empty to use this object.")]
        public GameObject PreviewPrefab;
#endif

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks occupied-slot behavior, move duration and magnet settings when enabled.</summary>
        /// <param name="warning">Receives the first unusable slot or timing value.</param>
        /// <returns>True when docking is disabled or ready to use.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            if (WhenOccupied is not (ContactMagnetOverflow.Reject or ContactMagnetOverflow.ShareNearestCompletion))
            {
                warning = "Choose what happens when all matching magnets are occupied.";
                return false;
            }
            if (!Instant && !InteractionValues.Positive(Duration))
                warning = "Use a positive magnet move duration.";
            else if (Magnets == null || Magnets.Length == 0)
                warning = "Add at least one contact magnet.";
            else
                for (int index = 0; index < Magnets.Length; index++)
                {
                    warning = "Remove the empty slot or add a contact magnet.";
                    if (Magnets[index] != null && Magnets[index].TryValidate(out warning))
                        continue;
                    warning = $"Contact magnet {index + 1}. {warning}";
                    return false;
                }
            return warning.Length == 0;
        }

        #endregion
        #endregion
    }

    /// <summary>Stores a magnet's local pose, priority and accepted flags.</summary>
    [Serializable]
    public sealed class ContactMagnet
    {
        #region Fields

        [Header("Magnet")]
        [Tooltip("Name shown in the magnet layout and Scene view.")]
        public string Name = "Magnet";
        [Tooltip("Accept any item already allowed by a contact modification.")]
        public bool AnyItem = true;
        [Tooltip("Allow an item with any of these flags when Any Item is off.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Higher priority wins among free matching magnets. Occupied magnets check completion time first.")]
        [Range(-100, 100)]
        public int Priority;
        [Tooltip("Where to place the item pivot, relative to this object.")]
        public Vector3 Position;
        [Tooltip("Item rotation relative to this modifying object, in degrees.")]
        public Vector3 Rotation;
#if UNITY_EDITOR
        [Tooltip("Optional model to show at this magnet in the layout editor.")]
        public GameObject PreviewPrefab;
#endif

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks the pose and any flags the magnet requires.</summary>
        /// <param name="warning">Receives the invalid pose or missing flag selection.</param>
        /// <returns>True when this slot can accept an item.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Enter valid numbers for position and rotation.";
            if (!InteractionValues.Finite(Position) || !InteractionValues.Finite(Rotation))
                return false;
            warning = "Select at least one existing flag or enable Any Item.";
            if (!AnyItem && (Flags == null || Flags.Length == 0 || Array.Exists(Flags, flag => flag == null)))
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}
