using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws Order Board settings in the Inspector and in the board window.</summary>
    [CustomEditor(typeof(OrderBoard))]
    internal sealed class OrderBoardEditor : UnityEditor.Editor
    {
        #region Methods
        #region Drawing

        /// <summary>Shows the slot settings for the board's current display mode.</summary>
        public override void OnInspectorGUI()
        {
            using ObjectStudioFieldLayout layout = new ObjectStudioFieldLayout(160f);
            using StudioFieldRenderScope render = new StudioFieldRenderScope(ObjectNumericFields.Draw);
            serializedObject.Update();
            SerializedProperty property = serializedObject.GetIterator();
            // Use the shared controls so list items change only through add and remove.
            if (property.NextVisible(true))
                while (property.NextVisible(false))
                {
                    bool matching = serializedObject.FindProperty("mode").enumValueIndex == (int)OrderBoardMode.MatchingOrders;
                    bool objects = serializedObject.FindProperty("showSlotObjects").boolValue;
                    bool tint = objects && serializedObject.FindProperty("tintByState").boolValue;
                    bool stagger = objects && serializedObject.FindProperty("staggerSlotObjects").boolValue;
                    if (property.name == "slotObjectDelays")
                    {
                        if (stagger)
                            DrawDelays(property);
                        continue;
                    }
                    if (property.name switch
                        {
                            "orderNames" => matching,
                            "slotObjects" or "tintByState" or "staggerSlotObjects" or "newOrderSound" => objects,
                            "slotObjectDelay" => stagger,
                            "pendingTint" or "completedTint" or "incorrectTint" => tint,
                            _ => true
                        })
                        StudioFieldGUI.PropertyField(property, true);
                }
            serializedObject.ApplyModifiedProperties();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (StudioButton.Draw(new UnityEngine.GUIContent("Prepare Order Paragraphs", "Add text rows for variants and styled base orders before Play.")))
                    OrderBoardTextAuthoring.Prepare((OrderBoard)target);
        }

        /// <summary>Shows each slot's delay only when its override is on.</summary>
        /// <param name="overrides">Saved delays in the same order as the text slots.</param>
        private void DrawDelays(SerializedProperty overrides)
        {
            SerializedProperty slots = serializedObject.FindProperty("slots");
            for (int index = 0; index < slots.arraySize; index++)
            {
                SerializedProperty entry = index < overrides.arraySize ? overrides.GetArrayElementAtIndex(index) : null;
                bool current = entry != null && entry.FindPropertyRelative("Override").boolValue;
                bool selected = StudioFieldGUI.Toggle(new UnityEngine.GUIContent("Slot " + (index + 1) + " Override",
                    "Set a different reveal delay for this slot."), current);
                if (selected != current)
                {
                    // Add missing entries only after the override is edited.
                    while (overrides.arraySize <= index)
                    {
                        overrides.arraySize++;
                        overrides.GetArrayElementAtIndex(overrides.arraySize - 1).boxedValue = new OrderSlotRevealDelay();
                    }
                    entry = overrides.GetArrayElementAtIndex(index);
                    entry.FindPropertyRelative("Override").boolValue = selected;
                }
                if (selected)
                    using (new StudioIndentScope())
                        StudioFieldGUI.PropertyField(entry.FindPropertyRelative("Delay"));
            }
        }

        #endregion
        #endregion
    }
}
