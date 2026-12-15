using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Refreshes the group data used by contact rules before Play, builds and after source imports.</summary>
    internal sealed class InteractionGroupBuild : AssetPostprocessor, IPreprocessBuildWithReport
    {
        #region State

        private static bool queued;

        #endregion

        #region Properties

        /// <summary>Build order for preparing contact groups before project content is packed.</summary>
        public int callbackOrder => -100;

        #endregion

        #region Methods

        #region Boundaries

        /// <summary>Refreshes prepared groups when entering Play Mode.</summary>
        /// <param name="options">Play Mode reload options reported by Unity.</param>
        [InitializeOnEnterPlayMode]
        private static void EnterPlay(EnterPlayModeOptions options)
        {
            CompileAll();
        }

        /// <summary>Refreshes prepared groups before Unity builds the player.</summary>
        /// <param name="report">Build report for the current build.</param>
        public void OnPreprocessBuild(BuildReport report)
        {
            CompileAll();
        }

        /// <summary>Queues one refresh when a group or reusable contact rule is imported.</summary>
        /// <param name="imported">Imported asset paths.</param>
        /// <param name="deleted">Deleted asset paths.</param>
        /// <param name="moved">New asset paths.</param>
        /// <param name="previous">Previous paths of moved assets.</param>
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] previous)
        {
            if (queued || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            // Rebuild after importing a group preset or a reusable contact rule.
            if (!Array.Exists(imported, path => AssetDatabase.GetMainAssetTypeAtPath(path) is Type type
                && (type == typeof(ObjectGroupPreset) || type == typeof(ContactModificationDefinition))))
                return;
            queued = true;
            EditorApplication.delayCall += CompileQueued;
        }

        /// <summary>Runs one delayed rebuild for the imports that queued it.</summary>
        private static void CompileQueued()
        {
            queued = false;
            CompileAll();
        }

        /// <summary>Rebuilds runtime data for all contact definitions and saves the ones that changed.</summary>
        internal static void CompileAll()
        {
            // Compile both participants' changes. Save only when their generated data differs.
            foreach (string guid in AssetDatabase.FindAssets("t:ContactModificationDefinition"))
            {
                ContactModificationDefinition definition = AssetDatabase.LoadAssetAtPath<ContactModificationDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (definition?.Settings == null)
                    continue;
                string before = EditorJsonUtility.ToJson(definition);
                Compile(definition.Settings.Self?.Interactions);
                Compile(definition.Settings.Other?.Interactions);
                if (before == EditorJsonUtility.ToJson(definition))
                    continue;
                EditorUtility.SetDirty(definition);
                AssetDatabase.SaveAssetIfDirty(definition);
            }
        }

        /// <summary>Prepares group data and warnings for one participant's operations.</summary>
        /// <param name="changes">Operations for one contact participant.</param>
        private static void Compile(InteractionChangeSettings[] changes)
        {
            if (changes == null)
                return;
            foreach (InteractionChangeSettings change in changes)
                if (change != null)
                    InteractionGroupCompiler.Compile(change);
        }

        #endregion

        #endregion
    }
}
