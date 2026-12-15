using CatOnASkateboard.StudioIdentity;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows an item's consumption state and recorded flag counts during Play.</summary>
    [CustomEditor(typeof(ObjectItem))]
    internal sealed class ObjectItemEditor : UnityEditor.Editor
    {
        #region Methods

        #region Inspector

        /// <summary>Shows the flags and unit counts recorded on this item after consumption.</summary>
        public override void OnInspectorGUI()
        {
            using ObjectStudioFieldLayout layout = new ObjectStudioFieldLayout(205f);
            ObjectItem item = (ObjectItem)target;
            EditorGUILayout.LabelField("Contact uses this item's flags and the colliders it owns.", EditorStyles.wordWrappedMiniLabel);
            if (!Application.isPlaying)
                return;
            EditorGUILayout.LabelField(item.IsConsumed ? "Consumed" : "Available", EditorStyles.boldLabel);
            if (item.ConsumedFlags.Count == 0)
                EditorGUILayout.LabelField("No consumed items.", EditorStyles.miniLabel);
            foreach (KeyValuePair<ObjectFlag, int> receipt in item.ConsumedFlags)
                EditorGUILayout.LabelField(new GUIContent(receipt.Key != null ? receipt.Key.DisplayName : "Missing Flag", "Flag and unit count recorded when this item consumed another."),
                    new GUIContent(receipt.Value.ToString()));
        }

        #endregion

        #endregion
    }
}
