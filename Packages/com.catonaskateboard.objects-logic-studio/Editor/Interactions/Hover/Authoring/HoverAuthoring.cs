using CatOnASkateboard.StudioIdentity.Editor;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Sets up Hover cards, the scene observer and its shared label in the editor.</summary>
    internal static class HoverAuthoring
    {
        #region Methods

        #region Interactions

        /// <summary>Adds a Hover card to the open prefab and saves it.</summary>
        /// <param name="root">Object in Prefab Mode that receives the card.</param>
        /// <returns>New Hover card.</returns>
        internal static ObjectHover AddHover(GameObject root)
        {
            // Add components to the open prefab, where Undo can track the edit.
            if (!ObjectAuthoringSave.TryValidate(root, out string warning) || EditorUtility.IsPersistent(root))
                throw new System.InvalidOperationException(warning.Length > 0 ? warning : "Open the prefab workspace before adding Hover.");
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Add object hover");
            ObjectHover hover = Undo.AddComponent<ObjectHover>(root);
            using (SerializedObject data = new SerializedObject(hover))
            {
                data.FindProperty("interactionName").stringValue = "First Person Hover";
                data.ApplyModifiedProperties();
            }
            ObjectAuthoringSave.Save(root);
            Undo.CollapseUndoOperations(group);
            return hover;
        }

        /// <summary>Removes the selected Hover card and saves the open prefab.</summary>
        /// <param name="hover">Card chosen in the workspace.</param>
        internal static void RemoveHover(ObjectHover hover)
        {
            if (!ObjectAuthoringSave.TryValidate(hover.gameObject, out string warning) || EditorUtility.IsPersistent(hover))
                throw new System.InvalidOperationException(warning.Length > 0 ? warning : "Open the prefab workspace before removing Hover.");
            GameObject target = hover.gameObject;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.DestroyObjectImmediate(hover);
            ObjectAuthoringSave.Save(target);
            Undo.CollapseUndoOperations(group);
        }

        #endregion

        #region HUD Setup

        /// <summary>Builds the label that all Hover cards reuse during play.</summary>
        /// <param name="parent">Root of the scene HUD.</param>
        /// <param name="canvas">Canvas shared by the gameplay panels.</param>
        /// <returns>Shared label with its panel, text and background wired up.</returns>
        internal static HoverLabel BuildLabel(Transform parent, Canvas canvas)
        {
            RectTransform root = ObjectUiAuthoring.CreateRect("Hover HUD", parent);
            ObjectUiAuthoring.Stretch(root);
            RectTransform panel = ObjectUiAuthoring.CreateRect("Label", root);
            panel.sizeDelta = new Vector2(280f, 64f);
            Image background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.04f, 0.06f, 0.08f, 0.88f);
            background.raycastTarget = false;

            // Stretch the text inside the panel and keep both graphics out of pointer raycasts.
            RectTransform textRect = ObjectUiAuthoring.CreateRect("Text", panel);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12f, 6f);
            textRect.offsetMax = new Vector2(-12f, -6f);
            Text text = textRect.gameObject.AddComponent<Text>();
            text.text = string.Empty;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 24;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            HoverLabel label = root.gameObject.AddComponent<HoverLabel>();
            using (SerializedObject data = new SerializedObject(label))
            {
                data.FindProperty("canvas").objectReferenceValue = canvas;
                data.FindProperty("panel").objectReferenceValue = panel;
                data.FindProperty("text").objectReferenceValue = text;
                data.FindProperty("background").objectReferenceValue = background;
                data.FindProperty("defaultFont").objectReferenceValue = text.font;
                data.ApplyModifiedPropertiesWithoutUndo();
            }

            panel.gameObject.SetActive(false);
            return label;
        }

        #endregion

        #region Observer

        /// <summary>Connects the observer to the selected camera and flags the player it should find.</summary>
        /// <param name="view">Gameplay camera used for aim tests.</param>
        /// <param name="player">Scene player root chosen in the editor.</param>
        /// <param name="flag">Flag used to find the player in Play Mode.</param>
        /// <param name="existing">Observer to update, if one was selected.</param>
        /// <returns>Observer ready to save with the scene.</returns>
        internal static HoverObserver SetupObserver(Camera view, GameObject player, ObjectFlag flag, HoverObserver existing = null)
        {
            // Record the camera setup and player identity in the same Undo step.
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Set up hover observer");
            ObjectIdentityAuthoring.EnsureFlag(player, flag);
            HoverObserver observer = existing != null ? existing : view.GetComponent<HoverObserver>();
            if (observer == null)
                observer = Undo.AddComponent<HoverObserver>(view.gameObject);
            using (SerializedObject data = new SerializedObject(observer))
            {
                data.FindProperty("view").objectReferenceValue = view;
                data.FindProperty("playerFlag").objectReferenceValue = flag;
                data.ApplyModifiedProperties();
            }
            Undo.CollapseUndoOperations(group);
            return observer;
        }

        #endregion

        #endregion
    }
}
