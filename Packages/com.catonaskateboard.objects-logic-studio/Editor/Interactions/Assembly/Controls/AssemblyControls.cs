using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using CatOnASkateboard.StudioIdentity;
using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the table, recipe, magnet and interaction requirements in Object Assemble.</summary>
    internal static class AssemblyControls
    {
        #region State

        private static readonly InteractionChoiceCatalog choices = new InteractionChoiceCatalog();
        private static readonly System.Collections.Generic.HashSet<ObjectFlag> ingredientFlags = new System.Collections.Generic.HashSet<ObjectFlag>();

        #endregion

        #region Methods

        #region Catalog

        /// <summary>Updates the list of cards the edited product can link to.</summary>
        /// <param name="target">Prefab branch being edited.</param>
        internal static void Refresh(GameObject target)
        {
            choices.Refresh(target, true);
        }

        #endregion

        #region Table

        /// <summary>Shows the recipe link, output pose and settings used by the selected trigger.</summary>
        /// <param name="settings">Table draft or preset.</param>
        /// <param name="sections">Saved foldout state.</param>
        internal static void DrawStation(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (!sections.Draw("Assembly Table", "Choose the product prefab and where it appears on the table.", settings))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            SerializedProperty prefab = settings.FindPropertyRelative("ProductPrefab");
            if (ObjectGroupScope.Allows(prefab))
                prefab.objectReferenceValue = StudioGUI.ObjectField(StudioFieldMenu.Value(prefab, new GUIContent("Product Prefab", prefab.tooltip)),
                    prefab.objectReferenceValue, typeof(GameObject), false);
            HoverControls.Field(settings, "Trigger");
            if (settings.FindPropertyRelative("Trigger").enumValueIndex == (int)AssemblyStationTrigger.InputAction)
            {
                HoverControls.Field(settings, "Distance");
                HoverControls.Field(settings, "RequireSight");
                if (settings.FindPropertyRelative("RequireSight").boolValue)
                    HoverControls.Field(settings, "Obstacles");
                HoverControls.Field(settings, "AcceptReturnedProduct");
            }
            else
            {
                if (settings.FindPropertyRelative("Trigger").enumValueIndex == (int)AssemblyStationTrigger.IngredientContact)
                    HoverControls.Field(settings, "ContactDuration");
                HoverControls.Field(settings, "ContactQueryInterval");
                HoverControls.Field(settings, "ContactTolerance");
                HoverControls.Field(settings, "IncludeTriggers");
                HoverControls.Field(settings, "IgnoreCarriedIngredients");
            }
            HoverControls.Field(settings, "OutputPosition");
            HoverControls.Field(settings, "OutputRotation");
            HoverControls.Field(settings, "AnimatePlacement");
            if (settings.FindPropertyRelative("AnimatePlacement").boolValue)
                HoverControls.Field(settings, "PlacementDuration");
        }

        #endregion

        #region Product

        /// <summary>Shows the recipe and lets selected cards run before the product is finished.</summary>
        /// <param name="draft">Product draft with the recipe and saved card IDs.</param>
        /// <param name="sections">Saved foldout state.</param>
        /// <param name="state">Workspace that owns this product draft.</param>
        internal static void DrawProduct(SerializedProperty draft, ObjectStudioSections sections, ObjectWorkspace state)
        {
            SerializedProperty settings = draft.FindPropertyRelative("Settings");
            DrawRecipe(settings, sections);
            if (sections.Draw("Product Interactions", "Cards wait for the recipe to finish unless you set a different ingredient requirement here.", draft, "Settings.WaitForNextIngredient", "Settings.InteractionRules", "TargetIds"))
                using (new StudioIndentScope())
                {
                    GameObject target = state.Target.Resolve();
                    if (target != null && target.GetComponent<ObjectGrab>() != null)
                        HoverControls.Field(settings, "WaitForNextIngredient", "Wait for Ingredient");
                    DrawRules(settings.FindPropertyRelative("InteractionRules"), draft.FindPropertyRelative("TargetIds"), state);
                }
        }

        /// <summary>Shows ingredients, magnets, price and the product's finished look.</summary>
        /// <param name="settings">Product settings waiting for Apply.</param>
        /// <param name="sections">Saved foldout state.</param>
        private static void DrawRecipe(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (sections.Draw("Recipe", "Set how many of each ingredient the recipe needs or allows.", settings, "Ingredients", "PriceEnabled", "Price"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "PriceEnabled", "Price Enabled");
                    if (settings.FindPropertyRelative("PriceEnabled").boolValue)
                        HoverControls.Field(settings, "Price");
                    if (ObjectGroupScope.Allows(settings.FindPropertyRelative("Ingredients")))
                        FlagRequirementControls.Draw(settings.FindPropertyRelative("Ingredients"), "+ Add Ingredient", true);
                }
            if (sections.Draw("Magnets", "Each ingredient takes one magnet. Use Magnet Layout to place them in the preview.", settings, "Magnets"))
                using (new StudioIndentScope())
                {
                    if (settings.serializedObject.targetObject is ObjectWorkspace workspace
                        && ObjectWorkspaceDrafts.Selected(workspace) is ObjectAssemblyProduct product
                        && StudioButton.Draw(new GUIContent("Magnet Layout", "Place ingredients in the product preview.")))
                    {
                        settings.serializedObject.ApplyModifiedProperties();
                        AssemblyPreviewWindow.Open(workspace, product);
                    }
                    DrawMagnets(settings.FindPropertyRelative("Magnets"));
                }
            RefreshIngredients(settings.FindPropertyRelative("Ingredients"));
            AssemblyFinalizationControls.Draw(settings, sections);
            SerializedProperty completed = settings.FindPropertyRelative("CompletedAppearance");
            if (sections.Draw("Completed appearance", "Change the product's look when assembly finishes.", settings, "CompletedAppearance", "HideIngredients"))
            {
                using StudioIndentScope sectionContent6 = new StudioIndentScope();
                ItemAppearanceControls.Draw(completed);
                if (completed.isExpanded && completed.FindPropertyRelative("Meshes").arraySize > 0)
                    using (new StudioIndentScope())
                        HoverControls.Field(settings, "HideIngredients");
            }
        }

        /// <summary>Shows the list of magnets that can hold ingredients on the product.</summary>
        /// <param name="magnets">Magnet list in the draft.</param>
        internal static void DrawMagnets(SerializedProperty magnets)
        {
            // Stop drawing old rows after removing a magnet.
            for (int index = 0; index < magnets.arraySize; index++)
            {
                SerializedProperty magnet = magnets.GetArrayElementAtIndex(index);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        magnet.isExpanded = StudioArrayGUI.Foldout(magnet,
                            new GUIContent((index + 1) + ". " + magnet.FindPropertyRelative("Name").stringValue, "Edit placement, accepted flags and preview."));
                        if (GUILayout.Button(new GUIContent("−", "Remove this magnet."), GUILayout.Width(28f)))
                        {
                            magnets.DeleteArrayElementAtIndex(index);
                            break;
                        }
                    }
                    if (magnet.isExpanded)
                        using (new StudioIndentScope())
                            DrawMagnet(magnet);
                }
            }
            if (StudioButton.Draw(new GUIContent("+ Add Magnet", "Add a magnet that accepts any recipe ingredient.")))
            {
                magnets.arraySize++;
                SerializedProperty magnet = magnets.GetArrayElementAtIndex(magnets.arraySize - 1);
                // Start with defaults. Growing the array can copy the previous magnet.
                magnet.boxedValue = new AssemblyMagnet { Name = "Magnet " + magnets.arraySize };
                magnet.isExpanded = true;
            }
        }

        /// <summary>Shows one magnet's pose, accepted flags and visual changes in either editor view.</summary>
        /// <param name="magnet">Magnet to edit.</param>
        internal static void DrawMagnet(SerializedProperty magnet)
        {
            HoverControls.Field(magnet, "Name");
            HoverControls.Field(magnet, "AnyIngredient");
            HoverControls.Field(magnet, "Order");
            if (!magnet.FindPropertyRelative("AnyIngredient").boolValue)
                ObjectFlagSelector.Draw(magnet.FindPropertyRelative("Flags"));
            HoverControls.Field(magnet, "Position");
            HoverControls.Field(magnet, "Rotation");
            HoverControls.Field(magnet, "Scale");
            SerializedProperty prefab = magnet.FindPropertyRelative("PreviewPrefab");
            prefab.objectReferenceValue = StudioGUI.ObjectField(StudioFieldMenu.Value(prefab, new GUIContent("Preview Prefab", prefab.tooltip)),
                prefab.objectReferenceValue, typeof(GameObject), false);
            ItemAppearanceControls.Draw(magnet.FindPropertyRelative("Appearance"), true, prefab.objectReferenceValue as GameObject);
            SerializedProperty completed = magnet.FindPropertyRelative("CompletedAppearance");
            completed.isExpanded = StudioArrayGUI.Foldout(completed, new GUIContent("On Completion", completed.tooltip));
            if (completed.isExpanded)
                using (new StudioIndentScope())
                    ItemAppearanceControls.Draw(completed, true, prefab.objectReferenceValue as GameObject);
        }

        /// <summary>Lets each selected card set its own ingredient requirements.</summary>
        /// <param name="rules">List of ingredient rules for this product.</param>
        /// <param name="identities">Prefab file ID for each rule's card.</param>
        /// <param name="state">Workspace holding the draft.</param>
        private static void DrawRules(SerializedProperty rules, SerializedProperty identities, ObjectWorkspace state)
        {
            // Keep each rule and its card ID together when removing a row.
            for (int index = 0; index < rules.arraySize; index++)
            {
                SerializedProperty rule = rules.GetArrayElementAtIndex(index);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        choices.Draw(identities.GetArrayElementAtIndex(index), "Interaction");
                        if (GUILayout.Button(new GUIContent("−", "Remove this rule. The card will wait for recipe completion."), GUILayout.Width(28f)))
                        {
                            rules.DeleteArrayElementAtIndex(index);
                            identities.DeleteArrayElementAtIndex(index);
                            break;
                        }
                    }
                    DrawRuleRequirements(rule);
                }
            }
            if (StudioButton.Draw(new GUIContent("+ Configure Interaction", "Choose an interaction already configured on this product.")))
            {
                GenericMenu menu = new GenericMenu();
                long productId = state.Extended.ComponentId;
                GameObject productRoot = state.Target.Resolve();
                choices.Refresh(productRoot, true);
                choices.AddChoices(menu, state.Extended.Draft.AssemblyProduct.TargetIds,
                    (long identity) => AddRule(state, productRoot, productId, identity));
                menu.ShowAsContext();
            }
        }

        /// <summary>Shows when this card can run and which ingredients it needs.</summary>
        /// <param name="rule">Requirements for the selected card.</param>
        private static void DrawRuleRequirements(SerializedProperty rule)
        {
            HoverControls.Field(rule, "RequireComplete");
            if (!rule.FindPropertyRelative("RequireComplete").boolValue)
                HoverControls.Field(rule, "MinimumIngredients");
            EditorGUILayout.LabelField(new GUIContent("Required Ingredients", "Ingredients that must be present for this card to run."), EditorStyles.miniBoldLabel);
            FlagRequirementControls.Draw(rule.FindPropertyRelative("Ingredients"), "+ Require Recipe Ingredient", false, DrawIngredient);
        }

        /// <summary>Adds a rule if the menu still belongs to the current product.</summary>
        /// <param name="state">Workspace holding the recipe draft.</param>
        /// <param name="root">Prefab object that opened the menu.</param>
        /// <param name="productId">File ID of the product that opened the menu.</param>
        /// <param name="identity">File ID of the interaction chosen in the menu.</param>
        private static void AddRule(ObjectWorkspace state, GameObject root, long productId, long identity)
        {
            // A menu can stay open after the selected prefab or card changes.
            if (!state.Target.IsOpen || state.Target.Resolve() != root || state.Extended.Kind != ExtendedInteractionKind.AssemblyProduct
                || state.Extended.ComponentId != productId)
                return;
            AssemblyProductDraft draft = state.Extended.Draft.AssemblyProduct;
            if (Array.IndexOf(draft.TargetIds, identity) >= 0)
                return;
            Undo.RecordObject(state, "Configure product interaction");
            int index = draft.Settings.InteractionRules.Length;
            Array.Resize(ref draft.Settings.InteractionRules, index + 1);
            Array.Resize(ref draft.TargetIds, index + 1);
            draft.Settings.InteractionRules[index] = new AssemblyInteractionRule();
            draft.TargetIds[index] = identity;
            state.Persist();
        }

        /// <summary>Collects flags from every recipe row for the interaction requirements picker.</summary>
        /// <param name="recipe">Recipe ingredient list.</param>
        private static void RefreshIngredients(SerializedProperty recipe)
        {
            // Include every alternative flag a row accepts.
            ingredientFlags.Clear();
            for (int row = 0; row < recipe.arraySize; row++)
            {
                SerializedProperty flags = recipe.GetArrayElementAtIndex(row).FindPropertyRelative("Flags");
                for (int index = 0; index < flags.arraySize; index++)
                    if (flags.GetArrayElementAtIndex(index).objectReferenceValue is ObjectFlag flag)
                        ingredientFlags.Add(flag);
            }
        }

        /// <summary>Shows the flag picker and warns when the recipe no longer includes a selection.</summary>
        /// <param name="flag">Saved list of flags required by this card.</param>
        private static void DrawIngredient(SerializedProperty flag)
        {
            ObjectFlagSelector.Draw(flag, new GUIContent("Recipe Ingredient", flag.tooltip));
            for (int index = 0; index < flag.arraySize; index++)
                if (flag.GetArrayElementAtIndex(index).objectReferenceValue is ObjectFlag selected && !ingredientFlags.Contains(selected))
                {
                    EditorGUILayout.LabelField("A selected flag is not in the recipe.", EditorStyles.miniLabel);
                    break;
                }
        }

        #endregion

        #endregion
    }
}
