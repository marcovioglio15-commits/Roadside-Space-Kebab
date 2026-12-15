using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Captures a prefab object's interactions and shared settings in one master preset.</summary>
    internal static class ObjectMasterCapture
    {
        #region Methods

        #region Assets

        /// <summary>Saves the selected object and optional children as a master and its preset subassets.</summary>
        /// <param name="root">Prefab object to capture.</param>
        /// <param name="path">Path for the new asset.</param>
        /// <param name="children">Whether to include the object's children.</param>
        /// <returns>The saved master.</returns>
        internal static ObjectMasterPreset Create(GameObject root, string path, bool children)
        {
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            ObjectMasterPreset master = ScriptableObject.CreateInstance<ObjectMasterPreset>();
            ObjectWorkspaceTarget route = new ObjectWorkspaceTarget();
            route.Capture(root, 0);
            master.SourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(route.PrefabGuid));
            master.UnityVersion = Application.unityVersion;
            AssetDatabase.CreateAsset(master, path);
            try
            {
                // Save identity and item settings once for each object that has them.
                List<ObjectMasterPreset.SharedEntry> shared = new List<ObjectMasterPreset.SharedEntry>();
                Transform[] nodes = children ? root.GetComponentsInChildren<Transform>(true) : new[] { root.transform };
                foreach (Transform node in nodes)
                {
                    List<ObjectComponentPreset> components = new List<ObjectComponentPreset>();
                    if (node.TryGetComponent(out ObjectIdentity identity))
                        components.Add(ObjectPresetCapture.Component(identity, root.transform));
                    if (node.TryGetComponent(out ObjectItem item))
                        components.Add(ObjectPresetCapture.Component(item, root.transform));
                    if (components.Count == 0)
                        continue;
                    ObjectSharedPreset preset = ScriptableObject.CreateInstance<ObjectSharedPreset>();
                    preset.name = node.name + " · Shared settings";
                    preset.Components = components.ToArray();
                    AssetDatabase.AddObjectToAsset(preset, master);
                    shared.Add(new ObjectMasterPreset.SharedEntry { Path = AnimationUtility.CalculateTransformPath(node, root.transform), Preset = preset });
                }
                // Save each card with the object path and component ID used on import.
                List<ObjectMasterPreset.InteractionEntry> interactions = new List<ObjectMasterPreset.InteractionEntry>();
                foreach (Transform node in nodes)
                    foreach (ObjectInteraction feature in node.GetComponents<ObjectInteraction>())
                    {
                        ObjectInteractionPreset preset = Interaction(feature, root.transform, master);
                        interactions.Add(new ObjectMasterPreset.InteractionEntry
                        {
                            Name = feature.InteractionName, Path = AnimationUtility.CalculateTransformPath(node, root.transform),
                            SourceId = ObjectWorkspaceTarget.FileId(feature), Index = Array.IndexOf(node.GetComponents(feature.GetType()), feature), Preset = preset
                        });
                    }
                master.Shared = shared.ToArray();
                master.Interactions = interactions.ToArray();
                EditorUtility.SetDirty(master);
                AssetDatabase.SaveAssets();
                return master;
            }
            catch
            {
                // Remove the incomplete asset and its subassets if capture fails.
                AssetDatabase.DeleteAsset(path);
                throw;
            }
        }

        /// <summary>Saves a component's complete settings and a preset for each of its groups.</summary>
        /// <param name="feature">Component to capture.</param>
        /// <param name="root">Object used as the root of local links.</param>
        /// <param name="master">Master asset that holds the subassets.</param>
        /// <returns>The interaction preset linked by the master.</returns>
        private static ObjectInteractionPreset Interaction(ObjectInteraction feature, Transform root, ObjectMasterPreset master)
        {
            ObjectInteractionPreset preset = ScriptableObject.CreateInstance<ObjectInteractionPreset>();
            preset.name = feature.InteractionName;
            preset.Configuration = ObjectPresetCapture.Component(feature, root);
            AssetDatabase.AddObjectToAsset(preset, master);
            ObjectWorkspace document = ObjectPresetCapture.Document(feature);
            try
            {
                // Use the editor's group list so the master contains the same groups shown in the tool.
                using SerializedObject data = new SerializedObject(document);
                List<ObjectGroupInfo> groups = ObjectInteractionPanel.Groups(document, data);
                ObjectGroupContext context = ObjectPresetContext.Create(document, preset);
                List<ObjectGroupPreset> references = new List<ObjectGroupPreset>();
                foreach (ObjectGroupInfo group in groups)
                {
                    ObjectGroupPreset saved = ScriptableObject.CreateInstance<ObjectGroupPreset>();
                    saved.name = feature.InteractionName + " · " + group.Title;
                    saved.Group = ObjectWorkspace.Copy(group);
                    saved.Values = ObjectGroupPresetStore.Capture(document, group, root);
                    saved.Context = context;
                    AssetDatabase.AddObjectToAsset(saved, master);
                    references.Add(saved);
                }
                preset.Groups = references.ToArray();
                EditorUtility.SetDirty(preset);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(document);
            }
            return preset;
        }

        #endregion

        #endregion
    }
}
