using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Stores where the project scan found a field so it can be reopened later.</summary>
    [Serializable]
    internal sealed class ObjectFlagField
    {
        #region State

        [Tooltip("Path of the asset or scene containing the field.")]
        [UnityEngine.SerializeField]
        internal string AssetPath;
        [Tooltip("ID of the object or component that owns the field.")]
        [UnityEngine.SerializeField]
        internal string OwnerId;
        [Tooltip("Serialized path of the field within that owner.")]
        [UnityEngine.SerializeField]
        internal string PropertyPath;
        [Tooltip("Object and component name shown in the scan.")]
        [UnityEngine.SerializeField]
        internal string Root;
        [Tooltip("Field label shown in the scan.")]
        [UnityEngine.SerializeField]
        internal string Label;
        [Tooltip("Read flags from the preset's stored values.")]
        [UnityEngine.SerializeField]
        internal bool Portable;
        [Tooltip("Whether the field holds a list of flags.")]
        [UnityEngine.SerializeField]
        internal bool Multiple;
        [Tooltip("Whether the scan found a flag field or another broken reference.")]
        [UnityEngine.SerializeField]
        internal bool IsFlag;
        [Tooltip("Flags found in this field when it was scanned.")]
        [UnityEngine.SerializeField]
        internal ObjectFlag[] Flags;
        [Tooltip("Number of missing references or empty slots counted by the scan.")]
        [UnityEngine.SerializeField]
        internal int Missing;
        [Tooltip("Saved hash used to check whether the field has changed since the scan.")]
        [SerializeField]
        internal string ContentHash;

        [NonSerialized]
        private string key;

        #endregion
        #region Properties

        /// <summary>Identifies the owner for scans or edits that group its fields.</summary>
        internal string OwnerKey => AssetPath + ":" + OwnerId;
        /// <summary>Identifies this field across scans and draft edits.</summary>
        internal string Key => key ??= OwnerKey + ":" + PropertyPath;
        /// <summary>Shows the asset, owner, and field path in reports.</summary>
        internal string Location => AssetPath + " / " + Root + " / " + Label + " (" + PropertyPath + ")";

        #endregion
        #region Methods
        #region Capture

        /// <summary>Saves the field location, contents, and scan labels while the owner is loaded.</summary>
        /// <param name="assetPath">Asset or scene path.</param>
        /// <param name="owner">Object or component being scanned.</param>
        /// <param name="property">Field found on the owner.</param>
        /// <param name="portable">Whether the field uses stored preset values.</param>
        /// <param name="isFlag">Whether this is a flag field.</param>
        /// <param name="emptySlots">Whether empty array slots should count as missing.</param>
        internal ObjectFlagField(string assetPath, UnityEngine.Object owner, SerializedProperty property, bool portable, bool isFlag, bool emptySlots)
        {
            AssetPath = assetPath;
            OwnerId = ObjectFlagAssetAccess.Id(owner);
            PropertyPath = property.propertyPath;
            Root = ObjectFlagLabels.Root(owner, assetPath);
            Label = ObjectFlagLabels.Path(property, portable);
            Portable = portable;
            IsFlag = isFlag;
            Multiple = portable ? property.FindPropertyRelative("Array").boolValue : property.isArray;
            Flags = ObjectFlagStorage.Read(property, portable).ToArray();
            Missing = ObjectFlagStorage.Missing(property, portable, emptySlots);
            ContentHash = property.contentHash.ToString();
        }

        #endregion
        #region Resolution

        /// <summary>Reopens the original owner and field for a read or edit.</summary>
        /// <param name="action">Callback run on the loaded owner and field.</param>
        /// <param name="write">Whether to save changes made by the callback.</param>
        /// <returns>True when the original owner and property still exist.</returns>
        internal bool Visit(Func<UnityEngine.Object, SerializedProperty, bool> action, bool write = false)
        {
            bool found = false;
            ObjectFlagAssetAccess.Visit(AssetPath, owner =>
            {
                // IDs and serialized paths keep edits attached to the original field.
                if (ObjectFlagAssetAccess.Id(owner) != OwnerId)
                    return false;
                using SerializedObject data = new SerializedObject(owner);
                SerializedProperty property = data.FindProperty(PropertyPath);
                if (property == null)
                    return false;
                found = true;
                return action(owner, property);
            }, write);
            return found;
        }

        /// <summary>Checks that a flag choice still applies to the field currently on disk or in the scene.</summary>
        /// <param name="property">Current serialized field.</param>
        /// <param name="expected">Membership captured when the editor opened.</param>
        /// <returns>True when the same flag is present in every slot and the count matches.</returns>
        internal bool Matches(SerializedProperty property, ObjectFlag[] expected)
        {
            List<ObjectFlag> current = ObjectFlagStorage.Read(property, Portable);
            if (current.Count != expected.Length)
                return false;
            for (int index = 0; index < current.Count; index++)
                if (current[index] != expected[index])
                    return false;
            return true;
        }

        #endregion
        #endregion
    }
}
