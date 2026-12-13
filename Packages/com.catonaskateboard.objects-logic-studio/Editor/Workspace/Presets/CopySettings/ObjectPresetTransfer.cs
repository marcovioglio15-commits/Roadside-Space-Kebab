using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Writes component settings and group presets during master import and batch edits.</summary>
    internal static class ObjectPresetTransfer
    {
        #region Methods
        #region Transfer

        /// <summary>Copies saved fields to a component and maps any local references.</summary>
        /// <param name="preset">Complete component snapshot.</param>
        /// <param name="target">Compatible component receiving the values.</param>
        /// <param name="root">Hierarchy used for local references.</param>
        /// <param name="resolve">Callback that finds references for the destination.</param>
        /// <param name="allowMissing">True if the import preview can keep unresolved links.</param>
        /// <param name="overrides">Fields to leave to group presets or generated prefab links.</param>
        internal static void Write(ObjectComponentPreset preset, Component target, Transform root,
            Func<ObjectPresetLink, UnityEngine.Object> resolve, bool allowMissing, ISet<string> overrides)
        {
            using SerializedObject data = new SerializedObject(target);
            foreach (ObjectPresetValue field in preset.Fields)
                using (SerializedProperty property = data.FindProperty(field.Name))
                    field.Apply(property, root, resolve, allowMissing, overrides);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Imports the selected groups into a card draft, then applies it to the destination.</summary>
        /// <param name="groups">Portable group assets for the interaction.</param>
        /// <param name="target">Interaction receiving the group settings.</param>
        /// <param name="include">Optional group selection in the master preview.</param>
        /// <param name="resolve">Resolves links in the destination hierarchy.</param>
        /// <param name="allowMissing">True if the import preview can keep unresolved links.</param>
        /// <param name="recordUndo">True to record changes in Undo on a live prefab stage.</param>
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
                // Save through the same card-specific paths used by Single Prefab.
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
