using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows the settings for drawing, revealing and timing a customer's orders.</summary>
    internal static class OrderControls
    {
        #region Methods
        #region Drawing

        /// <summary>Draws Available Orders in the current prefab or preset.</summary>
        /// <param name="settings">Order settings in the draft.</param>
        /// <param name="owner">Prefab object that owns the interaction.</param>
        /// <param name="sections">Foldouts in the current workspace.</param>
        internal static void Draw(SerializedProperty settings, GameObject owner, ObjectStudioSections sections)
        {
            if (sections.Draw("Order Board & Reveal", "Where orders appear and when to show them.", settings,
                "Board", "WaitForCompletion", "CompletionSource", "CompletionStep"))
                using (new StudioIndentScope())
                {
                    if (ObjectGroupScope.Allows(settings.FindPropertyRelative("Board")))
                        OrderBoardBinding.Draw(settings.FindPropertyRelative("Board"));
                    if (ObjectGroupScope.Allows(settings.FindPropertyRelative("WaitForCompletion")))
                        Completion(settings, owner);
                }
            if (sections.Draw("Order Delivery Feedback", "What to mark when a delivery matches no dish or ingredient.", settings, "MarkAllWithoutIngredientMatch"))
                using (new StudioIndentScope())
                    HoverControls.Field(settings, "MarkAllWithoutIngredientMatch", "Mark All With No Match");
            // A catalog with its own pools supplies its own draw mode.
            bool fallbackSelection = UsesFallbackSelection(settings);
            string[] selectionFields = fallbackSelection
                ? new[] { "RandomDrawUnits", "DrawUnitRange", "DrawCount", "Selection" }
                : new[] { "RandomDrawUnits", "DrawUnitRange", "DrawCount" };
            if (sections.Draw("Order Selection", "How many order units to draw and how to pick them.", settings, selectionFields))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "RandomDrawUnits");
                    HoverControls.Field(settings, settings.FindPropertyRelative("RandomDrawUnits").boolValue ? "DrawUnitRange" : "DrawCount", "Draw Units");
                    if (fallbackSelection)
                        HoverControls.Field(settings, "Selection");
                }
            if (sections.Draw("Order Catalog", "Default catalog and any catalogs used for specific spawns.", settings, "Catalog", "UseSpawnCatalogs", "SpawnCatalogs"))
                using (new StudioIndentScope())
                {
                    Catalog(settings.FindPropertyRelative("Catalog"));
                    SpawnCatalogs(settings);
                }
            if (sections.Draw("Order Timer", "Clock that starts when the first ticket appears.", settings,
                "UseTimer", "TimerLabel", "TimerTenths", "KeepTimerResult"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "UseTimer", "Enabled");
                    if (settings.FindPropertyRelative("UseTimer").boolValue)
                        SurfaceInteractionControls.Fields(settings, "TimerLabel", "TimerTenths", "KeepTimerResult");
                }
        }

        /// <summary>Shows the catalog rules for individual spawns when enabled.</summary>
        /// <param name="settings">Available Orders settings in the draft.</param>
        private static void SpawnCatalogs(SerializedProperty settings)
        {
            HoverControls.Field(settings, "UseSpawnCatalogs");
            if (settings.FindPropertyRelative("UseSpawnCatalogs").boolValue)
            {
                SerializedProperty rules = settings.FindPropertyRelative("SpawnCatalogs");
                for (int index = 0; index < rules.arraySize; index++)
                {
                    SerializedProperty rule = rules.GetArrayElementAtIndex(index);
                    if (StudioArrayGUI.Header(rules, index, new GUIContent("Spawn Catalog " + (index + 1), rules.tooltip)))
                        break;
                    if (!rule.isExpanded)
                        continue;
                    using StudioIndentScope indent = new StudioIndentScope();
                    HoverControls.Field(rule, "Match");
                    HoverControls.Field(rule, "Spawn");
                    Catalog(rule.FindPropertyRelative("Catalog"));
                }
                StudioArrayGUI.Add(rules, "Add Spawn Catalog", () => new OrderSpawnCatalog());
            }
        }

        /// <summary>Checks if any catalog can use the draw mode set on Available Orders.</summary>
        /// <param name="settings">Order settings with the default catalog and spawn overrides.</param>
        /// <returns>True if the draw mode field should be shown.</returns>
        private static bool UsesFallbackSelection(SerializedProperty settings)
        {
            // Check the default first, then any enabled spawn overrides.
            if (UsesFallbackSelection((OrderCatalog)settings.FindPropertyRelative("Catalog").objectReferenceValue))
                return true;
            if (!settings.FindPropertyRelative("UseSpawnCatalogs").boolValue)
                return false;
            SerializedProperty rules = settings.FindPropertyRelative("SpawnCatalogs");
            for (int index = 0; index < rules.arraySize; index++)
                if (UsesFallbackSelection((OrderCatalog)rules.GetArrayElementAtIndex(index).FindPropertyRelative("Catalog").objectReferenceValue))
                    return true;
            return false;
        }

        /// <summary>Checks if a catalog needs the draw mode from Available Orders.</summary>
        /// <param name="catalog">Default or spawn-specific catalog.</param>
        /// <returns>True when the catalog is missing or has no pools.</returns>
        private static bool UsesFallbackSelection(OrderCatalog catalog)
        {
            return catalog == null || catalog.Pools == null || catalog.Pools.Length == 0;
        }

        /// <summary>Shows the catalog field with buttons to create or open its asset.</summary>
        /// <param name="property">Catalog reference in the draft.</param>
        private static void Catalog(SerializedProperty property)
        {
            StudioFieldGUI.PropertyField(property);
            OrderCatalog catalog = (OrderCatalog)property.objectReferenceValue;
            using (new StudioButton.RowScope())
            {
                using (new EditorGUI.DisabledScope(catalog == null))
                    if (StudioButton.Draw(new GUIContent("Edit Catalog", "Open the catalog in its own window.")))
                        OrderCatalogWindow.Open(catalog);
                if (StudioButton.Draw(new GUIContent("New Catalog", "Create an order catalog and select it here.")))
                    Create(property);
            }
        }

        /// <summary>Picks the local interaction and optional dialogue step that reveal the board.</summary>
        /// <param name="settings">Available Orders settings in the draft.</param>
        /// <param name="owner">Applied object, or null for a preset.</param>
        private static void Completion(SerializedProperty settings, GameObject owner)
        {
            HoverControls.Field(settings, "WaitForCompletion");
            if (!settings.FindPropertyRelative("WaitForCompletion").boolValue)
                return;
            ObjectWorkspace workspace = settings.serializedObject.targetObject as ObjectWorkspace;
            owner = owner != null ? owner : HierarchyPathMenu.Source(settings, true);
            SerializedProperty selection = workspace != null ? settings.serializedObject.FindProperty("Extended.Draft.OrdersCompletionId")
                : settings.FindPropertyRelative("CompletionSource");
            ObjectInteraction current = workspace != null ? workspace.Extended.Draft.ResolveOrders(owner).CompletionSource
                : (ObjectInteraction)selection.objectReferenceValue;
            string label = current != null ? current.InteractionName : "Select Interaction";
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("After Completion", "Show the orders when this interaction reaches the chosen step or completes."));
            Rect rect = field.GetRect(EditorGUIUtility.singleLineHeight);
            StudioFieldMenu.Context(rect, selection);
            using StudioFieldColors colors = new StudioFieldColors(rect, StudioFieldColors.Key(selection));
            rect = field.ValueRect(rect);
            using EditorGUI.DisabledScope unavailable = new EditorGUI.DisabledScope(owner == null);
            bool open = GUI.Button(rect, label, EditorStyles.popup);
            SerializedProperty step = settings.FindPropertyRelative("CompletionStep");
            DialogueStepControls.Draw(step, current);
            if (!open)
                return;
            // Look up local cards only when the picker is opened.
            UnityEngine.Object target = selection.serializedObject.targetObject;
            string path = selection.propertyPath;
            string stepPath = step.propertyPath;
            System.Func<bool> guard = StudioFieldMenu.Guard(target, path);
            GenericMenu menu = new GenericMenu { allowDuplicateNames = true };
            foreach (ObjectInteraction candidate in owner.GetComponents<ObjectInteraction>())
            {
                if (candidate is ObjectAvailableOrders or ObjectInteractionUnlock)
                    continue;
                long identity = ObjectWorkspaceTarget.FileId(candidate);
                menu.AddItem(new GUIContent(candidate.InteractionName), candidate == current, () =>
                {
                    if (!guard())
                        return;
                    using SerializedObject data = new SerializedObject(target);
                    SerializedProperty field = data.FindProperty(path);
                    if (workspace != null)
                        field.longValue = identity;
                    else
                        field.objectReferenceValue = candidate;
                    // A checkpoint belongs to its source dialogue.
                    if (candidate != current)
                        data.FindProperty(stepPath).boxedValue = new DialogueStepReference();
                    data.ApplyModifiedProperties();
                    StudioFieldMenu.Notify(target);
                });
            }
            menu.DropDown(rect);
        }

        /// <summary>Creates an empty catalog, assigns it to the draft and opens its editor.</summary>
        /// <param name="property">Draft field that receives the new catalog.</param>
        private static void Create(SerializedProperty property)
        {
            string path = EditorUtility.SaveFilePanelInProject("New Order Catalog", "Order Catalog", "asset", "Choose where to save the catalog.");
            if (string.IsNullOrEmpty(path))
                return;
            OrderCatalog catalog = ScriptableObject.CreateInstance<OrderCatalog>();
            AssetDatabase.CreateAsset(catalog, AssetDatabase.GenerateUniqueAssetPath(path));
            Undo.RegisterCreatedObjectUndo(catalog, "Create Order Catalog");
            property.objectReferenceValue = catalog;
            OrderCatalogWindow.Open(catalog);
        }

        #endregion
        #endregion
    }
}
