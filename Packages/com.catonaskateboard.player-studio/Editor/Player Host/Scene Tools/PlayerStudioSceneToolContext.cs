using UnityEditor;
using UnityEditor.EditorTools;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Gives the Player Studio scene view its own transform handles.</summary>
    [EditorToolContext("Player Transform", targetToolOwner = typeof(PlayerStudioWindow))]
    internal sealed class PlayerStudioSceneToolContext : EditorToolContext
    {
        #region Methods

        #region Scene Tools

        /// <summary>Lets Player Studio draw the active handle itself.</summary>
        /// <param name="tool">Built-in tool requested for this context.</param>
        /// <returns>Null because this context draws the player handle directly.</returns>
        protected override System.Type GetEditorToolType(Tool tool)
        {
            return null;
        }

        /// <summary>Forwards scene tool events to the Player Studio window.</summary>
        /// <param name="window">Window handling the current scene event.</param>
        public override void OnToolGUI(EditorWindow window)
        {
            if (window is PlayerStudioWindow studio)
                studio.DrawTransformHandles();
        }

        #endregion

        #endregion
    }
}
