using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the default tree and any overrides for individual spawn counts.</summary>
    internal static class DialogueTreeControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the default tree and opens the spawn rules when enabled.</summary>
        /// <param name="settings">Dialogue card settings in the draft.</param>
        internal static void Draw(SerializedProperty settings)
        {
            // All trees use the local interaction and order choices from this object.
            GameObject destination = settings.serializedObject.targetObject switch
            {
                ObjectWorkspace workspace => workspace.Target.Resolve(),
                Component component => component.gameObject,
                _ => null
            };
            OrderSettings orders = destination != null ? destination.GetComponent<ObjectAvailableOrders>()?.Settings : null;
            Tree(settings.FindPropertyRelative("Tree"), orders, destination);
            HoverControls.Field(settings, "UseSpawnTrees");
            if (!settings.FindPropertyRelative("UseSpawnTrees").boolValue)
                return;
            SerializedProperty rules = settings.FindPropertyRelative("SpawnTrees");
            for (int index = 0; index < rules.arraySize; index++)
            {
                SerializedProperty rule = rules.GetArrayElementAtIndex(index);
                if (StudioArrayGUI.Header(rules, index, new GUIContent("Spawn Variant " + (index + 1), rules.tooltip)))
                    break;
                if (!rule.isExpanded)
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                HoverControls.Field(rule, "Match");
                HoverControls.Field(rule, "Spawn");
                Tree(rule.FindPropertyRelative("Tree"), orders, destination);
            }
            StudioArrayGUI.Add(rules, "Add Spawn Tree", () => new DialogueSpawnTree());
        }

        /// <summary>Draws a tree field with buttons to open or create its graph.</summary>
        /// <param name="property">Tree reference in the draft.</param>
        /// <param name="orders">Available Orders settings for the pickers, if any.</param>
        /// <param name="destination">Object that supplies local triggers, if known.</param>
        private static void Tree(SerializedProperty property, OrderSettings orders, GameObject destination)
        {
            StudioFieldGUI.PropertyField(property);
            using StudioButton.RowScope row = new StudioButton.RowScope();
            using (new EditorGUI.DisabledScope(property.objectReferenceValue == null))
                if (StudioButton.Draw(new GUIContent("Open Tree", "Open the blocks and connections in the graph window.")))
                    DialogueTreeWindow.Open((DialogueTree)property.objectReferenceValue, orders, destination);
            if (!StudioButton.Draw(new GUIContent("New Tree", "Create a dialogue tree and assign it here.")))
                return;
            string path = EditorUtility.SaveFilePanelInProject("New Dialogue Tree", "Dialogue Tree", "asset", "Choose where to save the dialogue tree.");
            if (string.IsNullOrEmpty(path))
                return;
            DialogueTree tree = ScriptableObject.CreateInstance<DialogueTree>();
            DialogueGraphEdits.Initialize(tree);
            AssetDatabase.CreateAsset(tree, AssetDatabase.GenerateUniqueAssetPath(path));
            Undo.RegisterCreatedObjectUndo(tree, "Create Dialogue Tree");
            property.objectReferenceValue = tree;
            DialogueTreeWindow.Open(tree, orders, destination);
        }

        #endregion

        #endregion
    }
}
