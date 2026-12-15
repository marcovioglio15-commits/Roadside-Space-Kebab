using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Prepares the inactive child that holds items before a spawn or assembly activates them.</summary>
    internal static class InteractionStagingAuthoring
    {
        #region Methods

        #region Prefab Setup

        /// <summary>Finds or adds the interaction's staging child and leaves it inactive.</summary>
        /// <param name="feature">Assembly station or spawn card with a staging field.</param>
        /// <param name="name">Name for a new staging child.</param>
        /// <param name="recordUndo">True to record the change in the prefab's Undo group.</param>
        internal static void Prepare(ObjectInteraction feature, string name, bool recordUndo = true)
        {
            using SerializedObject data = new SerializedObject(feature);
            SerializedProperty property = data.FindProperty("staging");
            Transform staging = property.objectReferenceValue as Transform;
            // The card needs an inactive child under its own transform.
            if (staging == null || staging == feature.transform || !staging.IsChildOf(feature.transform))
            {
                GameObject created = new GameObject(name);
                if (recordUndo)
                {
                    Undo.RegisterCreatedObjectUndo(created, "Create interaction staging");
                    Undo.SetTransformParent(created.transform, feature.transform, "Parent interaction staging");
                }
                else
                    created.transform.SetParent(feature.transform, false);
                staging = created.transform;
                staging.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                property.objectReferenceValue = staging;
                if (recordUndo)
                    data.ApplyModifiedProperties();
                else
                    data.ApplyModifiedPropertiesWithoutUndo();
            }
            if (!staging.gameObject.activeSelf)
                return;
            if (recordUndo)
                Undo.RecordObject(staging.gameObject, "Prepare interaction staging");
            staging.gameObject.SetActive(false);
        }

        #endregion

        #endregion
    }
}
