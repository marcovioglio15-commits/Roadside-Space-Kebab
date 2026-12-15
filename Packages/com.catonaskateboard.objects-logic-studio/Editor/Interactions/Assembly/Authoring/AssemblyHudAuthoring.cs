using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Builds the shared assembly progress HUD in the editor.</summary>
    internal static class AssemblyHudAuthoring
    {
        #region Methods

        #region Construction

        /// <summary>Creates the progress ring and icon under the existing HUD.</summary>
        /// <param name="parent">Shared HUD root that receives the assembly panel.</param>
        /// <param name="canvas">Canvas that draws the gameplay panels.</param>
        /// <returns>Hidden progress panel ready for the observer to reuse.</returns>
        internal static AssemblyChargeHud Build(Transform parent, Canvas canvas)
        {
            RectTransform root = ObjectUiAuthoring.CreateRect("Assembly HUD", parent);
            ObjectUiAuthoring.Stretch(root);
            RectTransform panel = ObjectUiAuthoring.CreateRect("Progress", root);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = new Vector2(0f, -80f);
            panel.sizeDelta = new Vector2(64f, 64f);
            RectTransform circle = ObjectUiAuthoring.CreateRect("Ring", panel);
            circle.anchorMin = Vector2.zero;
            circle.anchorMax = Vector2.one;
            circle.offsetMin = circle.offsetMax = Vector2.zero;
            circle.gameObject.AddComponent<CanvasRenderer>();
            AssemblyChargeRing ring = circle.gameObject.AddComponent<AssemblyChargeRing>();
            ring.raycastTarget = false;
            RectTransform center = ObjectUiAuthoring.CreateRect("Icon", panel);
            center.anchorMin = new Vector2(0.28f, 0.28f);
            center.anchorMax = new Vector2(0.72f, 0.72f);
            center.offsetMin = center.offsetMax = Vector2.zero;
            Image icon = center.gameObject.AddComponent<Image>();
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            icon.enabled = false;

            // Save the references here so Play Mode can reuse these graphics.
            AssemblyChargeHud hud = root.gameObject.AddComponent<AssemblyChargeHud>();
            using (SerializedObject data = new SerializedObject(hud))
            {
                data.FindProperty("canvas").objectReferenceValue = canvas;
                data.FindProperty("panel").objectReferenceValue = panel;
                data.FindProperty("ring").objectReferenceValue = ring;
                data.FindProperty("icon").objectReferenceValue = icon;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            panel.gameObject.SetActive(false);
            return hud;
        }

        #endregion

        #endregion
    }
}
