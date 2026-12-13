using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Uses the slot's prepared text rows to lay out orders and their variants.</summary>
    [DisallowMultipleComponent]
    public sealed class OrderBoardText : MonoBehaviour
    {
        #region Fields

        [Header("Text Rows")]
        [Tooltip("TextMeshPro children prepared for variant text and base text that needs its own rows.")]
        [SerializeField]
        private TMP_Text[] paragraphs = Array.Empty<TMP_Text>();
        private TMP_Text original;
        private OrderTextStyle[] paragraphBaselines = Array.Empty<OrderTextStyle>();
        private Vector2[] paragraphSizes = Array.Empty<Vector2>();
        private Vector2[] paragraphPositions = Array.Empty<Vector2>();
        private bool originalEnabled;
        private readonly List<OrderTextParagraph> layout = new List<OrderTextParagraph>();

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Saves the text setup before any order uses this slot.</summary>
        /// <param name="slot">Main text object for plain order text.</param>
        internal void Initialize(TMP_Text slot)
        {
            // Clear a previous session if Play reused the scene.
            Restore();
            original = slot;
            originalEnabled = slot.enabled;
            paragraphBaselines = new OrderTextStyle[paragraphs.Length];
            paragraphSizes = new Vector2[paragraphs.Length];
            paragraphPositions = new Vector2[paragraphs.Length];
            // Save each row's own style and position for reuse.
            for (int index = 0; index < paragraphs.Length; index++)
                if (paragraphs[index] != null)
                {
                    paragraphBaselines[index] = OrderTextStyle.Capture(paragraphs[index]);
                    paragraphSizes[index] = paragraphs[index].rectTransform.sizeDelta;
                    paragraphPositions[index] = paragraphs[index].rectTransform.anchoredPosition;
                }
            HideParagraphs();
        }

        /// <summary>Restores the slot when the board stops using it.</summary>
        internal void Restore()
        {
            Clear();
            if (original != null)
                original.enabled = originalEnabled;
            original = null;
            paragraphBaselines = Array.Empty<OrderTextStyle>();
            paragraphSizes = Array.Empty<Vector2>();
            paragraphPositions = Array.Empty<Vector2>();
        }

        /// <summary>Hides the extra rows until another ticket needs them.</summary>
        private void HideParagraphs()
        {
            foreach (TMP_Text text in paragraphs)
                if (text != null && text.gameObject.activeSelf)
                    text.gameObject.SetActive(false);
        }

        #endregion
        #region Drawing

        /// <summary>Draws the ticket, using a separate row for each semicolon break.</summary>
        /// <param name="candidate">Order, variant or combo assigned to the slot.</param>
        /// <param name="shared">Default text style from this customer's catalog.</param>
        internal void Draw(OrderCandidate candidate, OrderTextStyle shared)
        {
            Clear();
            if (original == null)
                return;
            OrderTextStyle style = OrderTextStyle.Resolve(candidate.Entry.TextStyle, shared);
            string content = candidate.MainText;
            bool includeBase = !string.IsNullOrWhiteSpace(content);
            bool separateBase = includeBase && (style != null || content.IndexOf(';') >= 0);
            // Collect the base text and variant rows before checking the slot capacity.
            layout.Clear();
            if (separateBase)
                OrderTextParagraphs.Append(layout, content, style);
            if (candidate.Combo != null)
                foreach (OrderRecipeVariant variant in candidate.Combo)
                    OrderTextParagraphs.Append(layout, variant.Text, OrderTextStyle.Resolve(variant.TextStyle, shared));
            else if (candidate.Variant != null)
                OrderTextParagraphs.Append(layout, candidate.Variant.Text, OrderTextStyle.Resolve(candidate.Variant.TextStyle, shared));
            if (layout.Count > paragraphs.Length || Array.FindIndex(paragraphs, 0, layout.Count, text => text == null) >= 0)
            {
                Debug.LogWarning("Prepare enough Order Board paragraphs before Play for every base and variant text fragment separated by ';'.", this);
                return;
            }
            // Leave plain base text on the main text object.
            if (separateBase)
                original.enabled = false;
            float offset = includeBase && !separateBase ? original.preferredHeight : 0f;
            for (int index = 0; index < layout.Count; index++)
                Present(index, layout[index].Text, layout[index].Style, ref offset);
        }

        /// <summary>Restores the plain slot before clearing or replacing a ticket.</summary>
        internal void Clear()
        {
            HideParagraphs();
            // Restore each row's saved style and position.
            for (int index = 0; index < paragraphs.Length; index++)
            {
                if (paragraphs[index] == null)
                    continue;
                if (index < paragraphBaselines.Length && paragraphBaselines[index] != null)
                    paragraphBaselines[index].Apply(paragraphs[index]);
                if (index < paragraphSizes.Length)
                    paragraphs[index].rectTransform.sizeDelta = paragraphSizes[index];
                if (index < paragraphPositions.Length)
                    paragraphs[index].rectTransform.anchoredPosition = paragraphPositions[index];
            }
            if (original != null)
                original.enabled = originalEnabled;
        }

        /// <summary>Draws one row and moves the next row below it.</summary>
        /// <param name="index">Text row used for this fragment.</param>
        /// <param name="content">Base or variant text for this row.</param>
        /// <param name="style">Style to apply over the row's starting style.</param>
        /// <param name="offset">Vertical offset from the top of the slot.</param>
        private void Present(int index, string content, OrderTextStyle style, ref float offset)
        {
            // Blank fragments leave the current height unchanged.
            if (string.IsNullOrWhiteSpace(content))
                return;
            TMP_Text text = paragraphs[index];
            style?.Apply(text);
            float indent = style is { Enabled: true } ? style.Indent : 0f;
            offset += style is { Enabled: true } ? style.SpaceBefore : 0f;
            if (indent > 0f)
                text.rectTransform.sizeDelta = new Vector2(paragraphSizes[index].x - indent, paragraphSizes[index].y);
            if (indent > 0f || offset > 0f)
                text.rectTransform.anchoredPosition = new Vector2(paragraphPositions[index].x + indent, paragraphPositions[index].y - offset);
            text.text = content;
            text.gameObject.SetActive(true);
            offset += text.preferredHeight + (style is { Enabled: true } ? style.SpaceAfter : 0f);
        }

        #endregion
        #endregion
    }
}
