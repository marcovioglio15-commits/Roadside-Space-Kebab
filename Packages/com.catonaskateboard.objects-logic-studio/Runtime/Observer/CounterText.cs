using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Updates counter text on the HUD or in the world.</summary>
    internal static class CounterText
    {
        #region Methods

        #region Text

        /// <summary>Writes the same counter value and color to each assigned label.</summary>
        /// <param name="hud">HUD label, if assigned.</param>
        /// <param name="spatial">TextMesh Pro world label, if assigned.</param>
        /// <param name="value">Counter value ready to display.</param>
        /// <param name="color">Text color.</param>
        internal static void Write(Text hud, TMP_Text spatial, string value, Color color)
        {
            if (hud != null)
            {
                hud.text = value;
                hud.color = color;
            }
            if (spatial != null)
            {
                spatial.text = value;
                spatial.color = color;
            }
        }

        /// <summary>Checks whether the assigned label can serve as a world counter.</summary>
        /// <param name="text">TextMesh Pro label from the counter setup.</param>
        /// <returns>True for 3D text or text on a world-space Canvas.</returns>
        internal static bool IsSpatial(TMP_Text text)
        {
            return text is TextMeshPro || text is TextMeshProUGUI && text.canvas != null
                && text.canvas.renderMode == RenderMode.WorldSpace;
        }

        #endregion

        #endregion
    }
}
