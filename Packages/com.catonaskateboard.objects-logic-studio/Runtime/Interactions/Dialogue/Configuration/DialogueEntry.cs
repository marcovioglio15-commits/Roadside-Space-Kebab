using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores speaker pages and text effects that graph rows can reuse.</summary>
    [CreateAssetMenu(menuName = "Objects Logic Studio/Dialogue Entry Preset")]
    public sealed class DialogueEntry : ScriptableObject
    {
        #region Fields

        [Header("Dialogue Entry")]
        [Tooltip("Name shown for this entry in the tool.")]
        public string Name = "Dialogue";
        [Tooltip("Pages to show in order. Advancing past the last page follows the graph row's output.")]
        public DialogueLine[] Lines = { new DialogueLine() };
        [Header("Text Effects")]
        [Tooltip("Typing speed, colors and other text effects for these pages.")]
        public DialogueTextSettings TextEffects = new DialogueTextSettings();

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the text settings and parses each page before the entry can be used.</summary>
        /// <param name="warning">First page or effect to fix, or an empty string when valid.</param>
        /// <returns>True when every page has valid effects and visible text.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Each dialogue entry needs at least one complete text page.";
            if (Lines == null || Lines.Length == 0)
                return false;
            warning = "Configure text effects for this dialogue entry.";
            if (TextEffects == null || !TextEffects.TryValidate(out warning))
                return false;
            // A page must still contain visible text after its tags are parsed.
            foreach (DialogueLine line in Lines)
            {
                if (line == null || string.IsNullOrWhiteSpace(line.Text))
                {
                    warning = "Each dialogue entry needs at least one complete text page.";
                    return false;
                }
                if (!DialogueTextParser.TryParse(line.Text, TextEffects, out DialogueTextDocument document, out warning))
                    return false;
                if (string.IsNullOrWhiteSpace(document.Text))
                {
                    warning = "Text tokens need visible text between them.";
                    return false;
                }
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
