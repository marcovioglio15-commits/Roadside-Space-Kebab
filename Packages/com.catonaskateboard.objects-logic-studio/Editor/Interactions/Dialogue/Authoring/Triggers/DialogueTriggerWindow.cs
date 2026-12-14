using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits a dialogue trigger in its own Apply and Discard window.</summary>
    public sealed class DialogueTriggerWindow : StudioAssetWindow
    {
        #region Serialized Fields

        [Header("Context")]
        [Tooltip("Available Orders settings used to list orders and check the trigger.")]
        [SerializeReference]
        private OrderSettings orders;
        [Tooltip("Object that supplies local interactions for the trigger.")]
        [SerializeField]
        private GameObject destination;

        #endregion

        #region Properties

        /// <summary>Asset type accepted by this window.</summary>
        protected override Type AssetType => typeof(DialogueTriggerPreset);

        #endregion

        #region Methods

        #region Window

        /// <summary>Opens the trigger with the context of the object that will use it.</summary>
        /// <param name="trigger">Shared trigger preset.</param>
        /// <param name="context">Available Orders settings for the menus, if any.</param>
        /// <param name="destination">Object supplying local triggers, if known.</param>
        public static void Open(DialogueTriggerPreset trigger, OrderSettings context = null, GameObject destination = null)
        {
            DialogueTriggerWindow window = GetWindow<DialogueTriggerWindow>("Dialogue Trigger");
            // Keep the context that belongs to any unsaved edits already in the window.
            if (!window.hasUnsavedChanges)
            {
                window.orders = context != null ? ObjectWorkspace.Copy(context) : null;
                window.destination = destination;
            }
            window.Select(trigger);
        }

        /// <summary>Draws the trigger fields with the order and object choices for this draft.</summary>
        /// <param name="editor">Inspector for the trigger draft.</param>
        protected override void DrawInspector(UnityEditor.Editor editor)
        {
            ((DialogueTriggerEditor)editor).Draw(orders, destination);
        }

        /// <summary>Checks the trigger settings and any required local interaction before Apply.</summary>
        /// <param name="proposal">Trigger draft to check.</param>
        /// <param name="issue">First setting or interaction to fix.</param>
        /// <returns>True if the trigger can be saved.</returns>
        protected override bool Validate(ScriptableObject proposal, out string issue)
        {
            DialogueTriggerPreset trigger = (DialogueTriggerPreset)proposal;
            return trigger.TryValidate(orders, orders != null || destination != null, out issue)
                && trigger.TryValidateDestination(destination, out issue);
        }

        #endregion

        #endregion
    }

    /// <summary>Draws the fields used by the selected trigger type.</summary>
    [CustomEditor(typeof(DialogueTriggerPreset))]
    internal sealed class DialogueTriggerEditor : UnityEditor.Editor
    {
        #region Methods

        #region Drawing

        /// <summary>Opens the trigger window from an asset and draws the fields on its draft.</summary>
        public override void OnInspectorGUI()
        {
            if (EditorUtility.IsPersistent(target))
            {
                if (StudioButton.Draw(new GUIContent("Open Trigger", "Edit this trigger in its own window.")))
                    DialogueTriggerWindow.Open((DialogueTriggerPreset)target);
                return;
            }
            Draw(null, null);
        }

        /// <summary>Draws the trigger type and the settings it uses.</summary>
        /// <param name="orders">Available Orders settings for the consumption picker, if present.</param>
        /// <param name="destination">Object for which this trigger is being edited.</param>
        internal void Draw(OrderSettings orders, GameObject destination)
        {
            serializedObject.Update();
            SerializedProperty type = serializedObject.FindProperty("Type");
            DrawType(type, destination);
            switch ((DialogueTrigger)type.enumValueIndex)
            {
                case DialogueTrigger.InputAction:
                    StudioFieldGUI.PropertyField(serializedObject.FindProperty("Action"));
                    DrawRange();
                    break;
                case DialogueTrigger.Proximity:
                    DrawRange();
                    break;
                case DialogueTrigger.Consumption:
                    DialogueConsumptionControls.Draw(serializedObject.FindProperty("Consumption"), "Filter Consumption",
                        orders?.Catalog, orders, destination);
                    break;
                case DialogueTrigger.Contact:
                    SerializedProperty contact = serializedObject.FindProperty("Contact");
                    HoverControls.Field(contact, "Source", "Contact Source");
                    SerializedProperty flags = contact.FindPropertyRelative("Flags");
                    ObjectFlagSelector.Draw(flags, new GUIContent("Accepted Flags", flags.tooltip));
                    if (flags.arraySize > 1)
                        HoverControls.Field(contact, "Match");
                    break;
            }
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>Lists trigger types supported by the destination object.</summary>
        /// <param name="type">Serialized trigger type.</param>
        /// <param name="destination">Known destination, or null for a standalone preset.</param>
        private static void DrawType(SerializedProperty type, GameObject destination)
        {
            // Leave an incompatible saved trigger visible so it can be replaced.
            if (destination == null || ObjectEject.SupportsDialogueTrigger(destination))
            {
                StudioFieldGUI.PropertyField(type);
                return;
            }
            string[] choices = type.enumDisplayNames;
            int current = type.enumValueIndex;
            int ejection = (int)DialogueTrigger.Ejection;
            if (current == ejection)
                choices[ejection] = "Ejection (Requires Self-Ejection)";
            else
            {
                List<string> options = new List<string>(choices);
                options.RemoveAt(ejection);
                choices = options.ToArray();
            }
            int index = current > ejection ? current - 1 : current;
            int selected = StudioFieldGUI.Popup(StudioFieldMenu.Value(type, new GUIContent("Type", type.tooltip)), index, choices);
            if (current != ejection && selected >= ejection)
                selected++;
            if (selected != current)
                type.enumValueIndex = selected;
        }

        /// <summary>Shows range sliders only when the entry overrides the dialogue's range.</summary>
        private void DrawRange()
        {
            SerializedProperty range = serializedObject.FindProperty("OverrideRange");
            StudioFieldGUI.PropertyField(range);
            if (!range.boolValue)
                return;
            StudioFieldGUI.PropertyField(serializedObject.FindProperty("Distance"));
            StudioFieldGUI.PropertyField(serializedObject.FindProperty("ExitDistance"));
        }

        #endregion

        #endregion
    }
}
