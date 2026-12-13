using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the effects active at one character in the page text.</summary>
    internal struct DialogueGlyphStyle
    {
        internal bool Shake;
        internal bool Wave;
        internal bool Slam;
        internal bool Rainbow;
        internal bool Colored;
        internal Color Color;
        internal float Speed;
        internal float Pause;
        internal float Rotation;
        internal int RotationGroup;
    }

    /// <summary>Stores the parsed page for TextMeshPro layout and letter reveal.</summary>
    internal sealed class DialogueTextDocument
    {
        #region State

        internal readonly string Text;
        internal readonly DialogueGlyphStyle[] Styles;

        #endregion

        #region Methods

        #region Construction

        /// <summary>Pairs the display text with the effects looked up during layout.</summary>
        /// <param name="text">Page text after parsing the dialogue effect tags.</param>
        /// <param name="styles">Effect settings indexed by each UTF-16 position in the display text.</param>
        internal DialogueTextDocument(string text, DialogueGlyphStyle[] styles)
        {
            Text = text;
            Styles = styles;
        }

        #endregion

        #endregion
    }
}
