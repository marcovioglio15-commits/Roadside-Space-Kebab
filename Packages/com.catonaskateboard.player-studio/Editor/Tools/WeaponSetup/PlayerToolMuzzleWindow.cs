using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Edits muzzle position and rotation on a preview of the Tools hierarchy.</summary>
    internal sealed class PlayerToolMuzzleWindow : EditorWindow
    {
        #region Fields

        [Header("Source")]
        [Tooltip("Tool or draft that receives the muzzle pose on Apply.")]
        [SerializeField]
        private PlayerTool tool;
        [Tooltip("Saved tool to use if its draft window closes.")]
        [SerializeField]
        private PlayerTool sourceTool;
        [Tooltip("Tool window that holds the draft being edited, if open.")]
        [SerializeField]
        private PlayerToolWindow owner;
        [Tooltip("Tools hierarchy shown in the preview.")]
        [SerializeField]
        private GameObject hierarchySource;
        [Tooltip("Muzzle parent path last read from the tool. Apply checks it for outside edits.")]
        [SerializeField]
        private string baselinePath;
        [Tooltip("Position and rotation last read from the tool.")]
        [SerializeField]
        private PlayerToolPose baseline;
        [Tooltip("Muzzle pose edited with sliders and handles.")]
        [SerializeField]
        private PlayerToolPose pose;

        [Header("View")]
        [Tooltip("Orbit angles for the preview camera.")]
        [SerializeField]
        private Vector2 orbit = new Vector2(20f, 145f);
        [Tooltip("Camera focus point relative to the preview root.")]
        [SerializeField]
        private Vector3 focus;
        [Tooltip("Preview camera distance from its focus point.")]
        [SerializeField]
        private float distance = 2f;
        [Tooltip("Active position, rotation or navigation tool in the preview.")]
        [SerializeField]
        private int mode;

        private readonly PlayerToolPreviewGeometry geometry = new PlayerToolPreviewGeometry();
        private readonly StudioPreviewNavigation navigation = new StudioPreviewNavigation();
        private StudioLayoutViewport viewport;
        private System.Action<PreviewRenderUtility, Transform> drawMeshes;
        private System.Action<Transform> drawHandle;
        private SerializedObject data;
        private bool dirty = true;
        private string status = string.Empty;
        private const float FooterHeight = 62f;

        #endregion

        #region Properties

        /// <summary>Whether the muzzle pose differs from the values last loaded.</summary>
        private bool HasChanges => !pose.Position.Equals(baseline.Position) || !pose.Rotation.Equals(baseline.Rotation);

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Opens the muzzle preview or asks you to resolve pending edits first.</summary>
        /// <param name="source">Saved tool or current tool draft to edit.</param>
        /// <param name="hierarchy">Tools root to draw in the preview.</param>
        internal static void Open(PlayerTool source, GameObject hierarchy)
        {
            PlayerToolMuzzleWindow window = GetWindow<PlayerToolMuzzleWindow>("Muzzle Preview");
            if (window.HasChanges)
            {
                window.status = "Apply or Discard the pending muzzle before opening another tool.";
                window.Show();
                return;
            }
            window.tool = source;
            window.sourceTool = EditorUtility.IsPersistent(source) ? source : null;
            window.owner = null;
            // Follow the tool window so the preview can find the draft after Apply or Discard replaces it.
            foreach (PlayerToolWindow candidate in Resources.FindObjectsOfTypeAll<PlayerToolWindow>())
                if (candidate.EditingTool == source)
                {
                    window.owner = candidate;
                    window.sourceTool = candidate.AppliedTool;
                    break;
                }
            window.hierarchySource = hierarchy;
            window.Read();
            window.geometry.Refresh(hierarchy);
            window.dirty = false;
            window.Frame();
            window.Show();
        }

        /// <summary>Creates the preview and listens for edits, imports and Undo.</summary>
        private void OnEnable()
        {
            minSize = new Vector2(480f, 420f);
            data = new SerializedObject(this);
            viewport = new StudioLayoutViewport();
            drawMeshes = DrawGeometry;
            drawHandle = DrawHandle;
            EditorApplication.projectChanged += Refresh;
            EditorApplication.hierarchyChanged += Refresh;
            Undo.undoRedoPerformed += Refresh;
            EditorApplication.update += Navigate;
            dirty = true;
        }

        /// <summary>Unhooks Editor events and frees the preview when the window closes or reloads.</summary>
        private void OnDisable()
        {
            EditorApplication.projectChanged -= Refresh;
            EditorApplication.hierarchyChanged -= Refresh;
            Undo.undoRedoPerformed -= Refresh;
            EditorApplication.update -= Navigate;
            navigation.Release();
            geometry.Dispose();
            data?.Dispose();
            viewport?.Dispose();
        }

        /// <summary>Queues a geometry refresh and reloads the muzzle if the draft is clean.</summary>
        private void Refresh()
        {
            if (!HasChanges)
                Read();
            dirty = true;
            hasUnsavedChanges = HasChanges;
            Repaint();
        }

        #endregion

        #region Drawing

        /// <summary>Shows the muzzle controls, preview and Apply and Discard buttons.</summary>
        private void OnGUI()
        {
            ResolveTool();
            // Reserve space for the footer before giving the rest of the window to the preview.
            float bodyHeight = Mathf.Max(0f, position.height - FooterHeight);
            using (new GUILayout.AreaScope(new Rect(0f, 0f, position.width, bodyHeight)))
                DrawBody();
            using (new GUILayout.AreaScope(new Rect(6f, bodyHeight + 4f, position.width - 12f, FooterHeight - 4f)))
                DrawFooter();
        }

        /// <summary>Shows the pose fields and draws the preview when the parent and pose are valid.</summary>
        private void DrawBody()
        {
            if (tool == null || hierarchySource == null || tool.Weapon == null || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.LabelField("Choose a tool and its hierarchy in Edit mode.", EditorStyles.wordWrappedMiniLabel);
                return;
            }
            if (dirty)
            {
                geometry.Refresh(hierarchySource);
                dirty = false;
            }
            // Keep current pose edits while redrawing navigation and framing controls.
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                StudioLayoutViewport.DrawTools(ref mode);
                if (position.width >= 650f)
                    StudioLayoutViewport.DrawNavigationHint();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Frame", "Fit the model in the preview."), EditorStyles.toolbarButton))
                    Frame();
            }
            data.Update();
            StudioVectorControls.Draw(data.FindProperty("pose.Position"), -5f, 5f);
            StudioVectorControls.Draw(data.FindProperty("pose.Rotation"), -180f, 180f);
            data.ApplyModifiedProperties();
            Transform anchor = PlayerHierarchy.Resolve(hierarchySource.transform, baselinePath);
            if (anchor != null && pose.IsValid())
                DrawViewport(GUILayoutUtility.GetRect(1f, 100f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)), anchor);
            else
                EditorGUILayout.LabelField("The muzzle parent is missing or its coordinates are invalid.", EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>Shows the draft status and lets you apply or discard the muzzle pose.</summary>
        private void DrawFooter()
        {
            // Keep the full status available on hover if the label is clipped.
            hasUnsavedChanges = HasChanges;
            saveChangesMessage = "Apply or discard the pending muzzle pose.";
            string message = status.Length > 0 ? status : HasChanges ? "Pending muzzle" : "Applied muzzle";
            EditorGUILayout.LabelField(new GUIContent(message, message), EditorStyles.miniLabel);
            using StudioButton.RowScope row = new StudioButton.RowScope();
            using (new EditorGUI.DisabledScope(!HasChanges || tool == null || tool.Weapon == null || EditorApplication.isPlayingOrWillChangePlaymode))
                if (StudioButton.Draw(new GUIContent("Apply", owner != null
                    ? "Send the pose to the tool draft. Click Apply in the tool window to save it."
                    : "Save only this muzzle's position and rotation."), expandWidth: true, minimumHeight: 26f))
                    SaveChanges();
            using (new EditorGUI.DisabledScope(!HasChanges))
                if (StudioButton.Draw(new GUIContent("Discard", "Reload the tool's current muzzle position and rotation."),
                    expandWidth: true, minimumHeight: 26f))
                    DiscardChanges();
        }

        /// <summary>Handles camera navigation and draws the model and muzzle in preview space.</summary>
        /// <param name="rect">Available viewport in window coordinates.</param>
        /// <param name="anchor">Parent transform of the muzzle offset.</param>
        private void DrawViewport(Rect rect, Transform anchor)
        {
            Rect area = viewport.ResolveRect(rect);
            if (navigation.Handle(area, ref orbit, ref focus, ref distance, ref mode))
                Frame();
            viewport.Draw(area, orbit, focus, distance, anchor, drawMeshes, drawHandle);
        }

        /// <summary>Queues the tool meshes for the current preview frame.</summary>
        /// <param name="preview">Current preview renderer.</param>
        /// <param name="anchor">Muzzle parent passed to both preview callbacks.</param>
        private void DrawGeometry(PreviewRenderUtility preview, Transform anchor)
        {
            geometry.Draw(preview);
        }

        /// <summary>Draws the muzzle handle and saves changes in the parent's local space.</summary>
        /// <param name="anchor">Muzzle parent in the source hierarchy.</param>
        private void DrawHandle(Transform anchor)
        {
            // Draw the local muzzle pose in preview space, then convert handle edits back.
            Matrix4x4 matrix = hierarchySource.transform.worldToLocalMatrix * anchor.localToWorldMatrix;
            Quaternion basis = Quaternion.Inverse(hierarchySource.transform.rotation) * anchor.rotation;
            Vector3 position = matrix.MultiplyPoint3x4(pose.Position);
            Quaternion rotation = basis * Quaternion.Euler(pose.Rotation);
            StudioOutletHandles.Marker(position, rotation);
            if (!StudioOutletHandles.Edit(ref position, ref rotation, mode, navigation.Active))
                return;
            Undo.RecordObject(this, "Place Tool Muzzle");
            pose.Position = matrix.inverse.MultiplyPoint3x4(position);
            pose.Rotation = (Quaternion.Inverse(basis) * rotation).eulerAngles;
            Repaint();
        }

        /// <summary>Repaints while keyboard navigation moves the preview camera.</summary>
        private void Navigate()
        {
            if (navigation.Tick(orbit, ref focus))
                Repaint();
        }

        /// <summary>Ends camera navigation when the window loses focus.</summary>
        private void OnLostFocus()
        {
            navigation.Release();
        }

        /// <summary>Centres the preview camera and fits it to the model bounds.</summary>
        private void Frame()
        {
            focus = geometry.Bounds.center;
            distance = Mathf.Max(0.2f, geometry.Bounds.extents.magnitude * 3.5f);
            Repaint();
        }

        #endregion

        #region Transaction

        /// <summary>Finds the latest tool draft or its saved asset if the tool window has closed.</summary>
        private void ResolveTool()
        {
            // Keep the muzzle's saved comparison values when the destination copy changes.
            if (owner != null && owner.AppliedTool == sourceTool)
                tool = owner.EditingTool;
            else if (sourceTool != null)
            {
                owner = null;
                tool = sourceTool;
            }
        }

        /// <summary>Loads the current muzzle path and pose from the tool into the preview.</summary>
        private void Read()
        {
            ResolveTool();
            if (tool == null || tool.Weapon == null)
                return;
            baselinePath = tool.Weapon.MuzzlePath;
            baseline = pose = new PlayerToolPose { Position = tool.Weapon.MuzzlePosition, Rotation = tool.Weapon.MuzzleRotation, Scale = Vector3.one };
            status = string.Empty;
        }

        /// <summary>Checks and applies the muzzle pose to the tool draft or saved asset.</summary>
        public override void SaveChanges()
        {
            ResolveTool();
            // Check for outside changes before overwriting the pose.
            status = "The muzzle changed outside this preview. Discard to reload it.";
            if (tool == null || tool.Weapon == null || tool.Weapon.MuzzlePath != baselinePath
                || !tool.Weapon.MuzzlePosition.Equals(baseline.Position) || !tool.Weapon.MuzzleRotation.Equals(baseline.Rotation))
                return;
            status = "Use finite muzzle position and rotation values.";
            if (!pose.IsValid())
                return;
            Undo.RecordObject(tool, "Apply Tool Muzzle");
            tool.Weapon.MuzzlePosition = pose.Position;
            tool.Weapon.MuzzleRotation = pose.Rotation;
            EditorUtility.SetDirty(tool);
            // Save now for a direct asset edit. A tool draft waits for its own Apply.
            if (EditorUtility.IsPersistent(tool))
                AssetDatabase.SaveAssetIfDirty(tool);
            StudioFieldMenu.Notify(tool);
            Read();
            base.SaveChanges();
            Repaint();
        }

        /// <summary>Drops the preview edits and reloads the current muzzle pose.</summary>
        public override void DiscardChanges()
        {
            // Clear pending values even if the source tool was removed.
            pose = baseline;
            status = string.Empty;
            Read();
            base.DiscardChanges();
            Repaint();
        }

        #endregion

        #endregion
    }
}
