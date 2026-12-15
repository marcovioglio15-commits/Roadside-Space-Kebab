using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Copies saved component fields and prepares drafts and samples for preset editing.</summary>
    internal static class ObjectPresetCapture
    {
        #region Methods

        #region Components

        /// <summary>Copies a component's settings into a preset with local references.</summary>
        /// <param name="component">Configured component.</param>
        /// <param name="root">Prefab root used to record local links.</param>
        /// <returns>Complete settings with exact serialized types.</returns>
        internal static ObjectComponentPreset Component(Component component, Transform root)
        {
            List<ObjectPresetValue> fields = new List<ObjectPresetValue>();
            using SerializedObject data = new SerializedObject(component);
            using SerializedProperty property = data.GetIterator();
            if (property.Next(true))
                do
                {
                    // Copy settings and enabled state. Unity and the destination handle generated fields.
                    if (property.name.StartsWith("m_", StringComparison.Ordinal) && property.name != "m_Enabled"
                        || property.name is "completionBindings" or "sceneIdentity")
                        continue;
                    fields.Add(ObjectPresetValue.Capture(property, root));
                }
                while (property.Next(false));
            return new ObjectComponentPreset { TypeName = component.GetType().AssemblyQualifiedName, Fields = fields.ToArray() };
        }

        /// <summary>Creates a temporary workspace draft for the selected card.</summary>
        /// <param name="feature">Card that supplies the starting settings.</param>
        /// <returns>Editor draft that the caller releases after use.</returns>
        internal static ObjectWorkspace Document(ObjectInteraction feature)
        {
            ObjectWorkspace document = ScriptableObject.CreateInstance<ObjectWorkspace>();
            document.Target.SetPreview(feature.gameObject);
            document.Navigation.SelectedId = ObjectWorkspaceTarget.FileId(feature);
            switch (feature)
            {
                case ObjectHover hover:
                    document.Category = ObjectInteractionCategory.Hover;
                    document.Target.InteractionIndex = Array.IndexOf(hover.GetComponents<ObjectHover>(), hover);
                    document.HasBinding = true;
                    document.Draft = ObjectWorkspace.Copy(hover.Configuration);
                    document.Baseline = ObjectWorkspace.Copy(document.Draft);
                    document.Binding = HoverBindingDraft.Capture(hover);
                    document.OriginalBinding = ObjectWorkspace.Copy(document.Binding);
                    break;
                case ObjectSingleInteraction single:
                    document.Category = ObjectInteractionCategory.SingleInteraction;
                    document.Single.Select(single);
                    break;
                case ObjectExtendedInteraction extended:
                    document.Category = ObjectInteractionCategory.MultipleInteraction;
                    document.Extended.Select(extended);
                    break;
            }
            return document;
        }

        #endregion

        #region Preview

        /// <summary>Creates an inactive editor sample for previewing and checking preset edits.</summary>
        /// <param name="source">Optional source object; null creates an empty preview root.</param>
        /// <returns>Hidden, inactive sample that the caller releases after use.</returns>
        internal static GameObject Preview(GameObject source)
        {
            GameObject staging = new GameObject("Object preset preview") { hideFlags = ObjectWorkspace.DraftFlags };
            staging.SetActive(false);
            if (source == null)
                return staging;
            // Clone under an inactive parent so its components stay disabled while being set up.
            GameObject preview = UnityEngine.Object.Instantiate(source, staging.transform, false);
            preview.name = source.name;
            preview.SetActive(false);
            preview.hideFlags = ObjectWorkspace.DraftFlags;
            preview.transform.SetParent(null, false);
            UnityEngine.Object.DestroyImmediate(staging);
            ObjectPreviewIdentity.Register(preview);
            return preview;
        }

        #endregion

        #endregion
    }
}
