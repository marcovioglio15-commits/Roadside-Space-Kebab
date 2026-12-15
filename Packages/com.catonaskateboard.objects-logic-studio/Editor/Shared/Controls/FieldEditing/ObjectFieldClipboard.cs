using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Copies settings whose local references must be looked up on the destination prefab.</summary>
    [InitializeOnLoad]
    internal static class ObjectFieldClipboard
    {
        #region State

        private static ObjectFieldTarget clipboard;

        #endregion

        #region Methods
        #region Menu

        /// <summary>Adds a clipboard handler for fields with local prefab links.</summary>
        static ObjectFieldClipboard()
        {
            StudioFieldMenu.ClipboardMenu += Populate;
        }

        /// <summary>Adds Copy and Paste for orders, availability and assembly fields that store local links.</summary>
        /// <param name="menu">Shared context menu receiving the clipboard commands.</param>
        /// <param name="properties">Fields represented by this field, section or interaction header.</param>
        /// <returns>True if this handler supplies clipboard commands for the fields.</returns>
        private static bool Populate(GenericMenu menu, SerializedProperty[] properties)
        {
            if (properties.Length == 0 || properties[0] == null || properties[0].serializedObject.targetObject is not ObjectWorkspace state
                || !Array.Exists(properties, property => property != null
                    && (property.propertyPath.StartsWith("Extended.Draft.Unlock", StringComparison.Ordinal)
                        || property.propertyPath.StartsWith("Extended.Draft.Orders", StringComparison.Ordinal)
                        || property.propertyPath.StartsWith("Extended.Draft.AssemblyProduct", StringComparison.Ordinal))
                    && (property.propertyType == SerializedPropertyType.Generic || property.name.EndsWith("Id", StringComparison.Ordinal)
                        || property.propertyPath.Contains(".SourceIds.Array.data[") || property.propertyPath.Contains(".TargetIds.Array.data["))))
                return false;
            ObjectFieldTarget target = ObjectFieldTarget.Create(properties);
            if (target == null)
            {
                menu.AddDisabledItem(new GUIContent("Copy"));
                menu.AddDisabledItem(new GUIContent("Paste"));
                return true;
            }
            Func<bool> guard = StudioFieldMenu.Guard(state, properties[0].propertyPath);
            menu.AddItem(new GUIContent("Copy"), false, () => clipboard = target);
            if (GUI.enabled && !EditorApplication.isPlayingOrWillChangePlaymode && Compatible(clipboard, target))
            {
                ObjectFieldTarget copied = clipboard;
                menu.AddItem(new GUIContent("Paste"), false, () =>
                {
                    if (guard())
                        Paste(state, copied, target);
                });
            }
            else
                menu.AddDisabledItem(new GUIContent("Paste"));
            return true;
        }

        /// <summary>Checks that Copy and Paste selected the same fields on the same kind of card.</summary>
        /// <param name="copied">Fields and resolved values saved by Copy.</param>
        /// <param name="target">Fields selected for Paste.</param>
        /// <returns>True if Paste can try to map the references.</returns>
        private static bool Compatible(ObjectFieldTarget copied, ObjectFieldTarget target)
        {
            if (copied == null || copied.Source == null || copied.Type != target.Type || copied.Fields.Length != target.Fields.Length)
                return false;
            for (int index = 0; index < copied.Fields.Length; index++)
                if (copied.Fields[index].Path != target.Fields[index].Path)
                    return false;
            return true;
        }

        #endregion
        #region Transfer

        /// <summary>Maps the copied references and updates the destination draft if all fields can be pasted.</summary>
        /// <param name="state">Workspace that owns the destination draft.</param>
        /// <param name="copied">Copied values and the prefab they came from.</param>
        /// <param name="target">Destination field routes.</param>
        internal static void Paste(ObjectWorkspace state, ObjectFieldTarget copied, ObjectFieldTarget target)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !Compatible(copied, target))
                return;
            ObjectExtendedInteraction source = state.Extended.Resolve(state.Target.Resolve());
            if (source == null)
                return;
            ObjectFieldSnapshot snapshot = ScriptableObject.CreateInstance<ObjectFieldSnapshot>();
            try
            {
                // Try every local link on a copy before updating the destination draft.
                snapshot.Read(state, source);
                using (SerializedObject data = new SerializedObject(snapshot))
                {
                    for (int index = 0; index < copied.Fields.Length; index++)
                    {
                        string path = "Extended." + ObjectFieldWorkspace.DraftPath(source, target.Fields[index].Path, false);
                        copied.Fields[index].Value.Apply(data.FindProperty(path),
                            reference => ObjectFieldBatch.MapReference(reference, copied.Source, source));
                    }
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
                // Convert mapped local references back to the file IDs used by the draft.
                switch (source)
                {
                    case ObjectAvailableOrders:
                        snapshot.Extended.OrdersCompletionId = snapshot.Extended.Orders.CompletionSource != null
                            ? ObjectWorkspaceTarget.FileId(snapshot.Extended.Orders.CompletionSource) : 0;
                        snapshot.Extended.Orders.CompletionSource = null;
                        break;
                    case ObjectInteractionUnlock:
                        snapshot.Extended.Unlock = UnlockInteractionDraft.Capture(snapshot.Extended.Unlock.Settings);
                        break;
                    case ObjectAssemblyProduct:
                        snapshot.Extended.AssemblyProduct = AssemblyProductDraft.Capture(snapshot.Extended.AssemblyProduct.Settings);
                        break;
                }
                Undo.RecordObject(state, "Paste interaction settings");
                state.Extended.Draft = snapshot.Extended;
                state.Persist();
                StudioFieldMenu.Notify(state);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Paste was not applied: " + exception.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(snapshot);
            }
        }

        /// <summary>Finds the saved prefab card so Copy can survive closing Prefab Mode.</summary>
        /// <param name="source">Card being copied.</param>
        /// <returns>Saved card with the same file ID, or the original source if unavailable.</returns>
        internal static ObjectInteraction Persistent(ObjectInteraction source)
        {
            if (source == null || EditorUtility.IsPersistent(source))
                return source;
            long fileId = ObjectWorkspaceTarget.FileId(source);
            if (fileId == 0)
                return source;
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(source.gameObject);
            GameObject root = stage != null ? AssetDatabase.LoadAssetAtPath<GameObject>(stage.assetPath) : null;
            if (root != null)
                foreach (ObjectInteraction candidate in root.GetComponentsInChildren<ObjectInteraction>(true))
                    if (candidate.GetType() == source.GetType() && ObjectWorkspaceTarget.FileId(candidate) == fileId)
                        return candidate;
            return source;
        }

        #endregion
        #endregion
    }
}
