using TMPro;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Prepares the extra text rows that an Order Board reuses during Play.</summary>
    internal static class OrderBoardTextAuthoring
    {
        #region Methods
        #region Text Setup

        /// <summary>Prepares the requested number of rows for each assigned slot.</summary>
        /// <param name="board">Scene or prefab board being edited.</param>
        internal static void Prepare(OrderBoard board)
        {
            // The rows belong to the saved scene or prefab.
            if (Application.isPlaying)
                return;
            using SerializedObject data = new SerializedObject(board);
            int count = board.ParagraphCapacity;
            if (count < 1 || count > 33)
            {
                Debug.LogWarning("Choose a paragraph capacity between 1 and 33 before preparing the board.", board);
                return;
            }
            SerializedProperty slots = data.FindProperty("slots");
            for (int index = 0; index < slots.arraySize; index++)
                if (slots.GetArrayElementAtIndex(index).objectReferenceValue is TMP_Text slot)
                    Prepare(slot, count);
        }

        /// <summary>Copies the slot's text settings to any missing child rows.</summary>
        /// <param name="slot">Main text object for this board slot.</param>
        /// <param name="count">Number of extra rows to prepare.</param>
        private static void Prepare(TMP_Text slot, int count)
        {
            OrderBoardText presenter = slot.GetComponent<OrderBoardText>();
            if (presenter == null)
                presenter = Undo.AddComponent<OrderBoardText>(slot.gameObject);
            using SerializedObject data = new SerializedObject(presenter);
            SerializedProperty paragraphs = data.FindProperty("paragraphs");
            // Keep any extra rows already prepared for the slot.
            int previousCount = paragraphs.arraySize;
            if (previousCount < count)
            {
                paragraphs.arraySize = count;
                for (int index = previousCount; index < count; index++)
                    paragraphs.GetArrayElementAtIndex(index).objectReferenceValue = null;
            }
            // Fill gaps and check that existing rows use their own renderer.
            for (int index = 0; index < paragraphs.arraySize; index++)
            {
                if (paragraphs.GetArrayElementAtIndex(index).objectReferenceValue is TMP_Text existing)
                {
                    Repair(existing);
                    continue;
                }
                GameObject child = new GameObject("Order Paragraph " + (index + 1), typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(child, "Prepare Order Text");
                child.transform.SetParent(slot.transform, false);
                TMP_Text text = (TMP_Text)Undo.AddComponent(child, slot is TextMeshProUGUI ? typeof(TextMeshProUGUI) : typeof(TextMeshPro));
                EditorUtility.CopySerialized(slot, text);
                Repair(text);
                text.text = string.Empty;
                text.enabled = true;
                text.raycastTarget = false;
                text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0f, 1f);
                text.rectTransform.pivot = new Vector2(0f, 1f);
                text.rectTransform.sizeDelta = slot.rectTransform.rect.size;
                text.rectTransform.anchoredPosition = Vector2.zero;
                child.SetActive(false);
                paragraphs.GetArrayElementAtIndex(index).objectReferenceValue = text;
            }
            data.ApplyModifiedProperties();
            EditorUtility.SetDirty(presenter);
        }

        /// <summary>Fixes a copied row's renderer and font material.</summary>
        /// <param name="text">Existing or newly copied board paragraph.</param>
        internal static void Repair(TMP_Text text)
        {
            // TMP copy can leave the row pointing to the original slot's renderer.
            using SerializedObject data = new SerializedObject(text);
            SerializedProperty renderer = data.FindProperty("m_renderer");
            if (renderer != null)
                renderer.objectReferenceValue = text.GetComponent<Renderer>();
            data.ApplyModifiedProperties();
            if (text.font == null || text.fontSharedMaterial != null && text.fontSharedMaterial.mainTexture == text.font.atlasTexture)
                return;
            // Use the selected font's material if the copied one uses another atlas.
            Undo.RecordObject(text, "Repair Order Font Material");
            text.fontSharedMaterial = text.font.material;
            EditorUtility.SetDirty(text);
            PrefabUtility.RecordPrefabInstancePropertyModifications(text);
        }

        #endregion
        #endregion
    }
}
