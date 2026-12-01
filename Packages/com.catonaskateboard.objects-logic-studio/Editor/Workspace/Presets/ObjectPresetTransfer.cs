using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shares portable component and group imports between the master and interaction batch tools.</summary>
    internal static class ObjectPresetTransfer
    {
        #region Methods
        #region Transfer

        /// <summary>Writes the selected fields of a portable snapshot using the destination hierarchy.</summary>
        /// <param name="preset">Complete component snapshot.</param>
        /// <param name="target">Compatible component receiving the values.</param>
        /// <param name="root">Hierarchy used for local references.</param>
        /// <param name="resolve">Resolves portable references in the caller's scope.</param>
        /// <param name="allowMissing">Allows a preview to collect unresolved links.</param>
        /// <param name="overrides">Paths owned by group presets or destination-specific bindings.</param>
        internal static void Write(ObjectComponentPreset preset, Component target, Transform root,
            Func<ObjectPresetLink, UnityEngine.Object> resolve, bool allowMissing, ISet<string> overrides)
        {
            using SerializedObject data = new SerializedObject(target);
            foreach (ObjectPresetValue field in preset.Fields)
                using (SerializedProperty property = data.FindProperty(field.Name))
                    field.Apply(property, root, resolve, allowMissing, overrides);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Applies settings groups through the same typed draft adapters used by Single Prefab.</summary>
        /// <param name="groups">Portable group assets for the interaction.</param>
        /// <param name="target">Interaction receiving the group settings.</param>
        /// <param name="include">Optional group selection in the master preview.</param>
        /// <param name="resolve">Resolves links in the destination hierarchy.</param>
        /// <param name="allowMissing">Allows preview to collect unresolved links.</param>
        /// <param name="recordUndo">Records native Undo for a live prefab stage.</param>
        internal static void Groups(IEnumerable<ObjectGroupPreset> groups, ObjectInteraction target, Predicate<ObjectGroupPreset> include,
            Func<ObjectPresetLink, UnityEngine.Object> resolve, bool allowMissing, bool recordUndo)
        {
            ObjectWorkspace document = ObjectPresetCapture.Document(target);
            try
            {
                foreach (ObjectGroupPreset group in groups)
                {
                    if (group == null)
                        throw new InvalidOperationException("A settings group preset is missing.");
                    if (include == null || include(group))
                        ObjectGroupPresetStore.Import(group, document, group.Group, resolve, allowMissing, recordUndo);
                }
                switch (target)
                {
                    case ObjectHover hover:
                        ObjectWorkspaceSession.ApplyHover(document, hover, recordUndo);
                        break;
                    case ObjectSingleInteraction:
                        document.Single.Apply(target.gameObject, recordUndo, recordUndo);
                        break;
                    case ObjectExtendedInteraction:
                        document.Extended.Apply(target.gameObject, recordUndo, recordUndo);
                        break;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(document);
            }
        }

        #endregion
        #endregion
    }
}
