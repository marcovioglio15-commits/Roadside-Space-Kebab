using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Creates a flag from a selector or the Studio Identity catalog.</summary>
    internal sealed class ObjectFlagCreateWindow : EditorWindow
    {
        #region State

        private string flagName = string.Empty;
        private string group = string.Empty;
        private string description = string.Empty;
        private string warning = string.Empty;
        private Action<ObjectFlag> created;
        private ObjectFlagDraftSession session;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Opens the flag form with the name and group suggested by the caller.</summary>
        /// <param name="onCreated">Callback that receives the new flag, if supplied.</param>
        /// <param name="suggested">Starting name, often from the selector search.</param>
        /// <param name="suggestedGroup">Starting group from the catalog.</param>
        /// <param name="draft">Draft to receive the new flag. Null saves it to the catalog immediately.</param>
        internal static void Open(Action<ObjectFlag> onCreated, string suggested = "", string suggestedGroup = "", ObjectFlagDraftSession draft = null)
        {
            ObjectFlagCreateWindow window = CreateInstance<ObjectFlagCreateWindow>();
            window.titleContent = new GUIContent("Create Object Flag");
            window.flagName = suggested;
            window.group = suggestedGroup;
            window.session = draft;
            window.created = onCreated;
            window.minSize = new Vector2(360f, 190f);
            window.ShowUtility();
        }

        #endregion

        #region Drawing

        /// <summary>Collects flag details and creates the flag when the user confirms.</summary>
        private void OnGUI()
        {
            flagName = StudioGUI.TextField(new GUIContent("Name", "Unique flag name shown in selectors."), flagName);
            group = StudioGUI.TextField(new GUIContent("Group", "Group used to find the flag in selectors. Optional."), group);
            description = StudioGUI.TextField(new GUIContent("Description", "Short tooltip explaining when to use this flag."), description);
            GUILayout.Space(8f);
            if (warning.Length > 0)
                EditorGUILayout.LabelField(warning, EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(flagName)))
                if (StudioButton.Draw(new GUIContent("Create Flag", session != null
                    ? "Add the flag to the draft. Apply saves it to the project."
                    : "Save the flag and select it in the field that opened this window.")))
                    try
                    {
                        // The catalog can wait for Apply. A standalone picker needs a saved asset now.
                        ObjectFlag flag = session != null ? session.Create(flagName, group, description) : ObjectFlagCatalog.Create(flagName, group, description);
                        created?.Invoke(flag);
                        Close();
                    }
                    catch (InvalidOperationException exception)
                    {
                        warning = exception.Message;
                    }
        }

        #endregion

        #endregion
    }
}
