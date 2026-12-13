using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Creates and positions the scene objects used by gameplay HUDs.</summary>
    internal static class ObjectUiAuthoring
    {
        #region Methods

        #region Layout

        /// <summary>Adds a centered UI object under the requested parent.</summary>
        /// <param name="name">Name shown in the scene hierarchy.</param>
        /// <param name="parent">Parent of the new UI object.</param>
        /// <returns>RectTransform on the new object.</returns>
        internal static RectTransform CreateRect(string name, Transform parent)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = LayerMask.NameToLayer("UI");
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            return rect;
        }

        /// <summary>Anchors the panel to all four edges of its parent.</summary>
        /// <param name="rect">Panel that should fill its parent.</param>
        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        #endregion

        #endregion
    }
}
