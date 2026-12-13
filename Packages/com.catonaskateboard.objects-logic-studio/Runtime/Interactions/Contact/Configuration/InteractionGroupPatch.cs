using System;
using System.Text;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the selected fields of an interaction group for use during contact changes.</summary>
    [Serializable]
    public sealed class InteractionGroupPatch
    {
        #region Fields

        [Header("Compiled Group")]
        [Tooltip("Interaction type that can receive this group.")]
        [HideInInspector]
        public InteractionRuntimeKind Kind;
        [Tooltip("Source group name shown in runtime warnings.")]
        [HideInInspector]
        public string Name = string.Empty;
        [Tooltip("Saved JSON pieces between object reference slots.")]
        [HideInInspector]
        public string[] Fragments = Array.Empty<string>();
        [Tooltip("Assets and local components to restore between the JSON pieces.")]
        [HideInInspector]
        public InteractionGroupReference[] References = Array.Empty<InteractionGroupReference>();

        #endregion

        #region Methods

        #region Import

        /// <summary>Checks whether the group data matches the receiving interaction type.</summary>
        /// <param name="kind">Destination interaction family.</param>
        /// <returns>True when the type matches and each reference has a place in the saved JSON.</returns>
        internal bool Accepts(InteractionRuntimeKind kind)
        {
            return kind == Kind && Fragments != null && References != null && Fragments.Length == References.Length + 1
                && !string.IsNullOrEmpty(Fragments[0]);
        }

        /// <summary>Rebuilds the group JSON with live object references and applies the saved fields.</summary>
        /// <param name="feature">Instance receiving this group.</param>
        /// <param name="warning">Receives an incompatible group or missing local slot.</param>
        /// <returns>True when the group fields were copied to the interaction.</returns>
        internal bool Apply(ObjectInteraction feature, out string warning)
        {
            warning = "Choose a matching group preset: " + Name;
            if (InteractionRuntimeCatalog.KindOf(feature) is not InteractionRuntimeKind kind || !Accepts(kind))
                return false;
            StringBuilder json = new StringBuilder(Fragments[0]);
            // Resolve every reference before writing so a missing entry leaves the target untouched.
            for (int index = 0; index < References.Length; index++)
            {
                UnityEngine.Object value = References[index].Resolve(feature.transform);
                if (value == null)
                {
                    warning = "Group " + Name + " has a missing asset or local reference on this item.";
                    return false;
                }
                string reference = JsonUtility.ToJson(new InteractionGroupObject { Value = value });
                json.Append(reference, 9, reference.Length - 10);
                json.Append(Fragments[index + 1]);
            }
            JsonUtility.FromJsonOverwrite(json.ToString(), feature);
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }

    /// <summary>Lets Unity write one live object reference into group JSON.</summary>
    [Serializable]
    internal sealed class InteractionGroupObject
    {
        #region Fields

        [Tooltip("Live object to write into one group reference slot.")]
        public UnityEngine.Object Value;

        #endregion
    }
}
