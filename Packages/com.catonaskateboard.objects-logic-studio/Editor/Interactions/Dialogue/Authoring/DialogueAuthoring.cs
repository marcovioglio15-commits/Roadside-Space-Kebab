using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Sets up the observer's shared dialogue panel in the scene.</summary>
    internal static class DialogueAuthoring
    {
        #region Methods

        #region Construction

        /// <summary>Creates the dialogue box, speaker label and page text in Edit Mode.</summary>
        /// <param name="owner">Parent for the dialogue panel.</param>
        /// <param name="canvas">Shared gameplay Canvas.</param>
        /// <returns>Dialogue HUD with its scene references assigned.</returns>
        internal static DialogueHud Build(Transform owner, Canvas canvas)
        {
            // Anchor the box at the bottom of the gameplay Canvas.
            RectTransform root = ObjectUiAuthoring.CreateRect("Dialogue HUD", owner);
            ObjectUiAuthoring.Stretch(root);
            RectTransform panel = ObjectUiAuthoring.CreateRect("Panel", root);
            panel.anchorMin = new Vector2(0.15f, 0.05f);
            panel.anchorMax = new Vector2(0.85f, 0.25f);
            panel.offsetMin = panel.offsetMax = Vector2.zero;
            Image background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.035f, 0.045f, 0.06f, 0.94f);
            background.raycastTarget = false;
            CanvasGroup box = panel.gameObject.AddComponent<CanvasGroup>();
            box.interactable = false;
            box.blocksRaycasts = false;

            // Set up the name and page text as separate graphics.
            Text speaker = CreateText("Speaker", panel, new Vector2(24f, -52f), new Vector2(-24f, -16f), 26);
            speaker.rectTransform.anchorMin = new Vector2(0f, 1f);
            speaker.rectTransform.offsetMin = new Vector2(24f, -52f);
            speaker.rectTransform.offsetMax = new Vector2(-24f, -16f);
            speaker.fontStyle = FontStyle.Bold;
            RectTransform page = ObjectUiAuthoring.CreateRect("Page", panel);
            ObjectUiAuthoring.Stretch(page);
            page.offsetMin = new Vector2(24f, 18f);
            page.offsetMax = new Vector2(-24f, -58f);
            TextMeshProUGUI body = page.gameObject.AddComponent<TextMeshProUGUI>();
            body.font = TMP_Settings.defaultFontAsset;
            body.fontSize = 25f;
            body.color = Color.white;
            body.alignment = TextAlignmentOptions.TopLeft;
            body.raycastTarget = false;
            body.overflowMode = TextOverflowModes.Overflow;
            DialogueHud hud = root.gameObject.AddComponent<DialogueHud>();
            using (SerializedObject data = new SerializedObject(hud))
            {
                data.FindProperty("canvas").objectReferenceValue = canvas;
                data.FindProperty("panel").objectReferenceValue = panel;
                data.FindProperty("body").objectReferenceValue = body;
                data.FindProperty("speaker").objectReferenceValue = speaker;
                data.FindProperty("box").objectReferenceValue = box;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            panel.gameObject.SetActive(false);
            return hud;
        }

        /// <summary>Creates the panel's speaker label with its starting layout.</summary>
        /// <param name="name">Name for the label in the scene hierarchy.</param>
        /// <param name="parent">Panel that holds the label.</param>
        /// <param name="minimum">Lower-left inset.</param>
        /// <param name="maximum">Upper-right inset.</param>
        /// <param name="size">Starting font size.</param>
        /// <returns>Text component used for the speaker name.</returns>
        private static Text CreateText(string name, Transform parent, Vector2 minimum, Vector2 maximum, int size)
        {
            RectTransform rect = ObjectUiAuthoring.CreateRect(name, parent);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = minimum;
            rect.offsetMax = maximum;
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = TextAnchor.UpperLeft;
            // Let gameplay input pass through the label.
            text.raycastTarget = false;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        #endregion

        #endregion
    }
}
