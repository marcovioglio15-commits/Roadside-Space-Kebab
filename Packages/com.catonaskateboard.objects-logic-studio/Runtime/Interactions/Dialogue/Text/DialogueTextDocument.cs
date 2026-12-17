using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the effects active at one character in the page text.</summary>
    internal struct DialogueGlyphStyle
    {
        internal DialogueTextEffectValues Shake;
        internal DialogueTextEffectValues Wave;
        internal DialogueTextEffectValues Jumpy;
        internal DialogueTextEffectValues Tremble;
        internal DialogueTextEffectValues Glitch;
        internal DialogueTextEffectValues Ghost;
        internal DialogueTextEffectValues Highlight;
        internal DialogueTextEffectValues Crawl;
        internal DialogueTextEffectValues Slam;
        internal DialogueTextEffectValues Rainbow;
        internal bool RainbowTagged;
        internal bool Colored;
        internal Color Color;
        internal bool Typewriter;
        internal float Speed;
        internal float PunctuationPause;
        internal float Pause;
        internal float TypingPause;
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
