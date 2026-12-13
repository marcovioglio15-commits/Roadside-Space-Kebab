using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Builds field menus with typed Copy and Paste, colors and tool-specific update commands.</summary>
    [InitializeOnLoad]
    public static class StudioFieldMenu
    {
        #region State

        internal static StudioPropertyValue Clipboard { get; set; }
        private static SerializedProperty next;
        internal static SerializedProperty NextProperty => next;

        /// <summary>Lets the owning tool add menu actions for this field.</summary>
        public static event Action<GenericMenu, SerializedProperty> Populate;
        /// <summary>Tells the owning tool that a delayed edit changed its draft.</summary>
        public static event Action<UnityEngine.Object> Changed;
        /// <summary>Lets the owning tool record Undo before a delayed edit.</summary>
        public static event Action<UnityEngine.Object> BeforeChange;
        /// <summary>Protects delayed commands from workspace selection changes.</summary>
        public static event Action<UnityEngine.Object, string, List<Func<bool>>> CollectGuards;
        /// <summary>Lets a tool replace Copy and Paste when local references need mapping.</summary>
        public static event Func<GenericMenu, SerializedProperty[], bool> ClipboardMenu;

        #endregion

        #region Methods

        #region Menus

        /// <summary>Adds the Studio menu actions to native Unity property menus.</summary>
        static StudioFieldMenu()
        {
            EditorApplication.contextualPropertyMenu += AddItems;
        }

        /// <summary>Associates the next custom scalar widget with its serialized field.</summary>
        /// <param name="property">Property whose raw value will be drawn next.</param>
        public static void Next(SerializedProperty property)
        {
            next = property;
        }

        /// <summary>Passes the property to the next control and returns its label or value argument.</summary>
        /// <typeparam name="T">Widget argument type.</typeparam>
        /// <param name="property">Serialized field represented by the widget.</param>
        /// <param name="argument">Unchanged label or value passed to the native widget.</param>
        /// <returns>The supplied widget argument.</returns>
        public static T Value<T>(SerializedProperty property, T argument)
        {
            Next(property);
            return argument;
        }

        /// <summary>Retrieves and clears the pending serialized association.</summary>
        /// <returns>The next custom widget's property, or null for a transient UI field.</returns>
        internal static SerializedProperty TakeNext()
        {
            SerializedProperty property = next;
            next = null;
            return property;
        }

        /// <summary>Opens the Studio menu when the user right-clicks the label or value.</summary>
        /// <param name="rect">Complete visible field rectangle.</param>
        /// <param name="property">Field represented by this control.</param>
        public static void Context(Rect rect, SerializedProperty property)
        {
            // Handle the click before the text or popup control opens its own menu.
            if (property == null || Event.current.type != EventType.ContextClick || !rect.Contains(Event.current.mousePosition))
                return;
            GenericMenu menu = new GenericMenu();
            AddItems(menu, property);
            menu.ShowAsContext();
            Event.current.Use();
        }

        /// <summary>Adds Studio commands using the copied value and the field's owner and path.</summary>
        /// <param name="menu">Menu that receives the field actions.</param>
        /// <param name="property">Clicked serialized field.</param>
        private static void AddItems(GenericMenu menu, SerializedProperty property)
        {
            // Limit these commands to fields owned by the Studio packages.
            if (!(property.serializedObject.targetObject.GetType().Namespace ?? string.Empty).StartsWith("CatOnASkateboard", StringComparison.Ordinal))
                return;
            UnityEngine.Object owner = property.serializedObject.targetObject;
            string path = property.propertyPath;
            StudioPropertyValue copied = new StudioPropertyValue(property);
            Func<bool> guard = Guard(owner, path);
            bool handled = TryClipboard(menu, new[] { property });
            if (!handled)
                menu.AddItem(new GUIContent("Copy"), false, () => Clipboard = copied);
            if (!handled && GUI.enabled && !EditorApplication.isPlayingOrWillChangePlaymode && Clipboard != null && Clipboard.Accepts(property))
            {
                StudioPropertyValue pasted = Clipboard;
                menu.AddItem(new GUIContent("Paste"), false, () => Paste(owner, path, pasted, guard));
            }
            else if (!handled)
                menu.AddDisabledItem(new GUIContent("Paste"));
            int count = menu.GetItemCount();
            Populate?.Invoke(menu, property);
            if (menu.GetItemCount() == count)
                Unavailable(menu);
            StudioFieldColors.Menu(menu, StudioFieldColors.Key(property));
        }

        /// <summary>Adds typed Copy and Paste to a UI Toolkit field.</summary>
        /// <typeparam name="T">Field value type.</typeparam>
        /// <param name="field">Existing field receiving the menu.</param>
        /// <param name="accepts">Optional reference or value compatibility check.</param>
        public static void Attach<T>(BaseField<T> field, Func<T, bool> accepts = null)
        {
            // Paste uses the field's value setter so its normal change callback still runs.
            field.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                T copied = field.value;
                evt.menu.AppendAction("Copy", action => Clipboard = new StudioPropertyValue(copied,
                    copied is Enum enumeration ? enumeration.GetType() : typeof(T)));
                if (field.enabledInHierarchy && !EditorApplication.isPlayingOrWillChangePlaymode && Clipboard != null
                    && Clipboard.TryRead(out T pasted) && (accepts == null || accepts(pasted)))
                    evt.menu.AppendAction("Paste", action => field.value = pasted);
                else
                    evt.menu.AppendAction("Paste", null, DropdownMenuAction.Status.Disabled);
                evt.menu.AppendAction("Update Same Preset", null, DropdownMenuAction.Status.Disabled);
                evt.menu.AppendAction("Update All", null, DropdownMenuAction.Status.Disabled);
                evt.StopPropagation();
            }));
        }

        /// <summary>Shows disabled update commands for fields with no matching prefab interaction.</summary>
        /// <param name="menu">Field menu being assembled.</param>
        public static void Unavailable(GenericMenu menu)
        {
            menu.AddDisabledItem(new GUIContent("Update Same Preset", "This field has no assigned interaction preset."));
            menu.AddDisabledItem(new GUIContent("Update All", "This field does not map to a prefab interaction."));
        }

        #endregion

        #region Persistence

        /// <summary>Uses the first registered handler that supplies Copy and Paste for these fields.</summary>
        /// <param name="menu">Context menu receiving Copy and Paste.</param>
        /// <param name="properties">Complete field selection represented by the menu.</param>
        /// <returns>True when one registered tool supplied both clipboard commands.</returns>
        public static bool TryClipboard(GenericMenu menu, SerializedProperty[] properties)
        {
            if (ClipboardMenu == null)
                return false;
            foreach (Func<GenericMenu, SerializedProperty[], bool> handler in ClipboardMenu.GetInvocationList())
                if (handler(menu, properties))
                    return true;
            return false;
        }

        /// <summary>Builds a check that a menu click still belongs to the field's original edit session.</summary>
        /// <param name="owner">Object storing the field.</param>
        /// <param name="path">Serialized field route.</param>
        /// <returns>A check that rejects destroyed owners and changed workspace selections.</returns>
        public static Func<bool> Guard(UnityEngine.Object owner, string path)
        {
            // The same draft object may be reused after the window switches to another prefab.
            List<Func<bool>> guards = new List<Func<bool>>();
            CollectGuards?.Invoke(owner, path, guards);
            return () => owner != null && guards.TrueForAll(check => check());
        }

        /// <summary>Pastes a compatible value and tells the owning window to refresh.</summary>
        /// <param name="owner">Original serialized owner.</param>
        /// <param name="path">Original field route.</param>
        /// <param name="value">Typed Clipboard snapshot.</param>
        /// <param name="guard">Selection-lifetime check captured when opening the menu.</param>
        private static void Paste(UnityEngine.Object owner, string path, StudioPropertyValue value, Func<bool> guard)
        {
            // Find the property again because its original wrapper belonged to the draw pass.
            if (!guard() || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            using SerializedObject data = new SerializedObject(owner);
            SerializedProperty property = data.FindProperty(path);
            if (!value.Accepts(property))
                return;
            RecordChange(owner);
            value.Apply(property);
            data.ApplyModifiedProperties();
            Notify(owner);
        }

        /// <summary>Creates a menu callback that reopens the field and edits it if the session still matches.</summary>
        /// <param name="property">Field receiving the menu selection.</param>
        /// <param name="change">Writes the selected value to a fresh property.</param>
        /// <returns>A callback that records Undo and refreshes the owning draft after a change.</returns>
        public static GenericMenu.MenuFunction DelayedEdit(SerializedProperty property, Action<SerializedProperty> change)
        {
            UnityEngine.Object owner = property.serializedObject.targetObject;
            string path = property.propertyPath;
            Func<bool> guard = Guard(owner, path);
            return () =>
            {
                if (!guard() || EditorApplication.isPlayingOrWillChangePlaymode)
                    return;
                using SerializedObject data = new SerializedObject(owner);
                SerializedProperty current = data.FindProperty(path);
                if (current == null)
                    return;
                RecordChange(owner);
                change(current);
                if (data.ApplyModifiedProperties())
                    Notify(owner);
            };
        }

        /// <summary>Notifies the window about an edit and repaints editor views.</summary>
        /// <param name="owner">Edited draft, component or asset.</param>
        public static void Notify(UnityEngine.Object owner)
        {
            Changed?.Invoke(owner);
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        /// <summary>Lets listeners record the draft before a delayed field or section edit.</summary>
        /// <param name="owner">Draft, component or asset receiving the change.</param>
        public static void RecordChange(UnityEngine.Object owner)
        {
            BeforeChange?.Invoke(owner);
        }

        #endregion

        #endregion
    }
}
