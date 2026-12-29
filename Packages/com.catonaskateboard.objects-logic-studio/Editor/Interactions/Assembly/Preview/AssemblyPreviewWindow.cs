using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows a 3D preview for placing recipe, fill and contact magnets.</summary>
    internal sealed class AssemblyPreviewWindow : EditorWindow
    {
        #region Serialized Fields

        [Header("Preview")]
        [Tooltip("Draft and saved layout used by this preview.")]
        [SerializeField]
        private AssemblyLayoutSession session = new AssemblyLayoutSession();
        [Tooltip("Index of the magnet selected for editing.")]
        [SerializeField]
        private int selected;
        [Tooltip("Active preview tool. Move, rotate, scale or hand.")]
        [SerializeField]
        private int mode;
        [Tooltip("Show how the product and attached pieces look after finalization.")]
        [SerializeField]
        private bool completed;
        private int completedVariant = -1;
        private GUIContent[] completedLooks;
        [Tooltip("Saved camera orbit angles for this preview.")]
        [SerializeField]
        private Vector2 orbit = new Vector2(25f, 145f);
        [Tooltip("Point the preview camera turns around, in the model's local space.")]
        [SerializeField]
        private Vector3 pivot;
        [Tooltip("Distance from the preview camera to its focus point.")]
        [SerializeField]
        private float distance = 4f;

        #endregion

        #region State

        private readonly StudioPreviewNavigation navigation = new StudioPreviewNavigation();
        private readonly AssemblyPreviewGeometry geometry = new AssemblyPreviewGeometry();
        private StudioLayoutViewport viewport;
        private System.Action<PreviewRenderUtility, AssemblyProductSettings> drawMeshes;
        private System.Action<AssemblyProductSettings> drawHandles;
        private SerializedObject data;
        private GameObject cachedRoot;
        private bool dirty = true;
        private bool resolvePending = true;
        private GameObject resolvedRoot;
        private bool framePending = true;
        private Vector2 scroll;
        private string status = string.Empty;
        private GUIContent[] magnetLabels = System.Array.Empty<GUIContent>();

        #endregion

        #region Properties

        /// <summary>Draft that receives this window's layout edits on Apply.</summary>
        internal ObjectLayoutSource Source => session.Source;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Checks whether an open layout has changes for the prefab being edited.</summary>
        /// <param name="prefabGuid">GUID of the prefab involved.</param>
        /// <param name="componentId">Card file ID, or zero for any card on the prefab.</param>
        /// <returns>True if the prefab or card has unapplied layout edits.</returns>
        internal static bool HasPendingFor(string prefabGuid, long componentId)
        {
            if (!HasOpenInstances<AssemblyPreviewWindow>())
                return false;
            foreach (AssemblyPreviewWindow window in Resources.FindObjectsOfTypeAll<AssemblyPreviewWindow>())
                if (window.session.HasPendingFor(prefabGuid, componentId))
                    return true;
            return false;
        }


        /// <summary>Opens Magnet Layout from the current product draft.</summary>
        /// <param name="workspace">Workspace holding the recipe.</param>
        /// <param name="product">Product card that opened the preview.</param>
        internal static void Open(ObjectWorkspace workspace, ObjectAssemblyProduct product)
        {
            AssemblyPreviewWindow window = GetWindow<AssemblyPreviewWindow>("Magnet Layout");
            if (!window.CanOpen())
                return;
            window.session.Read(workspace, product);
            window.ShowLayout("Magnet Layout");
        }

        /// <summary>Opens the placement preview for one Actual Item Fill step.</summary>
        /// <param name="workspace">Workspace with the container draft.</param>
        /// <param name="threshold">Count that identifies the step being edited.</param>
        internal static void OpenFill(ObjectWorkspace workspace, int threshold)
        {
            AssemblyPreviewWindow window = GetWindow<AssemblyPreviewWindow>("Fill Magnet Layout");
            if (!window.CanOpen())
                return;
            try
            {
                window.session.ReadFill(workspace, threshold);
                window.ShowLayout("Fill Magnet Layout");
            }
            catch (System.InvalidOperationException exception)
            {
                Debug.LogWarning(exception.Message);
            }
        }

        /// <summary>Opens the placement preview for the contact magnets.</summary>
        /// <param name="workspace">Workspace with the Contact Modification draft.</param>
        internal static void OpenContact(ObjectWorkspace workspace)
        {
            AssemblyPreviewWindow window = GetWindow<AssemblyPreviewWindow>("Contact Magnet Layout");
            if (!window.CanOpen())
                return;
            window.session.ReadContact(workspace);
            window.ShowLayout("Contact Magnet Layout");
        }

        /// <summary>Checks that the current layout is saved or discarded before switching.</summary>
        /// <returns>True if another layout can open.</returns>
        private bool CanOpen()
        {
            if (!session.HasChanges)
                return true;
            status = "Apply or Discard before opening another layout.";
            Show();
            return false;
        }

        /// <summary>Clears the previous selection and requests a fresh view for the new layout.</summary>
        /// <param name="title">Window title for the layout type.</param>
        private void ShowLayout(string title)
        {
            titleContent = new GUIContent(title);
            selected = 0;
            completed = false;
            completedVariant = -1;
            status = string.Empty;
            dirty = framePending = resolvePending = true;
            hasUnsavedChanges = false;
            Show();
        }

        /// <summary>Creates the preview viewport and listens for asset, Undo and draft edits.</summary>
        private void OnEnable()
        {
            // Give the viewport its own preview scene and draw callbacks.
            data = new SerializedObject(this);
            viewport = new StudioLayoutViewport();
            drawMeshes = geometry.Draw;
            drawHandles = DrawHandles;
            wantsMouseMove = true;
            hasUnsavedChanges = session.HasChanges;
            saveChangesMessage = "Apply or discard the unsaved magnet layout changes.";
            minSize = new Vector2(740f, 480f);
            EditorApplication.hierarchyChanged += Refresh;
            EditorApplication.projectChanged += Refresh;
            StudioSourceChanges.Changed += Refresh;
            Undo.undoRedoPerformed += Refresh;
            StudioFieldMenu.Changed += FieldChanged;
            EditorApplication.update += UpdateNavigation;
        }

        /// <summary>Removes editor subscriptions and frees the preview when the window is disabled.</summary>
        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= Refresh;
            EditorApplication.projectChanged -= Refresh;
            StudioSourceChanges.Changed -= Refresh;
            Undo.undoRedoPerformed -= Refresh;
            StudioFieldMenu.Changed -= FieldChanged;
            EditorApplication.update -= UpdateNavigation;
            navigation.Release();
            data?.Dispose();
            data = null;
            viewport?.Dispose();
            viewport = null;
        }

        /// <summary>Releases any preset sample the preview was keeping open.</summary>
        private void OnDestroy()
        {
            session.Source.ReleasePreset();
        }

        /// <summary>Marks the layout and preview mesh list for a refresh after edits or Undo.</summary>
        private void Refresh()
        {
            session.Refresh();
            resolvePending = true;
            hasUnsavedChanges = session.HasChanges;
            // Read meshes and materials on the next draw.
            dirty = true;
            Repaint();
        }

        /// <summary>Refreshes after a field menu applies a delayed edit to this window.</summary>
        /// <param name="edited">Object that received the menu edit.</param>
        private void FieldChanged(Object edited)
        {
            if (edited == this)
                Refresh();
        }

        /// <summary>Releases the mouse and movement keys when the preview loses focus.</summary>
        private void OnLostFocus()
        {
            navigation.Release();
        }

        /// <summary>Repaints while held navigation keys move the preview camera.</summary>
        private void UpdateNavigation()
        {
            // Keep moving between key events while navigation owns the keys.
            if (navigation.Tick(orbit, ref pivot))
                Repaint();
        }

        #endregion

        #region Layout

        /// <summary>Draws the viewport, selected magnet fields and Apply or Discard buttons.</summary>
        private void OnGUI()
        {
            // Look up the source only when it changes so dragging handles can reuse the same model.
            if (resolvePending)
            {
                resolvedRoot = session.Target.Resolve();
                resolvePending = false;
            }
            GameObject root = resolvedRoot;
            if (root == null || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.LabelField("Reopen the layout from its interaction settings.", EditorStyles.wordWrappedLabel);
                return;
            }
            AssemblyProductSettings settings = session.Draft.Settings;
            if (settings?.Magnets == null)
            {
                EditorGUILayout.LabelField("Reopen the layout after adding magnets in the interaction settings.", EditorStyles.wordWrappedLabel);
                return;
            }
            if (dirty || cachedRoot != root)
            {
                int variants = settings.FinishedProducts?.Length ?? 0;
                if (completedVariant < 0 || completedVariant >= variants)
                    completedVariant = variants == 0 ? -1 : Mathf.Max(0, settings.FindFinishedProduct(null));
                completedLooks = new GUIContent[variants];
                for (int index = 0; index < variants; index++)
                    completedLooks[index] = new GUIContent(settings.FinishedProducts[index]?.Flags is { Length: 0 }
                        ? $"Product {index + 1} · Default" : $"Product {index + 1}");
                geometry.Refresh(session.PreviewPrefab != null ? session.PreviewPrefab : root, settings, completed, completedVariant);
                RefreshMagnetLabels(settings);
                cachedRoot = root;
                dirty = false;
            }
            if (framePending)
            {
                Frame(settings);
                framePending = false;
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                StudioLayoutViewport.DrawTools(ref mode, scale: !session.IsContact);
                if (GUILayout.Button(new GUIContent("Frame All", "Fit the model and all magnet guides in view."), EditorStyles.toolbarButton, GUILayout.Width(80f)))
                    Frame(settings);
                if (!session.IsItemFill && !session.IsContact)
                {
                    EditorGUI.BeginChangeCheck();
                    completed = GUILayout.Toggle(completed, new GUIContent("Completed", "Preview the product and ingredients after finalization."),
                        EditorStyles.toolbarButton, GUILayout.Width(80f));
                    if (completed && completedLooks.Length > 1)
                        completedVariant = EditorGUILayout.Popup(completedVariant, completedLooks, EditorStyles.toolbarPopup, GUILayout.Width(120f));
                    if (EditorGUI.EndChangeCheck())
                        Refresh();
                }
                GUILayout.FlexibleSpace();
                StudioLayoutViewport.DrawNavigationHint();
            }
            Rect viewport = new Rect(0f, 22f, Mathf.Max(200f, position.width - 390f), position.height - 78f);
            DrawViewport(viewport, settings);
            GUILayout.BeginArea(new Rect(viewport.xMax + 6f, 28f, 378f, position.height - 90f));
            scroll = EditorGUILayout.BeginScrollView(scroll);
            using (new ObjectStudioFieldLayout(195f))
                DrawSelection(settings);
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(8f, position.height - 52f, position.width - 16f, 48f));
            EditorGUILayout.LabelField(status.Length > 0 ? status : hasUnsavedChanges ? "Pending layout" : "Applied layout", EditorStyles.miniLabel);
            using (new StudioButton.RowScope())
            using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
            {
                if (StudioButton.Draw(new GUIContent("Apply", "Save these placements now."), expandWidth: true, minimumHeight: 26f))
                    ApplyLayout();
                if (StudioButton.Draw(new GUIContent("Discard", "Reload the magnet layout from the parent draft."), expandWidth: true, minimumHeight: 26f))
                    DiscardChanges();
            }
            GUILayout.EndArea();
        }

        /// <summary>Shows controls for the selected magnet, or the background alone for an empty contact layout.</summary>
        /// <param name="settings">Current layout in the preview.</param>
        private void DrawSelection(AssemblyProductSettings settings)
        {
            data.Update();
            if (session.IsContact)
                ContactMagnetControls.DrawBackground(data.FindProperty("session.contact.Settings.PreviewPrefab"), resolvedRoot);
            if (settings.Magnets.Length == 0)
            {
                EditorGUILayout.LabelField("Add magnets in the interaction settings to place them here.", EditorStyles.wordWrappedLabel);
                CommitSelection();
                return;
            }
            selected = Mathf.Clamp(selected, 0, settings.Magnets.Length - 1);
            SelectMagnet(GUILayout.SelectionGrid(selected, magnetLabels, 1, EditorStyles.miniButton));
            EditorGUILayout.Space(8f);
            SerializedProperty magnet = data.FindProperty(session.IsContact ? "session.contact.Settings.Magnets" : "session.Draft.Settings.Magnets").GetArrayElementAtIndex(selected);
            if (session.IsContact)
                ContactMagnetControls.DrawMagnet(magnet);
            else if (session.IsItemFill)
                InventoryFillMagnetControls.Pose(magnet);
            else
                AssemblyControls.DrawMagnet(magnet);
            CommitSelection();
        }

        /// <summary>Refreshes preview geometry after a field changes in the layout draft.</summary>
        private void CommitSelection()
        {
            // Contact magnets have their own settings and need the display poses copied over.
            if (data.ApplyModifiedProperties())
            {
                if (session.IsContact)
                    session.RefreshContactProjection();
                dirty = true;
                hasUnsavedChanges = session.HasChanges;
                Repaint();
            }
        }

        /// <summary>Refreshes the selector labels after the layout changes.</summary>
        /// <param name="settings">Current layout with magnet names.</param>
        private void RefreshMagnetLabels(AssemblyProductSettings settings)
        {
            magnetLabels = new GUIContent[settings.Magnets.Length];
            for (int index = 0; index < magnetLabels.Length; index++)
                magnetLabels[index] = new GUIContent((index + 1) + ". " + (settings.Magnets[index]?.Name ?? "Missing magnet"),
                    "Select this magnet.");
        }

        /// <summary>Selects a magnet and clears focus from the previous magnet's fields.</summary>
        /// <param name="index">Magnet chosen in the list or viewport.</param>
        private void SelectMagnet(int index)
        {
            if (selected == index)
                return;
            selected = index;
            GUI.FocusControl(null);
            Repaint();
        }

        /// <summary>Saves the layout when the user confirms Unity's close prompt.</summary>
        public override void SaveChanges()
        {
            if (!ApplyLayout())
                throw new System.InvalidOperationException(status);
        }

        /// <summary>Applies the edited magnets and shows any warning beside the buttons.</summary>
        /// <returns>True if the layout saved.</returns>
        private bool ApplyLayout()
        {
            bool saved = session.Apply(out status);
            if (saved)
                base.SaveChanges();
            Refresh();
            return saved;
        }

        /// <summary>Reloads the layout from the parent draft and clears this window's changes.</summary>
        public override void DiscardChanges()
        {
            session.Discard();
            status = string.Empty;
            base.DiscardChanges();
            Refresh();
        }

        #endregion

        #region Viewport

        /// <summary>Runs preview navigation and draws the meshes and handles together.</summary>
        /// <param name="rect">Viewport rectangle in window coordinates.</param>
        /// <param name="settings">Current magnet layout.</param>
        private void DrawViewport(Rect rect, AssemblyProductSettings settings)
        {
            Rect area = viewport.ResolveRect(rect);
            if (navigation.Handle(area, ref orbit, ref pivot, ref distance, ref mode))
                FrameSelection(settings);
            viewport.Draw(area, orbit, pivot, distance, settings, drawMeshes, drawHandles);
            if (Event.current.type == EventType.Used || Event.current.type == EventType.MouseMove && area.Contains(Event.current.mousePosition))
                Repaint();
        }

        /// <summary>Draws magnet markers and uses Unity handles to move, rotate or scale the selection.</summary>
        /// <param name="settings">Magnet layout being edited.</param>
        private void DrawHandles(AssemblyProductSettings settings)
        {
            // Mark valid magnets even when they have no preview prefab.
            for (int index = 0; index < settings.Magnets.Length; index++)
            {
                AssemblyMagnet marker = settings.Magnets[index];
                if (!AssemblyValidation.ValidMagnet(marker))
                    continue;
                Handles.color = index == selected ? new Color(1f, 0.72f, 0.18f) : new Color(0.3f, 0.8f, 0.95f);
                float size = HandleUtility.GetHandleSize(marker.Position) * 0.06f;
                if (Handles.Button(marker.Position, Quaternion.identity, size, size * 1.3f, Handles.SphereHandleCap))
                    SelectMagnet(index);
                Handles.Label(marker.Position + Vector3.up * size * 2f, marker.Name);
            }
            if (selected < 0 || selected >= settings.Magnets.Length || Event.current.alt || navigation.Active || mode == 3)
                return;
            AssemblyMagnet magnet = settings.Magnets[selected];
            if (!AssemblyValidation.ValidMagnet(magnet))
                return;
            // Allow scale only for recipe and fill magnets.
            Vector3 position = magnet.Position;
            Quaternion rotation = Quaternion.Euler(magnet.Rotation);
            Vector3 scale = magnet.Scale;
            EditorGUI.BeginChangeCheck();
            switch (mode)
            {
                case 0:
                    position = Handles.PositionHandle(position, rotation);
                    break;
                case 1:
                    rotation = Handles.RotationHandle(rotation, position);
                    break;
                case 2 when !session.IsContact:
                    scale = Handles.ScaleHandle(scale, position, rotation, HandleUtility.GetHandleSize(position));
                    break;
            }
            if (!EditorGUI.EndChangeCheck())
                return;
            Undo.RecordObject(this, "Place assembly magnet");
            magnet.Position = position;
            magnet.Rotation = rotation.eulerAngles;
            magnet.Scale = scale;
            if (session.IsContact)
                session.SetContactPose(selected, position, magnet.Rotation);
            hasUnsavedChanges = session.HasChanges;
            Repaint();
        }

        /// <summary>Moves the camera focus and zoom to the selected magnet.</summary>
        /// <param name="settings">Current layout and guides.</param>
        private void FrameSelection(AssemblyProductSettings settings)
        {
            // Frame the whole model when no magnet is selected.
            if (selected < 0 || selected >= settings.Magnets.Length)
            {
                Frame(settings);
                return;
            }
            Bounds bounds = geometry.Bounds(settings, selected);
            pivot = bounds.center;
            distance = Mathf.Max(0.2f, bounds.extents.magnitude * 3.5f);
            Repaint();
        }

        /// <summary>Fits the model, guides and magnet positions in the preview.</summary>
        /// <param name="settings">Current layout and guides.</param>
        private void Frame(AssemblyProductSettings settings)
        {
            Bounds bounds = geometry.Bounds(settings);
            pivot = bounds.center;
            distance = Mathf.Max(0.2f, bounds.extents.magnitude * 3.5f);
            Repaint();
        }

        #endregion

        #endregion
    }
}
