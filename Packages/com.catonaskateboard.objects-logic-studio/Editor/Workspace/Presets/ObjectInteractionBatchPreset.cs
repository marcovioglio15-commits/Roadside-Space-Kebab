using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Imports a matching Studio preset into isolated prefab contents using portable references.</summary>
    internal static class ObjectInteractionBatchPreset
    {
        #region Methods
        #region Compatibility

        /// <summary>Identifies Studio assets that can configure the selected interaction type.</summary>
        /// <param name="preset">Dragged or selected settings asset.</param>
        /// <param name="type">Exact destination interaction type.</param>
        /// <returns>True when the preset has a matching settings schema.</returns>
        internal static bool Matches(ScriptableObject preset, Type type)
        {
            return preset switch
            {
                ObjectInteractionPreset interaction when !string.IsNullOrEmpty(interaction.Configuration?.TypeName)
                    => Type.GetType(interaction.Configuration.TypeName, false) == type,
                ObjectGroupPreset group => group.Group?.TypeName == type.FullName,
                _ => false
            };
        }

        #endregion
        #region Import

        /// <summary>Copies the preset and validates it before the isolated prefab can be saved.</summary>
        /// <param name="preset">Common asset selected for the batch.</param>
        /// <param name="target">Exact destination component.</param>
        /// <param name="path">Destination asset used for generated bindings.</param>
        internal static void Apply(ScriptableObject preset, ObjectInteraction target, string path)
        {
            if (!Matches(preset, target.GetType()))
                throw new InvalidOperationException("Choose a compatible interaction or settings-group preset.");
            Transform root = target.transform.root;
            ObjectInteractionPreset full = preset as ObjectInteractionPreset;
            ObjectMasterPreset master = full != null ? AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GetAssetPath(full)) as ObjectMasterPreset : null;
            long sourceId = master != null ? Array.Find(master.Interactions, entry => entry.Preset == full)?.SourceId ?? 0 : 0;
            Func<ObjectPresetLink, UnityEngine.Object> resolve = link => link.Local && sourceId != 0 && link.FileId == sourceId
                ? target : link.Resolve(root);
            // Generated dependencies belong to the destination prefab and are prepared locally after import.
            if (full != null)
            {
                HashSet<string> overrides = ObjectPresetPaths.Overrides(full, target);
                overrides.UnionWith(new[] { "completionBindings", "staging", "transition", "renderers", "prefabId", "sceneIdentity" });
                ObjectPresetTransfer.Write(full.Configuration, target, root, resolve, false, overrides);
                ObjectPresetTransfer.Groups(full.Groups, target, null, resolve, false, false);
            }
            else
                ObjectPresetTransfer.Groups(new[] { (ObjectGroupPreset)preset }, target, null, resolve, false, false);
            Prepare(target, path);
            if (!ObjectFieldBatch.Validate(target, out string warning) || !ObjectFieldBatch.ValidatePrepared(target, out warning))
                throw new InvalidOperationException(target.InteractionName + ": " + warning);
        }

        /// <summary>Prepares required prefab-local dependencies without writing other project assets.</summary>
        /// <param name="feature">Newly added or imported interaction.</param>
        /// <param name="path">Prefab asset receiving the interaction.</param>
        internal static void Prepare(ObjectInteraction feature, string path)
        {
            switch (feature)
            {
                case ObjectAssemblyStation station:
                    InteractionStagingAuthoring.Prepare(station, "Assembly Staging", false);
                    break;
                case ObjectOutline outline:
                    OutlineAuthoring.Collect(outline, false);
                    break;
                case ObjectSpawnManager manager when manager.Settings != null:
                    if (manager.Settings.Mode == SpawnManagementMode.DayFlow || manager.Settings.Animation.Enabled)
                        InteractionStagingAuthoring.Prepare(manager, "Spawn Staging", false);
                    if (manager.Settings.Mode == SpawnManagementMode.DayFlow)
                        SpawnFlowAuthoring.Prepare(manager, false);
                    break;
                case ObjectDegradation degradation:
                    using (SerializedObject data = new SerializedObject(degradation))
                    {
                        data.FindProperty("prefabId").stringValue = AssetDatabase.AssetPathToGUID(path);
                        data.ApplyModifiedPropertiesWithoutUndo();
                    }
                    break;
            }
        }

        #endregion
        #endregion
    }
}
