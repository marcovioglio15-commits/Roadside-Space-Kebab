using System.Collections.Generic;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the text and optional style for one board row.</summary>
    internal readonly struct OrderTextParagraph
    {
        #region Fields

        internal readonly string Text;
        internal readonly OrderTextStyle Style;

        #endregion
        #region Methods
        #region Construction

        /// <summary>Stores a split text fragment with the style it uses.</summary>
        /// <param name="text">Paragraph text with escaped line breaks resolved.</param>
        /// <param name="style">Optional style from the order or variant.</param>
        internal OrderTextParagraph(string text, OrderTextStyle style)
        {
            Text = text;
            Style = style;
        }

        #endregion
        #endregion
    }

    /// <summary>Splits order text for the board and handles line breaks in plain text.</summary>
    internal static class OrderTextParagraphs
    {
        #region Methods
        #region Formatting

        /// <summary>Adds one row per semicolon-separated fragment.</summary>
        /// <param name="destination">List of rows to display in the slot.</param>
        /// <param name="content">Base or variant text to split.</param>
        /// <param name="style">Style shared by the new rows.</param>
        internal static void Append(List<OrderTextParagraph> destination, string content, OrderTextStyle style)
        {
            // Skip an entirely blank order or variant label.
            if (string.IsNullOrWhiteSpace(content))
                return;
            foreach (string paragraph in content.Split(';'))
                destination.Add(new OrderTextParagraph(PlainText(paragraph), style));
        }

        /// <summary>Converts the order's break markers to line breaks in a single TMP object.</summary>
        /// <param name="content">Order text or a previously split fragment.</param>
        /// <returns>Display text without literal semicolon delimiters or escaped newlines.</returns>
        internal static string PlainText(string content)
        {
            return (content ?? string.Empty).Replace("\\n", "\n").Replace(';', '\n');
        }

        #endregion
        #endregion
    }
}
