using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Owns the isolated gym, visual instances and the shared viewport camera.</summary>
    internal sealed class TweenGymPreview : IDisposable
    {
        #region Field State

        private readonly StudioLayoutViewport viewport = new StudioLayoutViewport();
        private readonly StudioPreviewNavigation navigation = new StudioPreviewNavigation();
        private readonly List<GameObject> instances = new List<GameObject>();
        private readonly List<GameObject> sceneInstances = new List<GameObject>();
        private readonly Dictionary<string, Transform> bindings = new Dictionary<string, Transform>(StringComparer.Ordinal);
        private readonly Dictionary<string, TweenPreviewPose> poses = new Dictionary<string, TweenPreviewPose>(StringComparer.Ordinal);
        private readonly bool planar;
        private readonly bool usesScene;
        private readonly GameObject sceneTarget;
        private int sceneLayers;
        private Transform demo;
        private bool demoActive = true;
        private GameObject subject;
        private Vector2 orbit;
        private Vector3 pivot;
        private float distance = 6f;
        private int tool;
        private bool orthographic;
        private TweenPlayback playback;
        private static readonly string[] placementTools = { "Move", "Rotate", "Scale" };
        private const string cameraSpeedPreference = "CatOnASkateboard.TweeningStudio.CameraSpeed";

        #endregion

        #region Properties

        /// <summary>Whether the preview camera owns a pointer drag.</summary>
        internal bool Navigating => navigation.Active;
        /// <summary>Whether a short right click completed on a context item.</summary>
        internal bool ContextClick => navigation.ContextClick;
        /// <summary>Whether the gym includes visual context from an open scene.</summary>
        internal bool UsesScene => usesScene;
        /// <summary>Area shared by the preview texture, handle input and pin overlay.</summary>
        internal Rect ViewportRect { get; private set; }

        #endregion

        #region Methods

        /// <summary>Loads an open scene's visual context or one of the bundled gyms into an isolated viewport.</summary>
        /// <param name="planar">True for the XY gym.</param>
        /// <param name="sceneTarget">Object to animate from an open scene, when supplied.</param>
        /// <param name="excludedLayers">Layers to hide from scene context.</param>
        internal TweenGymPreview(bool planar, GameObject sceneTarget = null, int excludedLayers = 0)
        {
            this.planar = planar;
            navigation.Speed = EditorPrefs.GetFloat(cameraSpeedPreference, 2f);
            orbit = planar ? Vector2.zero : new Vector2(18f, 35f);
            usesScene = sceneTarget != null && sceneTarget.scene.IsValid() && sceneTarget.scene.isLoaded;
            if (usesScene)
            {
                this.sceneTarget = sceneTarget;
                CopyScene(excludedLayers);
                if (demo != null)
                    return;
            }
            string path = "Packages/com.catonaskateboard.tweening-studio/Editor/Gyms/Tween Gym " + (planar ? "2D" : "3D") + ".unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
            {
                Scene scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    foreach (GameObject root in scene.GetRootGameObjects())
                    {
                        GameObject visual = TweenPreviewPrefab.Copy(root);
                        viewport.AddPreviewObject(visual);
                        if (root.name == "Tween Target")
                            demo = visual.transform;
                    }
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
            if (demo == null)
            {
                GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                marker.name = "Tween Target";
                Object.DestroyImmediate(marker.GetComponent<Collider>());
                marker.hideFlags = HideFlags.HideAndDontSave;
                if (planar)
                    marker.transform.localScale = new Vector3(1f, 1f, 0.1f);
                viewport.AddPreviewObject(marker);
                demo = marker.transform;
            }
        }

        /// <summary>Rebuilds prefab visual proxies and resolves their named targets.</summary>
        /// <param name="context">Saved or temporary gym layout.</param>
        /// <param name="subjectPrefab">Prefab used for Root when a separate subject is required.</param>
        /// <param name="excludedLayers">Layers hidden in the gym's imported scene.</param>
        internal void Rebuild(TweenGymContext context, GameObject subjectPrefab, int excludedLayers)
        {
            playback?.Stop(TweenStop.Restore);
            playback = null;
            if (subject != null)
                Object.DestroyImmediate(subject);
            if (usesScene && sceneTarget != null && sceneLayers != excludedLayers)
                CopyScene(excludedLayers);
            if (subjectPrefab != null)
            {
                subject = TweenPreviewPrefab.Copy(subjectPrefab);
                viewport.AddPreviewObject(subject);
                if (usesScene)
                {
                    subject.transform.SetParent(demo.parent, false);
                    subject.transform.SetLocalPositionAndRotation(demo.localPosition, demo.localRotation);
                    subject.transform.localScale = demo.localScale;
                }
                else
                {
                    subject.transform.localPosition = demo.localPosition;
                }
            }
            foreach (GameObject instance in instances)
                if (instance != null)
                    Object.DestroyImmediate(instance);
            instances.Clear();
            bindings.Clear();
            foreach (TweenGymObject entry in context.Objects)
            {
                GameObject view = entry?.Prefab != null ? TweenPreviewPrefab.Copy(entry.Prefab) : null;
                instances.Add(view);
                if (view == null)
                    continue;
                viewport.AddPreviewObject(view);
                Place(view.transform, entry);
                if (!string.IsNullOrWhiteSpace(entry.Slot))
                {
                    Transform binding = TweenPreset.ResolveHierarchy(view.transform, entry.Path ?? string.Empty);
                    if (!bindings.TryAdd(entry.Slot, binding))
                        bindings[entry.Slot] = null;
                }
            }
            if (subject != null)
                bindings[TweenPreset.Root] = subject.transform;
            else if (usesScene || !bindings.ContainsKey(TweenPreset.Root))
                bindings[TweenPreset.Root] = demo;
            demo.gameObject.SetActive(bindings[TweenPreset.Root] == demo && demoActive);
        }

        /// <summary>Updates a preview prop in place so a gizmo can keep its drag target.</summary>
        /// <param name="transform">Visual proxy for the prop.</param>
        /// <param name="entry">Current placement settings.</param>
        internal void Place(Transform transform, TweenGymObject entry)
        {
            transform.SetLocalPositionAndRotation(entry.Position, Quaternion.Euler(entry.Rotation));
            transform.localScale = entry.Scale;
        }

        /// <summary>Rebuilds visual proxies for the source scene while keeping its camera position.</summary>
        /// <param name="excludedLayers">Layers whose renderers should be skipped.</param>
        private void CopyScene(int excludedLayers)
        {
            foreach (GameObject instance in sceneInstances)
                Object.DestroyImmediate(instance);
            sceneInstances.Clear();
            sceneLayers = excludedLayers;
            foreach (GameObject root in sceneTarget.scene.GetRootGameObjects())
            {
                if ((root.hideFlags & HideFlags.HideAndDontSave) == HideFlags.HideAndDontSave
                    && root.transform != sceneTarget.transform.root)
                    continue;
                GameObject visual = TweenPreviewPrefab.Copy(root, sceneTarget.transform, out Transform selectedCopy, excludedLayers);
                viewport.AddPreviewObject(visual);
                sceneInstances.Add(visual);
                if (selectedCopy != null)
                {
                    demo = selectedCopy;
                    demoActive = selectedCopy.gameObject.activeSelf;
                }
            }
        }

        /// <summary>Finds the visual proxy driven by a named track.</summary>
        /// <param name="slot">Binding from the tween preset.</param>
        /// <returns>Resolved target, or null for a missing or ambiguous binding.</returns>
        internal Transform Target(string slot)
        {
            if (string.IsNullOrEmpty(slot))
                return null;
            if (bindings.TryGetValue(slot, out Transform target))
                return target;
            return TweenPreset.ResolveHierarchy(bindings[TweenPreset.Root], TweenPreset.HierarchyPath(slot));
        }

        /// <summary>Finds the reference pose captured before the current preview sample.</summary>
        /// <param name="slot">Binding from the tween preset.</param>
        /// <returns>Starting transform in its available spaces.</returns>
        internal TweenPreviewPose Pose(string slot) => poses.TryGetValue(slot, out TweenPreviewPose pose) ? pose : default;

        /// <summary>Finds the proxy root of a context entry.</summary>
        /// <param name="index">Index in the context list.</param>
        /// <returns>Root transform of the preview instance, when present.</returns>
        internal Transform Instance(int index) => index >= 0 && index < instances.Count && instances[index] != null
            ? instances[index].transform : null;

        /// <summary>Captures start values using a fresh validated snapshot and samples the timeline.</summary>
        /// <param name="preset">Preset currently displayed in the window.</param>
        /// <param name="time">Requested timeline time.</param>
        /// <param name="warning">Reason the preview cannot bind the preset.</param>
        internal void Refresh(TweenPreset preset, float time, out string warning)
        {
            playback?.Stop(TweenStop.Restore);
            playback = null;
            poses.Clear();
            foreach (KeyValuePair<string, Transform> binding in bindings)
                if (binding.Value != null)
                    poses.Add(binding.Key, new TweenPreviewPose(binding.Value));
            if (preset?.Tracks != null)
                foreach (TweenTrack track in preset.Tracks)
                    if (track != null && !string.IsNullOrEmpty(track.Slot) && !poses.ContainsKey(track.Slot)
                        && Target(track.Slot) is Transform target)
                        poses.Add(track.Slot, new TweenPreviewPose(target));
            warning = string.Empty;
            if (preset != null && TweenPlayback.TryBind(preset, Target, out playback, out warning))
                playback.Capture();
            Sample(time);
        }

        /// <summary>Updates the sampled pose without rebuilding the bindings.</summary>
        /// <param name="time">Timeline position in seconds.</param>
        internal void Sample(float time) => playback?.Sample(time);

        /// <summary>Finds the screen position of a point in the handle viewport.</summary>
        /// <param name="local">Point relative to the preview.</param>
        /// <returns>Screen position used to place the spline's actions.</returns>
        internal Vector2 HandleToScreenPoint(Vector2 local) => viewport.HandleToScreenPoint(local);

        /// <summary>Draws the viewport with shared transform tools, camera gestures and overlays.</summary>
        /// <param name="rect">Available pane inside the editor window.</param>
        /// <param name="selection">Target used by the Frame shortcut.</param>
        /// <param name="handles">Draws the track and editing handles in scene coordinates.</param>
        /// <param name="focused">Whether the Tweening Studio window owns editor input.</param>
        /// <param name="hasContextAction">Reports whether the right press hit a spline item.</param>
        /// <param name="editPlacement">Whether the Prefabs panel can use the placement tools and Hand mode.</param>
        internal void Draw(Rect rect, Transform selection, Action<int> handles, bool focused, Func<bool> hasContextAction, bool editPlacement)
        {
            rect = viewport.ResolveRect(rect);
            ViewportRect = rect;
            Event current = Event.current;
            bool pointer = current.isMouse && rect.Contains(current.mousePosition);
            bool probe = pointer && current.type == EventType.MouseDown && current.button == 1
                && !current.alt && GUIUtility.hotControl == 0;
            if (probe)
                viewport.Draw(rect, orbit, pivot, distance, handles, (_, _) => { }, DrawOverlay, planar || orthographic);
            float previousSpeed = navigation.Speed;
            int activeTool = editPlacement ? tool : 0;
            if ((focused || pointer) && navigation.Handle(rect, ref orbit, ref pivot, ref distance, ref activeTool, planar,
                rightClickMenu: probe && hasContextAction(), scaleMouseSpeed: true))
                Frame(selection);
            if (navigation.Speed != previousSpeed)
                EditorPrefs.SetFloat(cameraSpeedPreference, navigation.Speed);
            if (editPlacement)
                tool = Mathf.Clamp(activeTool, 0, placementTools.Length - 1);
            if (!probe && (focused || pointer || current.type is EventType.Layout or EventType.Repaint))
                viewport.Draw(rect, orbit, pivot, distance, handles, (_, _) => { }, DrawOverlay, planar || orthographic);
        }

        /// <summary>Draws the shared tool buttons and the preview camera mode.</summary>
        internal void DrawPlacementTools() => tool = GUILayout.Toolbar(tool, placementTools, EditorStyles.miniButton);

        /// <summary>Draws camera actions independently from prefab manipulation.</summary>
        /// <param name="selection">Target framed by the camera.</param>
        /// <param name="width">Width available for the viewport toolbar.</param>
        internal void DrawNavigation(Transform selection, float width)
        {
            if (GUILayout.Button(new GUIContent("Frame", "Frame the selected target (F)."), EditorStyles.toolbarButton))
                Frame(selection);
            if (!planar)
                orthographic = GUILayout.Toggle(orthographic, new GUIContent("Ortho", "Use orthographic projection."),
                    EditorStyles.toolbarButton);
            const string speedHint = "Adjust mouse movement and camera flight. In 3D, scroll while holding the right mouse button to change speed.";
            GUILayout.Label(new GUIContent("Camera Speed", speedHint), EditorStyles.miniLabel);
            float speed = GUILayout.HorizontalSlider(navigation.Speed, 0.01f, Mathf.Max(30f, navigation.Speed), GUILayout.Width(84f));
            GUILayout.Label(new GUIContent(navigation.Speed.ToString("0.##"), speedHint), EditorStyles.miniLabel, GUILayout.Width(42f));
            if (speed != navigation.Speed)
            {
                navigation.Speed = speed;
                EditorPrefs.SetFloat(cameraSpeedPreference, navigation.Speed);
            }
            GUILayout.FlexibleSpace();
            if (width >= 565f)
                GUILayout.Label(planar ? "Middle drag · Scroll" : "RMB + WASD/QE · Alt + drag · Middle drag", EditorStyles.miniLabel);
        }

        /// <summary>Shows clickable markers over props while editing context placement.</summary>
        /// <param name="selected">Index already selected in the context list.</param>
        /// <returns>Clicked prop index or the existing selection.</returns>
        internal int PickInstance(int selected)
        {
            if (tool == 3)
                return selected;
            for (int index = 0; index < instances.Count; index++)
            {
                Transform instance = Instance(index);
                if (instance == null || index == selected)
                    continue;
                float radius = HandleUtility.GetHandleSize(instance.position) * 0.05f;
                if (Handles.Button(instance.position, Quaternion.identity, radius, radius, Handles.SphereHandleCap))
                    return index;
            }
            return selected;
        }

        /// <summary>Follows continuous camera input and reports a change.</summary>
        /// <returns>True when the editor window should repaint.</returns>
        internal bool Tick() => !planar && navigation.Tick(orbit, ref pivot);

        /// <summary>Releases input when the preview loses focus.</summary>
        internal void Release()
        {
            navigation.Release();
            viewport.ReleaseInput();
        }

        /// <summary>Disposes the private preview scene and releases pointer capture.</summary>
        public void Dispose()
        {
            Release();
            viewport.Dispose();
        }

        /// <summary>Centers the preview around the chosen target and its child geometry.</summary>
        /// <param name="selection">Track or context target to frame.</param>
        internal void Frame(Transform selection)
        {
            Transform target = selection != null ? selection : demo;
            Bounds bounds = new Bounds(target.position, Vector3.one);
            foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(renderer.bounds);
            pivot = bounds.center;
            distance = Mathf.Max(0.5f, bounds.size.magnitude * 2.4f);
        }

        /// <summary>Draws a grid in the active plane and hands off editing to the window.</summary>
        /// <param name="handles">Track and transform overlay callback.</param>
        private void DrawOverlay(Action<int> handles)
        {
            if (Event.current.type == EventType.Repaint)
                DrawGrid();
            handles(tool);
        }

        /// <summary>Draws the construction grid beneath the visible prefab geometry.</summary>
        private void DrawGrid()
        {
            CompareFunction previousDepth = Handles.zTest;
            Handles.zTest = CompareFunction.LessEqual;
            try
            {
                using Handles.DrawingScope colors = new Handles.DrawingScope(new Color(0.53f, 0.59f, 0.65f, 0.20f));
                float step = Mathf.Pow(2f, Mathf.Floor(Mathf.Log(Mathf.Max(0.1f, distance * 0.1f), 2f)));
                const int gridRadius = 12;
                float edge = step * gridRadius;
                Vector3 center = new Vector3(Mathf.Round(pivot.x / step) * step,
                    planar ? Mathf.Round(pivot.y / step) * step : -0.5f,
                    planar ? 0.1f : Mathf.Round(pivot.z / step) * step);
                Vector3 depth = planar ? Vector3.up : Vector3.forward;
                for (int index = -gridRadius; index <= gridRadius; index++)
                {
                    Vector3 x = center + Vector3.right * index * step;
                    Vector3 y = center + depth * index * step;
                    Handles.DrawLine(x - depth * edge, x + depth * edge);
                    Handles.DrawLine(y - Vector3.right * edge, y + Vector3.right * edge);
                }
            }
            finally
            {
                Handles.zTest = previousDepth;
            }
        }

        #endregion
    }
}
