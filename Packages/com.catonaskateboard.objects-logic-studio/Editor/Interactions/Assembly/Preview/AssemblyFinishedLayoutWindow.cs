using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits the mesh composition of each finished product in a 3D preview.</summary>
    internal sealed class AssemblyFinishedLayoutWindow : EditorWindow
    {
        #region Fields

        [Header("Finished Product Layout")]
        [Tooltip("Product or preset that opened this window.")]
        [SerializeField]
        private ObjectLayoutSource source = new ObjectLayoutSource();
        [Tooltip("Working recipe used to preview the finished product.")]
        [SerializeField]
        private AssemblyProductSettings draft = new AssemblyProductSettings();
        [Tooltip("Finished product data read when the layout was opened or last saved.")]
        [SerializeField]
        private string baseline;
        [Tooltip("Index of the finished product open in the preview.")]
        [SerializeField]
        private int variant;
        [Tooltip("Index of the selected mesh part in the current finished product.")]
        [SerializeField]
        private int selected;
        [Tooltip("Active Move, Rotate, Scale or Hand tool.")]
        [SerializeField]
        private int mode;
        [Tooltip("Preview camera pitch and yaw in degrees.")]
        [SerializeField]
        private Vector2 orbit = new Vector2(25f, 145f);
        [Tooltip("Preview camera focus in product space.")]
        [SerializeField]
        private Vector3 pivot;
        [Tooltip("Preview camera distance in local metres.")]
        [SerializeField]
        private float distance = 4f;

        private static readonly string[] savedFields = { "Extended.Draft.AssemblyProduct.Settings.FinishedProducts" };
        private readonly StudioPreviewNavigation navigation = new StudioPreviewNavigation();
        private readonly AssemblyPreviewGeometry geometry = new AssemblyPreviewGeometry();
        private StudioLayoutViewport viewport;
        private Action<PreviewRenderUtility, AssemblyProductSettings> drawMeshes;
        private Action<AssemblyProductSettings> drawHandles;
        private SerializedObject data;
        private GameObject product;
        private GUIContent[] variants;
        private bool dirty = true;
        private bool framePending = true;
        private Vector2 scroll;
        private string status = string.Empty;

        #endregion

        #region Properties

        /// <summary>Draft and prefab or preset receiving the mesh layout.</summary>
        internal ObjectLayoutSource Source => source;
        /// <summary>Mesh parts of the variant currently open in the viewport.</summary>
        private AssemblyFinishedMesh[] Parts => draft.FinishedProducts[variant].MeshParts;
        /// <summary>Mesh part receiving placement edits, if one is selected.</summary>
        private AssemblyFinishedMesh Selection => selected >= 0 && selected < Parts.Length ? Parts[selected] : null;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Opens the finished product layout for the current recipe draft.</summary>
        /// <param name="workspace">Workspace with the selected Assembly Product.</param>
        internal static void Open(ObjectWorkspace workspace)
        {
            AssemblyFinishedLayoutWindow window = GetWindow<AssemblyFinishedLayoutWindow>("Finished Product Layout");
            if (window.hasUnsavedChanges)
                window.status = "Apply or Discard before opening another layout.";
            else
            {
                window.source.Capture(workspace);
                window.variant = window.selected = 0;
                window.framePending = true;
                window.DiscardChanges();
            }
            window.Focus();
        }

        /// <summary>Checks whether a prefab or card has a finished mesh layout waiting for Apply.</summary>
        /// <param name="prefabGuid">GUID of the prefab affected by the operation.</param>
        /// <param name="componentId">File ID of the card, or zero for any card.</param>
        /// <returns>True when a layout may still write to the prefab or card.</returns>
        internal static bool HasPendingFor(string prefabGuid, long componentId)
        {
            if (!HasOpenInstances<AssemblyFinishedLayoutWindow>())
                return false;
            foreach (AssemblyFinishedLayoutWindow window in Resources.FindObjectsOfTypeAll<AssemblyFinishedLayoutWindow>())
                if (window.hasUnsavedChanges && window.source.Uses(prefabGuid, componentId))
                    return true;
            return false;
        }

        /// <summary>Creates the viewport and hooks into source and Undo updates.</summary>
        private void OnEnable()
        {
            data = new SerializedObject(this);
            viewport = new StudioLayoutViewport();
            drawMeshes = geometry.Draw;
            drawHandles = DrawHandles;
            wantsMouseMove = true;
            minSize = new Vector2(740f, 480f);
            saveChangesMessage = "Apply or discard the unsaved finished product layout.";
            EditorApplication.update += UpdateNavigation;
            StudioSourceChanges.Changed += SourceChanged;
            Undo.undoRedoPerformed += Refresh;
            Refresh();
        }

        /// <summary>Frees the preview scene and removes editor subscriptions.</summary>
        private void OnDisable()
        {
            EditorApplication.update -= UpdateNavigation;
            StudioSourceChanges.Changed -= SourceChanged;
            Undo.undoRedoPerformed -= Refresh;
            OnLostFocus();
            viewport?.Dispose();
            data?.Dispose();
        }

        /// <summary>Releases a preset sample retained while this layout was open.</summary>
        private void OnDestroy() => source.ReleasePreset();

        /// <summary>Releases the preview's keyboard and mouse controls.</summary>
        private void OnLostFocus()
        {
            navigation.Release();
            viewport?.ReleaseInput();
        }

        /// <summary>Moves the preview camera while its navigation keys are held.</summary>
        private void UpdateNavigation()
        {
            if (navigation.Tick(orbit, ref pivot))
                Repaint();
        }

        #endregion

        #region Saving

        /// <summary>Saves the layout when confirmed in the window close prompt.</summary>
        public override void SaveChanges()
        {
            if (!Apply())
                throw new InvalidOperationException(status);
        }

        /// <summary>Restores the layout from the current product or preset draft.</summary>
        public override void DiscardChanges()
        {
            if (!source.Edit(Read, out status))
                baseline = null;
            base.DiscardChanges();
            Refresh();
        }

        /// <summary>Reloads the preview after an edit elsewhere when it has no local changes.</summary>
        private void SourceChanged()
        {
            if (!hasUnsavedChanges && baseline != null)
                DiscardChanges();
            else
                Refresh();
        }

        /// <summary>Checks for conflicts and saves the composition through the same path as Magnet Layout.</summary>
        /// <returns>True if the mesh layout was saved.</returns>
        private bool Apply()
        {
            bool saved = source.Apply(workspace =>
            {
                AssemblyProductSettings settings = workspace.Extended.Draft.AssemblyProduct.Settings;
                if (Snapshot(settings) != baseline)
                    throw new InvalidOperationException("Finished Products changed in another window. Discard to reload them.");
                settings.FinishedProducts = ObjectWorkspace.Copy(draft).FinishedProducts;
                if (!AssemblyValidation.ValidateFinishedProducts(workspace.Target.Resolve(), settings, out string warning))
                    throw new InvalidOperationException(warning);
            }, savedFields, Read, out status);
            if (saved)
                base.SaveChanges();
            Refresh();
            return saved;
        }

        /// <summary>Copies the recipe so local mesh edits stay inside the preview until Apply.</summary>
        /// <param name="workspace">Workspace supplying the recipe.</param>
        private void Read(ObjectWorkspace workspace)
        {
            draft = ObjectWorkspace.Copy(workspace.Extended.Draft.AssemblyProduct.Settings);
            baseline = Snapshot(draft);
        }

        /// <summary>Records only the fields this window can write.</summary>
        /// <param name="settings">Recipe with the finished products.</param>
        /// <returns>Serialized list for comparing editor changes.</returns>
        private static string Snapshot(AssemblyProductSettings settings) =>
            JsonUtility.ToJson(new AssemblyProductSettings { FinishedProducts = settings.FinishedProducts });

        /// <summary>Refreshes unsaved status and rebuilds the preview on its next draw.</summary>
        private void Refresh()
        {
            hasUnsavedChanges = baseline != null && Snapshot(draft) != baseline;
            dirty = true;
            Repaint();
        }

        #endregion

        #region Layout

        /// <summary>Shows the finished product preview, part settings and save controls.</summary>
        private void OnGUI()
        {
            if (baseline == null || draft.FinishedProducts.Length == 0 || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.LabelField("Open this layout from Finished Products in the Assembly Product settings.", EditorStyles.wordWrappedLabel);
                return;
            }
            if (dirty)
            {
                product = source.Target.Resolve();
                variant = Mathf.Clamp(variant, 0, draft.FinishedProducts.Length - 1);
                variants = Array.ConvertAll(draft.FinishedProducts, finished => new GUIContent(finished.Flags is not { Length: > 0 }
                    ? "Default" : string.Join(", ", Array.ConvertAll(finished.Flags, flag => flag != null ? flag.name : "Missing flag"))));
                if (product != null)
                    geometry.Refresh(product, draft, true, variant);
                dirty = false;
            }
            if (product == null)
            {
                EditorGUILayout.HelpBox("The product is unavailable. Reopen this layout from its settings.", MessageType.Warning);
                return;
            }
            if (framePending)
            {
                Frame();
                framePending = false;
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                StudioLayoutViewport.DrawTools(ref mode, scale: true);
                if (GUILayout.Button(new GUIContent("Frame All", "Fit the finished product in the preview."), EditorStyles.toolbarButton))
                    Frame();
                int next = EditorGUILayout.Popup(variant, variants, EditorStyles.toolbarPopup, GUILayout.Width(175f));
                if (next != variant)
                {
                    variant = next;
                    selected = 0;
                    geometry.Refresh(product, draft, true, variant);
                    Frame();
                }
                GUILayout.FlexibleSpace();
                StudioLayoutViewport.DrawNavigationHint();
            }

            Rect rect = viewport.ResolveRect(new Rect(0f, 22f, position.width - 362f, position.height - 80f));
            if (navigation.Handle(rect, ref orbit, ref pivot, ref distance, ref mode))
                Frame(Selection);
            viewport.Draw(rect, orbit, pivot, distance, draft, drawMeshes, drawHandles);
            if (Event.current.type == EventType.Used || Event.current.type == EventType.MouseMove && rect.Contains(Event.current.mousePosition))
                Repaint();

            GUILayout.BeginArea(new Rect(position.width - 354f, 28f, 346f, position.height - 88f));
            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawParts();
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(8f, position.height - 52f, position.width - 16f, 48f));
            EditorGUILayout.LabelField(status.Length > 0 ? status : hasUnsavedChanges ? "Pending layout" : "Applied layout", EditorStyles.miniLabel);
            using (new StudioButton.RowScope())
            using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
            {
                if (StudioButton.Draw(new GUIContent("Apply", "Save the mesh parts to the finished products."), expandWidth: true))
                    Apply();
                if (StudioButton.Draw(new GUIContent("Discard", "Reload the mesh parts from the product settings."), expandWidth: true))
                    DiscardChanges();
            }
            GUILayout.EndArea();
        }

        /// <summary>Adds, selects and removes mesh parts and shows the selected part's fields.</summary>
        private void DrawParts()
        {
            data.Update();
            SerializedProperty parts = data.FindProperty("draft.FinishedProducts").GetArrayElementAtIndex(variant)
                .FindPropertyRelative(nameof(AssemblyAppearanceVariant.MeshParts));
            if (parts.arraySize > 0)
            {
                selected = Mathf.Clamp(selected, 0, parts.arraySize - 1);
                GUIContent[] options = Array.ConvertAll(Parts, part => new GUIContent(part?.Mesh != null ? part.Mesh.name : "Unassigned Mesh", "Select this mesh part."));
                selected = GUILayout.SelectionGrid(selected, options, 1, EditorStyles.miniButton);
                if (GUILayout.Button(new GUIContent("Remove Mesh Part", "Remove the selected mesh from this composition.")))
                    parts.DeleteArrayElementAtIndex(selected);
                else
                    AssemblyFinishedMeshControls.Draw(parts.GetArrayElementAtIndex(selected));
            }
            if (StudioButton.Draw(new GUIContent("+ Add Mesh Part", "Add a mesh with its own materials and local placement.")))
            {
                selected = parts.arraySize++;
                parts.GetArrayElementAtIndex(selected).boxedValue = new AssemblyFinishedMesh { Materials = new Material[1] };
            }
            if (data.ApplyModifiedProperties())
            {
                status = string.Empty;
                Refresh();
            }
        }

        #endregion

        #region Viewport

        /// <summary>Draws part markers and applies the active transform tool to the selection.</summary>
        /// <param name="settings">Recipe shown in the viewport.</param>
        private void DrawHandles(AssemblyProductSettings settings)
        {
            for (int index = 0; index < Parts.Length; index++)
            {
                AssemblyFinishedMesh part = Parts[index];
                if (part?.HasValidPose != true)
                    continue;
                Handles.color = index == selected ? new Color(1f, 0.72f, 0.18f) : new Color(0.3f, 0.8f, 0.95f);
                float size = HandleUtility.GetHandleSize(part.Position) * 0.055f;
                if (Handles.Button(part.Position, Quaternion.identity, size, size * 1.3f, Handles.SphereHandleCap))
                    selected = index;
            }
            AssemblyFinishedMesh mesh = Selection;
            if (mesh?.HasValidPose != true || Event.current.alt || navigation.Active || mode == 3)
                return;
            Vector3 position = mesh.Position;
            Quaternion rotation = Quaternion.Euler(mesh.Rotation);
            Vector3 scale = mesh.Scale;
            EditorGUI.BeginChangeCheck();
            switch (mode)
            {
                case 0:
                    position = Handles.PositionHandle(position, rotation);
                    break;
                case 1:
                    rotation = Handles.RotationHandle(rotation, position);
                    break;
                case 2:
                    scale = Handles.ScaleHandle(scale, position, rotation, HandleUtility.GetHandleSize(position));
                    break;
            }
            if (!EditorGUI.EndChangeCheck())
                return;
            Undo.RecordObject(this, "Place finished mesh");
            mesh.Position = position;
            if (mode == 1)
                mesh.Rotation = rotation.eulerAngles;
            mesh.Scale = scale;
            status = string.Empty;
            hasUnsavedChanges = Snapshot(settings) != baseline;
            Repaint();
        }

        /// <summary>Fits the full composition or the selected part in the viewport.</summary>
        /// <param name="part">Part to frame, or null to frame the full layout.</param>
        private void Frame(AssemblyFinishedMesh part = null)
        {
            Bounds bounds = geometry.Bounds(draft, selectedPart: part);
            pivot = bounds.center;
            distance = Mathf.Max(0.2f, bounds.extents.magnitude * 3.5f);
        }

        #endregion

        #endregion
    }
}
