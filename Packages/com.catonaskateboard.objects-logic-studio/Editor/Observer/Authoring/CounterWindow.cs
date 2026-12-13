using CatOnASkateboard.StudioColors.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Sets up money counters and order timers on the HUD or in the world.</summary>
    internal sealed class CounterWindow : EditorWindow
    {
        #region Types

        /// <summary>Chooses which value the counter displays.</summary>
        private enum CounterKind { Money, OrderTimer }
        /// <summary>Chooses between a HUD label and 3D text.</summary>
        private enum CounterDisplay { Hud, World }

        #endregion

        #region Serialized Fields

        [Header("Counter")]
        [Tooltip("Show collected money or the order timer.")]
        [SerializeField]
        private CounterKind kind;
        [Tooltip("Place the counter on the scene HUD or use 3D text.")]
        [SerializeField]
        private CounterDisplay display;
        [Tooltip("Assign a counter to select it in the Inspector.")]
        [SerializeField]
        private MonoBehaviour existing;
        [Tooltip("Parent for the world counter. Leave empty to place it at the scene root.")]
        [SerializeField]
        private Transform parent;
        [Tooltip("Position relative to the parent, or a world position if there is no parent.")]
        [SerializeField]
        private Vector3 offset;
        [Tooltip("Rotation in degrees, relative to the parent if assigned.")]
        [SerializeField]
        private Vector3 rotation;
        [Tooltip("World text font. Leave empty to use the TextMesh Pro default.")]
        [SerializeField]
        private TMP_FontAsset font;
        [Tooltip("Size of the 3D text in world units.")]
        [SerializeField]
        [Range(0.05f, 5f)]
        private float fontSize = 0.5f;
        [Tooltip("Turn the world text to face the Hover Observer camera.")]
        [SerializeField]
        private bool faceCamera;
        [Tooltip("Customer to time. Leave empty to follow the latest visible customer in this scene.")]
        [SerializeField]
        private ObjectAvailableOrders customer;
        private Vector2 scroll;

        #endregion

        #region Methods

        #region Window

        /// <summary>Opens the counter setup window.</summary>
        //[MenuItem("Tools/Objects Logic Studio Counters")]
        private static void Open()
        {
            GetWindow<CounterWindow>("Counters").minSize = new Vector2(340f, 220f);
        }

        /// <summary>Shows placement settings for world counters and customer selection for timers.</summary>
        private void OnGUI()
        {
            using EditorGUILayout.ScrollViewScope view = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = view.scrollPosition;
            using SerializedObject data = new SerializedObject(this);
            foreach (string name in new[] { "kind", "display", "existing" })
                StudioFieldGUI.PropertyField(data.FindProperty(name));
            if (existing != null)
            {
                if (StudioButton.Draw(new GUIContent("Select Counter", "Show this counter in the Inspector.")))
                    Selection.activeObject = existing;
                data.ApplyModifiedProperties();
                return;
            }
            if (display == CounterDisplay.World)
            {
                StudioFieldGUI.PropertyField(data.FindProperty("parent"));
                StudioVectorControls.Draw(data.FindProperty("offset"));
                StudioVectorControls.Draw(data.FindProperty("rotation"), -180f, 180f);
                foreach (string name in new[] { "font", "fontSize", "faceCamera" })
                    StudioFieldGUI.PropertyField(data.FindProperty(name));
                if (kind == CounterKind.OrderTimer)
                    StudioFieldGUI.PropertyField(data.FindProperty("customer"));
            }
            data.ApplyModifiedProperties();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (StudioButton.Draw(new GUIContent("Create Counter", "Add the counter to the active scene.")))
                    Create();
        }

        #endregion

        #region Creation

        /// <summary>Validates placement and creates the counter in one Undo group.</summary>
        private void Create()
        {
            // Check world-only settings before opening the Undo group.
            if (display == CounterDisplay.World && (!InteractionValues.Finite(offset) || !InteractionValues.Finite(rotation)
                || !InteractionValues.Positive(fontSize) || parent != null && EditorUtility.IsPersistent(parent)))
            {
                Debug.LogWarning("Use a scene parent, finite offset and rotation, and a positive text size.");
                return;
            }
            int group = Undo.GetCurrentGroup();
            if (display == CounterDisplay.World)
                CreateWorld();
            else
                CreateHud();
            Undo.CollapseUndoOperations(group);
            if (existing != null)
            {
                Selection.activeObject = existing;
                EditorSceneManager.MarkSceneDirty(existing.gameObject.scene);
            }
        }

        /// <summary>Places 3D text and assigns it to the selected counter component.</summary>
        private void CreateWorld()
        {
            GameObject root = new GameObject(kind == CounterKind.Money ? "Money Counter 3D" : "Order Timer 3D");
            Undo.RegisterCreatedObjectUndo(root, "Create spatial counter");
            if (parent != null)
                Undo.SetTransformParent(root.transform, parent, "Parent spatial counter");
            root.transform.localPosition = offset;
            root.transform.localRotation = Quaternion.Euler(rotation);
            TextMeshPro text = Undo.AddComponent<TextMeshPro>(root);
            text.font = font != null ? font : TMP_Settings.defaultFontAsset;
            text.fontSize = fontSize;
            text.text = kind == CounterKind.Money ? "0$" : "Order 00:00";
            text.raycastTarget = false;
            // Connect the label and, for a timer, its optional customer.
            existing = kind == CounterKind.Money ? Undo.AddComponent<CollectedPriceHud>(root) : Undo.AddComponent<OrderTimerHud>(root);
            using SerializedObject data = new SerializedObject(existing);
            data.FindProperty("spatialText").objectReferenceValue = text;
            if (kind == CounterKind.OrderTimer)
                data.FindProperty("customer").objectReferenceValue = customer;
            data.ApplyModifiedProperties();
            if (faceCamera)
                Undo.AddComponent<CounterFacing>(root);
        }

        /// <summary>Finds or adds the counter on the shared gameplay Canvas.</summary>
        private void CreateHud()
        {
            // Create the shared HUD only if the active scene has none.
            ObjectSceneHud hud = ObjectSceneHudAuthoring.Find(EditorSceneManager.GetActiveScene());
            if (hud == null)
            {
                hud = ObjectSceneHudAuthoring.Build();
                Undo.RegisterCreatedObjectUndo(hud.gameObject, "Create gameplay HUD");
            }
            if (kind == CounterKind.OrderTimer)
            {
                existing = OrderTimerHudAuthoring.Build(hud.transform, hud.GetComponent<Canvas>());
                return;
            }
            // Keep the existing money label if the HUD already has one.
            CollectedPriceHud counter = hud.GetComponentInChildren<CollectedPriceHud>(true);
            if (counter != null)
            {
                existing = counter;
                return;
            }
            RectTransform label = ObjectUiAuthoring.CreateRect("Money Counter", hud.transform);
            Undo.RegisterCreatedObjectUndo(label.gameObject, "Create money HUD");
            label.anchorMin = label.anchorMax = label.pivot = new Vector2(0f, 1f);
            label.anchoredPosition = new Vector2(40f, -40f);
            label.sizeDelta = new Vector2(250f, 48f);
            Text text = Undo.AddComponent<Text>(label.gameObject);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 24;
            text.raycastTarget = false;
            existing = Undo.AddComponent<CollectedPriceHud>(label.gameObject);
            using SerializedObject data = new SerializedObject(existing);
            data.FindProperty("text").objectReferenceValue = text;
            data.ApplyModifiedProperties();
        }

        #endregion

        #endregion
    }
}
