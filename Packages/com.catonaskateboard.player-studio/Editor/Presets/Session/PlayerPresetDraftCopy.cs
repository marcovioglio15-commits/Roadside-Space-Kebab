using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Copies pending preset edits for validation, Quick Play or Excel Exchange.</summary>
    internal static class PlayerPresetDraftCopy
    {
        #region Methods

        /// <summary>Copies visible fields to a separate preset of the same type.</summary>
        /// <param name="source">Pending fields, or null when there are no edits to copy.</param>
        /// <param name="destination">Preset that receives the copied fields.</param>
        internal static void Apply(SerializedObject source, ScriptableObject destination)
        {
            // Copy each top-level field with its nested data. Keep the destination's script link.
            if (source == null)
                return;
            using SerializedObject copy = new SerializedObject(destination);
            using SerializedProperty property = source.GetIterator();
            if (property.NextVisible(true))
                do
                    if (property.name != "m_Script")
                        copy.CopyFromSerializedProperty(property);
                while (property.NextVisible(false));
            copy.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion
    }
}
