using System;
using CatOnASkateboard.StudioColors.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Plays one entry page with the game's text renderer in an isolated editor preview.</summary>
    internal sealed class DialogueTextPreview : IDisposable
    {
        #region State

        private const float PreviewFontSize = 28f;
        private const float MinimumHeight = 126f;
        private const float HorizontalPadding = 16f;
        private const float TopPadding = 56f;
        private const float BottomPadding = 20f;

        private readonly DialogueTextRun run = new DialogueTextRun(() => EditorApplication.timeSinceStartup);
        private PreviewRenderUtility viewport;
        private TextMeshProUGUI body;
        private float viewScale;
        private float layoutWidth;
        private float previewHeight = MinimumHeight;
        private bool awaitingLayout;
        private string warning = string.Empty;
        private int page = -1;
        private int dirtyCount = -1;
        private double lastFrame;

        #endregion

        #region Properties

        /// <summary>Whether the preview needs a repaint for playback or a height change.</summary>
        internal bool IsAnimating => viewport != null && (run.IsAnimating || awaitingLayout);

        #endregion

        #region Methods

        #region Playback

        /// <summary>Shows the current draft page without its effect tags.</summary>
        /// <param name="entry">Draft that supplies the text and effect settings.</param>
        /// <param name="index">Index of the open page.</param>
        internal void Draw(DialogueEntry entry, int index)
        {
            if (index >= entry.Lines.Length || entry.Lines[index] == null)
                return;
            int currentDirtyCount = EditorUtility.GetDirtyCount(entry);
            if (page != index || dirtyCount != currentDirtyCount)
                Play(entry, index, currentDirtyCount);
            if (warning.Length > 0)
            {
                EditorGUILayout.HelpBox(warning, MessageType.Warning);
                return;
            }
            Rect rect = GUILayoutUtility.GetRect(1f, previewHeight, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint && rect.width > 1f)
                Render(rect);
            if (StudioButton.Draw(new GUIContent("Replay", "Restart typing, pauses and effects from the beginning of this page.")))
                Play(entry, index, currentDirtyCount);
        }

        /// <summary>Queues a restart with the current values when the open draft changes.</summary>
        internal void Refresh() => page = -1;

        /// <summary>Validates and starts the page from the beginning on the editor clock.</summary>
        /// <param name="entry">Draft containing the selected page.</param>
        /// <param name="index">Page to play.</param>
        /// <param name="currentDirtyCount">Revision used to detect subsequent changes.</param>
        private void Play(DialogueEntry entry, int index, int currentDirtyCount)
        {
            page = index;
            dirtyCount = currentDirtyCount;
            layoutWidth = 0f;
            awaitingLayout = false;
            run.Stop();
            if (!entry.TextEffects.TryValidate(out warning))
                return;
            if (viewport == null)
                CreateViewport();
            if (body.font == null)
            {
                warning = "Assign a font to the Dialogue HUD text or set the TextMeshPro default font.";
                return;
            }
            lastFrame = EditorApplication.timeSinceStartup;
            run.TryBegin(body, entry.Lines[index], entry.TextEffects, 0f, out warning);
        }

        /// <summary>Advances the shared page mesh and draws it in the entry window.</summary>
        /// <param name="rect">Visible area in the editor window.</param>
        private void Render(Rect rect)
        {
            FitPage(rect.width);
            awaitingLayout = !Mathf.Approximately(rect.height, previewHeight);
            double now = EditorApplication.timeSinceStartup;
            run.Tick((float)(now - lastFrame));
            lastFrame = now;
            Camera previous = Camera.current;
            Texture image;
            try
            {
                viewport.BeginPreview(rect, GUIStyle.none);
                try
                {
                    RenderPage(rect.size);
                }
                finally
                {
                    image = viewport.EndPreview();
                }
            }
            finally
            {
                Camera.SetupCurrent(previous);
            }
            GUI.DrawTexture(rect, image, ScaleMode.StretchToFill, false);
        }

        /// <summary>Wraps the parsed text at the editor width and reserves room for letter motion.</summary>
        /// <param name="width">Width of the preview in editor points.</param>
        private void FitPage(float width)
        {
            if (Mathf.Approximately(layoutWidth, width))
                return;
            layoutWidth = width;
            float textWidth = Mathf.Max(1f, width - HorizontalPadding * 2f) / viewScale;
            float textHeight = Mathf.Max(1f, body.GetPreferredValues(body.text, textWidth, float.PositiveInfinity).y);
            body.rectTransform.sizeDelta = new Vector2(textWidth, textHeight);
            previewHeight = Mathf.Max(MinimumHeight, Mathf.Ceil(TopPadding + textHeight * viewScale + BottomPadding));
            // TextMeshPro rebuilds the mesh and the page run reapplies the current reveal time.
            body.ForceMeshUpdate(true, true);
        }

        /// <summary>Submits the animated text meshes and their atlas materials to the preview camera.</summary>
        /// <param name="size">Size of the visible preview in editor points.</param>
        private void RenderPage(Vector2 size)
        {
            // The camera shows a fixed number of editor points per text unit, anchored at the top left.
            Camera camera = viewport.camera;
            camera.aspect = size.x / size.y;
            camera.orthographicSize = size.y / (2f * viewScale);
            camera.transform.position = new Vector3(size.x / (2f * viewScale), -camera.orthographicSize, -10f);
            // Preview cameras can skip drawing canvases. Use the canvas for layout and submit the same meshes directly.
            TMP_TextInfo info = body.textInfo;
            Matrix4x4 transform = body.transform.localToWorldMatrix;
            for (int index = 0; index < info.materialCount; index++)
            {
                TMP_MeshInfo mesh = info.meshInfo[index];
                Material material = index == 0 ? body.fontSharedMaterial : mesh.material;
                if (mesh.vertexCount != 0 && material != null)
                    viewport.DrawMesh(mesh.mesh, transform, material, 0);
            }
            viewport.Render(true, false);
        }

        #endregion

        #region Preview Scene

        /// <summary>Creates a preview camera and copies the gameplay text style into its canvas.</summary>
        private void CreateViewport()
        {
            TextMeshProUGUI reference = FindBody();
            viewport = new PreviewRenderUtility();
            Camera camera = viewport.camera;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            Image panel = reference != null ? reference.GetComponentInParent<Image>(true) : null;
            camera.backgroundColor = panel != null ? panel.color : new Color(0.095f, 0.1f, 0.12f);

            GameObject root = EditorUtility.CreateGameObjectWithHideFlags("Dialogue Preview", HideFlags.HideAndDontSave, typeof(RectTransform), typeof(Canvas));
            // Keep the layout canvas out of the preview camera's draw pass.
            root.layer = 5;
            camera.cullingMask &= ~(1 << root.layer);
            root.SetActive(false);
            viewport.AddSingleGO(root);
            RectTransform rootRect = (RectTransform)root.transform;
            rootRect.sizeDelta = Vector2.zero;
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            GameObject pageObject = EditorUtility.CreateGameObjectWithHideFlags("Page", HideFlags.HideAndDontSave,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            pageObject.layer = root.layer;
            pageObject.transform.SetParent(rootRect, false);
            body = pageObject.GetComponent<TextMeshProUGUI>();
            if (reference != null)
                EditorUtility.CopySerialized(reference, body);
            else
            {
                body.font = TMP_Settings.defaultFontAsset;
                body.fontSize = PreviewFontSize;
            }
            viewScale = PreviewFontSize / Mathf.Max(1f, body.enableAutoSizing ? body.fontSizeMax : body.fontSize);
            // Match the preview camera so TMP measures glyphs in the preview's layout units.
            body.isOrthographic = true;
            body.textWrappingMode = body.textWrappingMode switch
            {
                TextWrappingModes.NoWrap => TextWrappingModes.Normal,
                TextWrappingModes.PreserveWhitespaceNoWrap => TextWrappingModes.PreserveWhitespace,
                _ => body.textWrappingMode
            };
            body.overflowMode = TextOverflowModes.Overflow;
            body.text = string.Empty;
            body.linkedTextComponent = null;
            body.enabled = true;
            body.raycastTarget = false;
            RectTransform pageRect = body.rectTransform;
            pageRect.anchorMin = pageRect.anchorMax = pageRect.pivot = new Vector2(0f, 1f);
            pageRect.anchoredPosition = new Vector2(HorizontalPadding, -TopPadding) / viewScale;
            pageRect.sizeDelta = new Vector2(640f, MinimumHeight) / viewScale;
            root.SetActive(true);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Finds the active scene's dialogue style or the project's shared gameplay HUD prefab.</summary>
        /// <returns>Configured TextMeshPro page, or null when only the default font is available.</returns>
        private static TextMeshProUGUI FindBody()
        {
            Scene scene = SceneManager.GetActiveScene();
            foreach (DialogueHud hud in UnityEngine.Object.FindObjectsByType<DialogueHud>(FindObjectsInactive.Include))
                if (hud.gameObject.scene == scene && hud.Body is TextMeshProUGUI text && text.font != null)
                    return text;
            foreach (string guid in AssetDatabase.FindAssets("GameplayUI t:Prefab"))
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (prefab != null && prefab.GetComponentInChildren<DialogueHud>(true) is DialogueHud hud
                    && hud.Body is TextMeshProUGUI text && text.font != null)
                    return text;
            }
            return null;
        }

        /// <summary>Stops playback and releases the temporary canvas, camera and texture.</summary>
        public void Dispose()
        {
            run.Stop();
            viewport?.Cleanup();
            viewport = null;
            body = null;
            page = -1;
            previewHeight = MinimumHeight;
            awaitingLayout = false;
        }

        #endregion

        #endregion
    }
}
