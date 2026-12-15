using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Sets up and checks saved object flags in the Unity editor.</summary>
    public static class ObjectIdentityAuthoring
    {
        #region Methods

        #region Assignment

        /// <summary>Creates an identity if needed and adds this flag to its saved list.</summary>
        /// <param name="target">Object receiving the identity.</param>
        /// <param name="flag">Existing catalog definition to include.</param>
        /// <param name="undo">Record Undo for open scenes. Clear this for a prefab opened for editing in isolation.</param>
        public static void EnsureFlag(GameObject target, ObjectFlag flag, bool undo = true)
        {
            if (target == null || flag == null)
                return;
            ObjectIdentity identity = target.GetComponent<ObjectIdentity>();
            if (identity == null)
                identity = undo ? Undo.AddComponent<ObjectIdentity>(target) : target.AddComponent<ObjectIdentity>();
            if (identity.Has(flag))
                return;
            using SerializedObject data = new SerializedObject(identity);
            SerializedProperty flags = data.FindProperty("flags");
            flags.arraySize++;
            flags.GetArrayElementAtIndex(flags.arraySize - 1).objectReferenceValue = flag;
            if (undo)
                data.ApplyModifiedProperties();
            else
                data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(identity);
        }

        #endregion

        #region Discovery

        /// <summary>Finds the matching player for observer setup if exactly one active object has the flag.</summary>
        /// <param name="flag">Required player flag.</param>
        /// <returns>The single matching identity, or null for missing or ambiguous membership.</returns>
        public static ObjectIdentity FindUnique(ObjectFlag flag)
        {
            // Skip preview objects so editing a preview cannot change which player is found.
            ObjectIdentity found = null;
            if (flag == null)
                return null;
            foreach (ObjectIdentity identity in Object.FindObjectsByType<ObjectIdentity>())
                if (identity.isActiveAndEnabled && !EditorSceneManager.IsPreviewScene(identity.gameObject.scene) && identity.Has(flag))
                {
                    if (found != null)
                        return null;
                    found = identity;
                }
            return found;
        }

        /// <summary>Saves the current flag references for a later draft conflict check.</summary>
        /// <param name="target">Object whose defaults are being compared.</param>
        /// <returns>Ordered flag IDs with a marker for missing references, or an empty string if no identity exists.</returns>
        public static string Capture(GameObject target)
        {
            // Asset IDs keep the comparison stable after renaming or reopening the prefab.
            if (target == null || !target.TryGetComponent(out ObjectIdentity identity))
                return string.Empty;
            StringBuilder snapshot = new StringBuilder();
            foreach (ObjectFlag flag in identity.AuthoredFlags)
                snapshot.Append(flag != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(flag)) : "missing").Append(';');
            return snapshot.ToString();
        }

        #endregion

        #endregion
    }
}
