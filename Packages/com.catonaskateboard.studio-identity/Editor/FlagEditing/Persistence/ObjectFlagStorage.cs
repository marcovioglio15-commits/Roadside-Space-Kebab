using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Reads and edits flags in Unity fields and Objects Logic Studio presets.</summary>
    internal static class ObjectFlagStorage
    {
        #region Methods
        #region Discovery

        /// <summary>Recognizes flag fields, including empty arrays, during a project scan.</summary>
        /// <param name="property">Field the scan is checking.</param>
        /// <param name="portable">Whether the flag is stored as a preset value.</param>
        /// <returns>True for one flag or a flag list.</returns>
        internal static bool IsFlag(SerializedProperty property, out bool portable)
        {
            // An empty preset list needs the original field type because it has no entries to check.
            portable = ObjectFlagProject.IsPortableValue(property)
                && (property.FindPropertyRelative("Array").boolValue ? PortableArray(property)
                    : FlagType(property.FindPropertyRelative("TypeName").stringValue));
            return portable || property.propertyType == SerializedPropertyType.ObjectReference
                && (FlagType(property.type) || property.objectReferenceValue is ObjectFlag)
                || property.isArray && property.propertyType != SerializedPropertyType.String
                && FlagType(property.arrayElementType);
        }

        /// <summary>Checks the Unity type names used for Object Flag references.</summary>
        /// <param name="type">Unity's serialized scalar or array-element type.</param>
        /// <returns>True only for an ObjectFlag reference.</returns>
        private static bool FlagType(string type)
        {
            return type is "ObjectFlag" or "PPtr<$ObjectFlag>" or "PPtr<ObjectFlag>";
        }

        /// <summary>Checks whether a preset list stores flags.</summary>
        /// <param name="property">Preset array value to check.</param>
        /// <returns>True when the first entry or original field type identifies a flag list.</returns>
        private static bool PortableArray(SerializedProperty property)
        {
            SerializedProperty children = property.FindPropertyRelative("Children");
            if (children.arraySize > 0)
            {
                SerializedProperty first = children.GetArrayElementAtIndex(0);
                if (ObjectFlagProject.IsPortableValue(first) && !first.FindPropertyRelative("Array").boolValue
                    && FlagType(first.FindPropertyRelative("TypeName").stringValue))
                    return true;
            }
            return ObjectFlagProject.PortableArrayPredicate?.Invoke(property) ?? false;
        }

        /// <summary>Distinguishes a broken asset reference from a field left empty.</summary>
        /// <param name="property">Object reference to inspect.</param>
        /// <returns>True when the stored reference no longer resolves.</returns>
        internal static bool Broken(SerializedProperty property)
        {
            // A deleted flag can still be loaded, so check that it belongs to the Asset Database.
            if (property == null || property.propertyType != SerializedPropertyType.ObjectReference || property.name == "m_Script")
                return false;
            return property.objectReferenceValue == null ? EntityId.ToULong(property.objectReferenceEntityIdValue) != 0UL
                : property.objectReferenceValue is ObjectFlag flag && !AssetDatabase.Contains(flag);
        }

        /// <summary>Finds the asset field inside a preset link.</summary>
        /// <param name="value">Preset value that holds the link.</param>
        /// <returns>The asset reference property, if present.</returns>
        private static SerializedProperty Asset(SerializedProperty value)
        {
            return value?.FindPropertyRelative("Link.Asset");
        }

        /// <summary>Finds the reference property to restore from an Undo snapshot.</summary>
        /// <param name="property">Flag scalar or complete array.</param>
        /// <param name="portable">Whether the flag is stored in a preset link.</param>
        /// <param name="index">Array slot, ignored for scalar fields.</param>
        /// <returns>The actual serialized asset reference.</returns>
        internal static SerializedProperty Reference(SerializedProperty property, bool portable, int index)
        {
            bool multiple = portable ? property.FindPropertyRelative("Array").boolValue : property.isArray;
            SerializedProperty value = multiple ? (portable ? property.FindPropertyRelative("Children") : property).GetArrayElementAtIndex(index) : property;
            return portable ? Asset(value) : value;
        }

        /// <summary>Checks whether a preset link is broken or was saved as missing.</summary>
        /// <param name="value">Preset value to check.</param>
        /// <returns>True for a missing slot, broken reference, or link marked missing.</returns>
        private static bool MissingLink(SerializedProperty value)
        {
            // A missing managed entry has no asset field to inspect.
            SerializedProperty reference = Asset(value);
            return reference == null || Broken(reference) || value.FindPropertyRelative("Link.External").boolValue
                && value.FindPropertyRelative("Link.SourceGuid").stringValue.StartsWith("missing:", StringComparison.Ordinal);
        }

        /// <summary>Updates the asset reference, file ID, and GUID stored in a preset link.</summary>
        /// <param name="value">Preset value receiving the flag.</param>
        /// <param name="flag">Flag to save, or null to clear the link.</param>
        private static void SetLink(SerializedProperty value, ObjectFlag flag)
        {
            SerializedProperty link = value.FindPropertyRelative("Link");
            link.FindPropertyRelative("Asset").objectReferenceValue = flag;
            link.FindPropertyRelative("Local").boolValue = false;
            link.FindPropertyRelative("External").boolValue = false;
            // Clear saved identifiers when there is no replacement flag.
            string guid = string.Empty;
            long id = 0;
            if (flag != null)
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(flag, out guid, out id);
            link.FindPropertyRelative("SourceGuid").stringValue = guid;
            link.FindPropertyRelative("FileId").longValue = id;
            link.FindPropertyRelative("TypeName").stringValue = flag != null ? typeof(ObjectFlag).AssemblyQualifiedName : string.Empty;
        }

        #endregion
        #region Reading

        /// <summary>Reads the current flag slots in order so edits can detect outside changes.</summary>
        /// <param name="property">Unity field or preset value.</param>
        /// <param name="portable">Whether the flag is stored in a preset link.</param>
        /// <returns>The flags in slot order, with null for empty or missing entries.</returns>
        internal static List<ObjectFlag> Read(SerializedProperty property, bool portable)
        {
            List<ObjectFlag> flags = new List<ObjectFlag>();
            bool multiple = portable ? property.FindPropertyRelative("Array").boolValue : property.isArray;
            if (!multiple)
                flags.Add(Value(portable ? Asset(property) : property));
            else
            {
                SerializedProperty array = portable ? property.FindPropertyRelative("Children") : property;
                for (int index = 0; index < array.arraySize; index++)
                    flags.Add(Value(portable ? Asset(array.GetArrayElementAtIndex(index)) : array.GetArrayElementAtIndex(index)));
            }
            return flags;
        }

        /// <summary>Gets the flag asset referenced by one slot.</summary>
        /// <param name="reference">Serialized asset reference.</param>
        /// <returns>The saved flag, or null if the slot is empty or broken.</returns>
        private static ObjectFlag Value(SerializedProperty reference)
        {
            return reference == null || Broken(reference) ? null : reference.objectReferenceValue as ObjectFlag;
        }

        /// <summary>Counts broken references and, when requested, empty list slots.</summary>
        /// <param name="property">Selection to inspect.</param>
        /// <param name="portable">Whether the selection is stored in a preset.</param>
        /// <param name="emptySlots">Whether empty flag-array entries are included.</param>
        /// <returns>The number of invalid entries.</returns>
        internal static int Missing(SerializedProperty property, bool portable, bool emptySlots)
        {
            // A single field left empty is valid. Only flag lists can opt into counting empty slots.
            bool multiple = portable ? property.FindPropertyRelative("Array").boolValue : property.isArray;
            if (!multiple)
                return (portable ? MissingLink(property) : Broken(property)) ? 1 : 0;
            SerializedProperty array = portable ? property.FindPropertyRelative("Children") : property;
            int count = 0;
            for (int index = 0; index < array.arraySize; index++)
            {
                SerializedProperty reference = portable ? Asset(array.GetArrayElementAtIndex(index)) : array.GetArrayElementAtIndex(index);
                if ((portable ? MissingLink(array.GetArrayElementAtIndex(index)) : Broken(reference)) || emptySlots && reference?.objectReferenceValue == null)
                    count++;
            }
            return count;
        }

        #endregion
        #region Writing

        /// <summary>Writes a replacement selection to a Unity field or preset.</summary>
        /// <param name="property">Current destination field.</param>
        /// <param name="portable">Whether to write preset links instead of direct references.</param>
        /// <param name="flags">New selection.</param>
        internal static void Write(SerializedProperty property, bool portable, IReadOnlyList<ObjectFlag> flags)
        {
            bool multiple = portable ? property.FindPropertyRelative("Array").boolValue : property.isArray;
            if (!multiple)
            {
                if (portable)
                    SetLink(property, flags.Count > 0 ? flags[0] : null);
                else
                    property.objectReferenceValue = flags.Count > 0 ? flags[0] : null;
                return;
            }
            // Preset lists need the provider to build their entry objects.
            SerializedProperty array = portable ? property.FindPropertyRelative("Children") : property;
            if (portable && ObjectFlagProject.PortableValueFactory == null)
                throw new InvalidOperationException("The portable preset editor is unavailable.");
            array.arraySize = flags.Count;
            for (int index = 0; index < flags.Count; index++)
                if (portable)
                    array.GetArrayElementAtIndex(index).managedReferenceValue = ObjectFlagProject.PortableValueFactory(flags[index], index);
                else
                    array.GetArrayElementAtIndex(index).objectReferenceValue = flags[index];
        }

        /// <summary>Clears broken references or removes references to flags queued for deletion.</summary>
        /// <param name="property">Current selection or broken scalar reference.</param>
        /// <param name="portable">Whether the field uses preset links.</param>
        /// <param name="remove">Flags being deleted. Null cleans up broken references instead.</param>
        /// <param name="emptySlots">Whether validation removes empty array slots.</param>
        /// <returns>Number of references removed.</returns>
        internal static int Clean(SerializedProperty property, bool portable, HashSet<ObjectFlag> remove, bool emptySlots)
        {
            bool multiple = portable ? property.FindPropertyRelative("Array").boolValue : property.isArray;
            SerializedProperty array = portable && multiple ? property.FindPropertyRelative("Children") : property;
            int removed = 0;
            // Work backwards so deleting a slot cannot shift the next slot to check.
            for (int index = multiple ? array.arraySize - 1 : 0; index >= 0; index--)
            {
                SerializedProperty value = multiple ? array.GetArrayElementAtIndex(index) : property;
                SerializedProperty reference = portable ? Asset(value) : value;
                bool matches = remove != null ? reference?.objectReferenceValue is ObjectFlag flag && remove.Contains(flag)
                    : (portable ? MissingLink(value) : Broken(reference)) || multiple && emptySlots && reference?.objectReferenceValue == null;
                if (!matches)
                    continue;
                if (reference != null)
                    reference.objectReferenceValue = null;
                if (portable && !multiple)
                    SetLink(value, null);
                if (multiple)
                {
                    if (portable)
                        value.managedReferenceValue = null;
                    array.DeleteArrayElementAtIndex(index);
                }
                removed++;
            }
            return removed;
        }

        #endregion
        #endregion
    }
}
