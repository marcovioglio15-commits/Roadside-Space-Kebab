using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits nozzles, outlets, scoop magnets and orbit centers in a 3D preview.</summary>
    internal sealed class OutletLayoutWindow : EditorWindow
    {
        #region Fields
        [Header("Preview")]
        [Tooltip("Point edits waiting for Apply or Discard.")]
        [SerializeField]
        private OutletLayoutSession session = new OutletLayoutSession();
        [Tooltip("Horizontal and vertical preview camera angles.")]
        [SerializeField]
        private Vector2 orbit = new Vector2(25f, 145f);
        [Tooltip("Local point the preview camera orbits.")]
        [SerializeField]
        private Vector3 pivot;
        [Tooltip("Preview camera distance from its focus point.")]
        [SerializeField]
        private float distance = 2f;
        [Tooltip("Move or rotate tool selected in the preview.")]
        [SerializeField]
        private int mode;
        [Tooltip("Point currently selected in the preview.")]
        [SerializeField]
        private int selected;
        private readonly AssemblyPreviewGeometry geometry = new AssemblyPreviewGeometry();
        private readonly StudioPreviewNavigation navigation = new StudioPreviewNavigation();
        private readonly AssemblyProductSettings geometrySettings = new AssemblyProductSettings();
        private StudioLayoutViewport viewport;
        private System.Action<PreviewRenderUtility, AssemblyProductSettings> drawMeshes;
        private System.Action<AssemblyProductSettings> drawHandle;
        private SerializedObject data;
        private GameObject cached;
        private bool dirty = true;
        private bool resolvePending = true;
        private GameObject resolvedRoot;
        private string status = string.Empty;
        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Card or preset that receives the saved point edits.</summary>
        internal ObjectLayoutSource Source => session.Source;

        /// <summary>Checks if any open layout is editing the prefab or card being changed.</summary>
        /// <param name="prefabGuid">Prefab involved in the operation.</param>
        /// <param name="componentId">Card file ID, or zero to check the whole prefab.</param>
        /// <returns>True when a preview has pending edits to that source.</returns>
        internal static bool HasPendingFor(string prefabGuid, long componentId)
        {
            if (!HasOpenInstances<OutletLayoutWindow>())
                return false;
            foreach (OutletLayoutWindow window in Resources.FindObjectsOfTypeAll<OutletLayoutWindow>())
                if (window.session.HasPendingFor(prefabGuid, componentId))
                    return true;
            return false;
        }

        /// <summary>Opens a layout from the current card or preset draft.</summary>
        /// <param name="workspace">Workspace that owns the source settings.</param>
        /// <param name="layout">Type of points to edit.</param>
        internal static void Open(ObjectWorkspace workspace, ObjectPointLayout layout)
        {
            string title = layout switch
            {
                ObjectPointLayout.OrbitCenters => "Orbit Center Layout",
                ObjectPointLayout.Magnets => "Scoop Magnet Layout",
                ObjectPointLayout.Outlets => "Outlet Layout",
                _ => "Nozzle Layout"
            };
            OutletLayoutWindow window = GetWindow<OutletLayoutWindow>(title);
            if (window.session.HasChanges)
            {
                window.status = "Apply or Discard before opening another layout.";
                window.Show();
                return;
            }
            window.session.Read(workspace, layout);
            window.status = string.Empty;
            window.hasUnsavedChanges = false;
            window.resolvePending = true;
            window.mode = 0;
            window.selected = 0;
            window.titleContent = new GUIContent(title);
            window.cached = null;
            window.dirty = true;
            window.Show();
        }
        /// <summary>Creates the preview and listens for source, field and navigation changes.</summary>
        private void OnEnable()
        {
            minSize = new Vector2(500f, 400f);
            data = new SerializedObject(this);
            viewport = new StudioLayoutViewport();
            drawMeshes = geometry.Draw;
            drawHandle = DrawHandle;
            wantsMouseMove = true;
            hasUnsavedChanges = session.HasChanges;
            saveChangesMessage = "Apply or discard the unsaved point layout changes.";
            EditorApplication.projectChanged += Refresh;
            EditorApplication.hierarchyChanged += Refresh;
            Undo.undoRedoPerformed += Refresh;
            StudioFieldMenu.Changed += FieldChanged;
            EditorApplication.update += Navigate;
        }
        /// <summary>Releases preview resources and removes listeners when the window closes.</summary>
        private void OnDisable()
        {
            EditorApplication.projectChanged -= Refresh;
            EditorApplication.hierarchyChanged -= Refresh;
            Undo.undoRedoPerformed -= Refresh;
            StudioFieldMenu.Changed -= FieldChanged;
            EditorApplication.update -= Navigate;
            navigation.Release();
            data?.Dispose();
            viewport?.Dispose();
            viewport = null;
        }
        /// <summary>Releases the preview's retained preset sample.</summary>
        private void OnDestroy()
        {
            session.Source.ReleasePreset();
        }

        /// <summary>Checks for source changes and marks the preview to rebuild its geometry.</summary>
        private void Refresh()
        {
            session.Refresh();
            resolvePending = true;
            hasUnsavedChanges = session.HasChanges;
            dirty = true;
            Repaint();
        }
        /// <summary>Refreshes the layout after a field menu edits this window's draft.</summary>
        /// <param name="edited">Editor object whose serialized layout was changed.</param>
        private void FieldChanged(Object edited)
        {
            if (edited == this)
                Refresh();
        }
        /// <summary>Repaints while the navigation keys move the camera.</summary>
        private void Navigate()
        {
            if (navigation.Tick(orbit, ref pivot))
                Repaint();
        }
        /// <summary>Stops camera navigation when another window takes focus.</summary>
        private void OnLostFocus()
        {
            navigation.Release();
        }
        #endregion
        #region Drawing
        /// <summary>Draws the point controls, 3D preview and Apply and Discard buttons.</summary>
        private void OnGUI()
        {
            // Resolve the source object again only when the source changes.
            if (resolvePending)
            {
                resolvedRoot = session.Target.Resolve();
                resolvePending = false;
            }
            GameObject root = resolvedRoot;
            if (root == null || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            RefreshGeometry(root);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                StudioLayoutViewport.DrawTools(ref mode, session.Rotatable);
                GUILayout.FlexibleSpace();
                StudioLayoutViewport.DrawNavigationHint();
                if (GUILayout.Button(new GUIContent("Frame", "Fit the object in the preview."), EditorStyles.toolbarButton, GUILayout.Width(60f)))
                    Frame();
            }
            Points();
            RefreshGeometry(root);
            if (session.Draft.Points is { Length: > 0 })
            {
                selected = Mathf.Clamp(selected, 0, session.Draft.Points.Length - 1);
                data.Update();
                SerializedProperty point = data.FindProperty("session.Draft.Points").GetArrayElementAtIndex(selected);
                float positionRange = session.Layout == ObjectPointLayout.OrbitCenters ? 20f : 2f;
                StudioVectorControls.Draw(point.FindPropertyRelative("Position"), -positionRange, positionRange);
                if (session.Rotatable)
                    StudioVectorControls.Draw(point.FindPropertyRelative("Rotation"), -360f, 360f);
                if (data.ApplyModifiedProperties())
                    hasUnsavedChanges = session.HasChanges;
                // Give the remaining height to the viewport after drawing the point fields.
                Rect area = GUILayoutUtility.GetRect(1f, 100f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                DrawViewport(area);
            }
            else
                EditorGUILayout.LabelField("Add a point to place it in the preview.", EditorStyles.miniLabel);
            using EditorGUILayout.VerticalScope footer = new EditorGUILayout.VerticalScope(GUILayout.Height(52f));
            EditorGUILayout.LabelField(status.Length > 0 ? status : hasUnsavedChanges ? "Pending layout" : "Applied layout", EditorStyles.miniLabel);
            using (new StudioButton.RowScope())
            using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
            {
                if (StudioButton.Draw(new GUIContent("Apply", "Save these poses now."), expandWidth: true, minimumHeight: 26f))
                    ApplyLayout();
                if (StudioButton.Draw(new GUIContent("Discard", "Reload poses from the settings group."), expandWidth: true, minimumHeight: 26f))
                    DiscardChanges();
            }
        }
        /// <summary>Draws the source meshes, point guides and active handle.</summary>
        /// <param name="rect">Viewport in window coordinates.</param>
        private void DrawViewport(Rect rect)
        {
            Rect area = viewport.ResolveRect(rect);
            if (navigation.Handle(area, ref orbit, ref pivot, ref distance, ref mode))
                Frame();
            if (mode is 1 or 2)
                mode = session.Rotatable ? 1 : 0;
            // Move the guide meshes with the points using the cached render data.
            for (int index = 0; index < geometrySettings.Magnets.Length; index++)
                geometrySettings.Magnets[index].Position = session.Draft.Points[index].Position;
            viewport.Draw(area, orbit, pivot, distance, geometrySettings, drawMeshes, drawHandle);
            if (Event.current.type == EventType.Used || Event.current.type == EventType.MouseMove && area.Contains(Event.current.mousePosition))
                Repaint();
        }

        /// <summary>Draws point markers and lets the active handle edit the selected pose.</summary>
        /// <param name="layout">Preview geometry with a guide at each point.</param>
        private void DrawHandle(AssemblyProductSettings layout)
        {
            DispenserOutlet point = session.Draft.Points[selected];
            if (!point.IsValid)
                return;
            // Orbit markers show local Y. The outlet arrows show local Z.
            if (Event.current.type == EventType.Repaint)
                for (int index = 0; index < layout.Magnets.Length; index++)
                    if (session.Draft.Points[index] is { IsValid: true } marker)
                    {
                        Quaternion orientation = Quaternion.Euler(marker.Rotation);
                        if (session.Layout == ObjectPointLayout.OrbitCenters)
                            GravityOrbitGizmos.Draw(marker.Position, orientation, index == selected);
                        else
                            StudioOutletHandles.Marker(marker.Position, orientation, index == selected);
                    }

            Vector3 position = point.Position;
            Quaternion rotation = Quaternion.Euler(point.Rotation);
            if (!StudioOutletHandles.Edit(ref position, ref rotation, mode, navigation.Active))
                return;
            Undo.RecordObject(this, "Place " + session.PointName);
            point.Position = position;
            if (mode == 1)
                point.Rotation = rotation.eulerAngles;
            hasUnsavedChanges = session.HasChanges;
            Repaint();
        }

        /// <summary>Lets the user select, add and remove points in the layout draft.</summary>
        private void Points()
        {
            if (!session.Multiple)
                return;
            int count = session.Draft.Points?.Length ?? 0;
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            using (new EditorGUI.DisabledScope(selected <= 0))
                if (GUILayout.Button(new GUIContent("◀", "Edit the previous point."), GUILayout.Width(28f)))
                    selected--;
            string label = session.PointName;
            EditorGUILayout.LabelField(count > 0 ? label + " " + (selected + 1) + " / " + count : "No points", EditorStyles.miniLabel);
            using (new EditorGUI.DisabledScope(selected >= count - 1))
                if (GUILayout.Button(new GUIContent("▶", "Edit the next point."), GUILayout.Width(28f)))
                    selected++;
            if (GUILayout.Button(new GUIContent("+", "Add a new point."), GUILayout.Width(28f)))
            {
                Undo.RecordObject(this, "Add " + label);
                System.Array.Resize(ref session.Draft.Points, count + 1);
                selected = session.Draft.Points.Length - 1;
                session.Draft.Points[selected] = new DispenserOutlet();
                hasUnsavedChanges = session.HasChanges;
                dirty = true;
            }
            using (new EditorGUI.DisabledScope(count <= 1))
                if (GUILayout.Button(new GUIContent("−", "Remove the selected point."), GUILayout.Width(28f)))
                {
                    Undo.RecordObject(this, "Remove " + label);
                    for (int index = selected; index < session.Draft.Points.Length - 1; index++)
                        session.Draft.Points[index] = session.Draft.Points[index + 1];
                    System.Array.Resize(ref session.Draft.Points, session.Draft.Points.Length - 1);
                    selected = Mathf.Min(selected, session.Draft.Points.Length - 1);
                    hasUnsavedChanges = session.HasChanges;
                    dirty = true;
                }
        }
        /// <summary>Rebuilds cached meshes when the source or number of points changes.</summary>
        /// <param name="root">Object displayed in the preview.</param>
        private void RefreshGeometry(GameObject root)
        {
            int count = session.Draft.Points?.Length ?? 0;
            if (!dirty && cached == root && geometrySettings.Magnets.Length == count)
                return;
            geometrySettings.Magnets = new AssemblyMagnet[count];
            for (int index = 0; index < count; index++)
                geometrySettings.Magnets[index] = new AssemblyMagnet { Position = session.Draft.Points[index].Position, PreviewPrefab = session.Portion };
            geometry.Refresh(root, geometrySettings, false);
            if (cached != root)
                Frame();
            cached = root;
            dirty = false;
        }

        /// <summary>Fits the source mesh and valid points inside the preview.</summary>
        private void Frame()
        {
            Bounds bounds = geometry.Bounds(geometrySettings);
            foreach (DispenserOutlet point in session.Draft.Points)
                if (point is { IsValid: true })
                    bounds.Encapsulate(point.Position);
            pivot = bounds.center;
            distance = Mathf.Max(0.2f, bounds.extents.magnitude * 3.5f);
            Repaint();
        }
        #endregion
        #region Transaction
        /// <summary>Applies this layout when the window's save command runs.</summary>
        public override void SaveChanges()
        {
            if (!ApplyLayout())
                throw new System.InvalidOperationException(status);
        }

        /// <summary>Applies the layout and shows the result or validation warning.</summary>
        /// <returns>True if the source accepted the layout.</returns>
        private bool ApplyLayout()
        {
            bool saved = session.Apply(out status);
            if (saved)
                base.SaveChanges();
            Repaint();
            return saved;
        }
        /// <summary>Discards point edits and reloads the source layout.</summary>
        public override void DiscardChanges()
        {
            session.Discard();
            status = string.Empty;
            hasUnsavedChanges = false;
            dirty = true;
            base.DiscardChanges();
            Repaint();
        }
        #endregion
        #endregion
    }
}
