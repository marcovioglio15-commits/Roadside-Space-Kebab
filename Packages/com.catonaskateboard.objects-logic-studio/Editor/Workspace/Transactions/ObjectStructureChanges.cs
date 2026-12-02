using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps Add and Remove reversible and checks references before saving structural edits.</summary>
    internal static class ObjectStructureChanges
    {
        #region Methods

        #region Staging

        /// <summary>Stages an interaction addition without writing the prefab.</summary>
        /// <param name="state">Workspace receiving the change.</param>
        /// <param name="target">Existing prefab branch.</param>
        /// <param name="type">Registered component type.</param>
        internal static void Add(ObjectWorkspace state, GameObject target, Type type)
        {
            ObjectWorkspaceTarget route = new ObjectWorkspaceTarget();
            route.Capture(target, 0);
            state.Structure.Add(new ObjectStructureChange { Target = route, TypeName = type.FullName, Add = true });
            state.Persist();
        }

        /// <summary>Stages removal of the exact selected component.</summary>
        /// <param name="state">Workspace receiving the change.</param>
        /// <param name="feature">Existing component to remove.</param>
        internal static void Remove(ObjectWorkspace state, ObjectInteraction feature)
        {
            ObjectWorkspaceTarget route = new ObjectWorkspaceTarget();
            route.Capture(feature.gameObject, 0);
            long id = ObjectWorkspaceTarget.FileId(feature);
            if (!state.Structure.Exists(change => !change.Add && change.ComponentId == id && change.Target.PrefabGuid == route.PrefabGuid))
                state.Structure.Add(new ObjectStructureChange { Target = route, TypeName = feature.GetType().FullName, ComponentId = id });
            state.Persist();
        }

        #endregion

        #region Validation

        /// <summary>Checks missing objects, required Grab components and references to components being removed.</summary>
        /// <param name="state">Workspace containing the planned operations.</param>
        /// <param name="warning">Receives the first problem.</param>
        /// <returns>True when every structural operation is safe to apply.</returns>
        internal static bool Validate(ObjectWorkspace state, out string warning)
        {
            warning = string.Empty;
            HashSet<ObjectInteraction> removed = new HashSet<ObjectInteraction>();
            GameObject root = null;
            foreach (ObjectStructureChange change in state.Structure)
            {
                if (change.Target.PrefabGuid != state.Target.PrefabGuid)
                    continue;
                GameObject target = change.Target.Resolve();
                Type type = ResolveType(change.TypeName);
                if (target == null || type == null || !ObjectAuthoringSave.TryValidate(target, out warning))
                {
                    warning = "The object or interaction is no longer available.";
                    return false;
                }
                if (change.Add)
                {
                    bool addingGrab = state.Structure.Exists(other => other.Add && other.Target.ObjectPath == change.Target.ObjectPath
                        && other.Target.PrefabGuid == change.Target.PrefabGuid && other.TypeName == typeof(ObjectGrab).FullName);
                    if (!CanAdd(target, type, out warning, addingGrab))
                        return false;
                    continue;
                }
                ObjectInteraction feature = Find(change);
                if (feature == null)
                {
                    warning = "The interaction to remove is no longer available.";
                    return false;
                }
                removed.Add(feature);
                root = feature.transform.root.gameObject;
            }
            return removed.Count == 0 || CanRemove(root, removed, out warning);
        }

        /// <summary>Checks component multiplicity and the required Grab action before adding an interaction.</summary>
        /// <param name="target">Destination object.</param>
        /// <param name="type">Registered interaction type.</param>
        /// <param name="warning">Reason the component cannot be added here.</param>
        /// <param name="addingGrab">Whether the same transaction also creates Grab on this object.</param>
        /// <returns>True when the selected interaction can be added.</returns>
        internal static bool CanAdd(GameObject target, Type type, out string warning, bool addingGrab = false)
        {
            warning = string.Empty;
            if (type.IsDefined(typeof(DisallowMultipleComponent), true) && target.GetComponent(type) != null)
                warning = "This object already has " + ObjectInteractionCatalog.Find(type).Name + ".";
            else if (type == typeof(ObjectTemporaryWeapon) && target.GetComponent<ObjectGrab>() == null)
                warning = "Add Grab before Temporary Weapon.";
            else if ((type == typeof(ObjectDrop) || type == typeof(ObjectThrow)) && !addingGrab && target.GetComponent<ObjectGrab>() == null)
                warning = "Add Grab before Drop or Throw.";
            return warning.Length == 0;
        }

        /// <summary>Protects remaining component references and release dependencies before removal.</summary>
        /// <param name="root">Prefab hierarchy being edited.</param>
        /// <param name="removed">Exact components removed together from this prefab.</param>
        /// <param name="warning">First surviving dependency that needs attention.</param>
        /// <returns>True when the selected components may be removed together.</returns>
        internal static bool CanRemove(GameObject root, HashSet<ObjectInteraction> removed, out string warning)
        {
            warning = string.Empty;
            // Only surviving components can retain links that the operation would break.
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
            {
                if (component == null || component is Transform || component is ObjectInteraction interaction && removed.Contains(interaction))
                    continue;
                if (component is (ObjectRelease or ObjectTemporaryWeapon) && component.TryGetComponent(out ObjectGrab grab) && removed.Contains(grab))
                {
                    warning = "Remove Drop, Throw and Temporary Weapon before Grab.";
                    return false;
                }
                using SerializedObject data = new SerializedObject(component);
                using SerializedProperty property = data.GetIterator();
                while (property.Next(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference
                        && property.objectReferenceValue is ObjectInteraction reference && removed.Contains(reference))
                    {
                        warning = component.name + " still uses " + reference.InteractionName + ". Change that link first.";
                        return false;
                    }
            }
            return true;
        }

        /// <summary>Resolves only registered interaction types.</summary>
        /// <param name="name">Saved full type name.</param>
        /// <returns>The registered component type or null.</returns>
        internal static Type ResolveType(string name)
        {
            foreach (ObjectInteractionCatalog.Entry entry in ObjectInteractionCatalog.Entries)
                if (entry.Type.FullName == name)
                    return entry.Type;
            return null;
        }

        /// <summary>Finds the exact existing component represented by a removal.</summary>
        /// <param name="change">Saved object and component identity.</param>
        /// <returns>The component or null.</returns>
        private static ObjectInteraction Find(ObjectStructureChange change)
        {
            GameObject target = change.Target.Resolve();
            if (target != null)
                foreach (ObjectInteraction feature in target.GetComponents<ObjectInteraction>())
                    if (ObjectWorkspaceTarget.FileId(feature) == change.ComponentId)
                        return feature;
            return null;
        }

        #endregion

        #region Applying

        /// <summary>Applies validated operations inside the caller's Undo group.</summary>
        /// <param name="state">Workspace containing the selected prefab's operations.</param>
        /// <returns>The last added interaction, or null when only removals were applied.</returns>
        internal static ObjectInteraction Apply(ObjectWorkspace state)
        {
            ObjectInteraction created = null;
            List<ObjectStructureChange> changes = state.Structure.FindAll(change => change.Target.PrefabGuid == state.Target.PrefabGuid);
            // Add Grab first so newly added release components see their required owner.
            changes.Sort((left, right) => Priority(left).CompareTo(Priority(right)));
            foreach (ObjectStructureChange change in changes)
            {
                GameObject target = change.Target.Resolve();
                if (!change.Add)
                {
                    Undo.DestroyObjectImmediate(Find(change));
                    continue;
                }
                created = Create(target, ResolveType(change.TypeName), true);
                Prepare(created);
            }
            if (changes.Count > 0)
                ObjectAuthoringSave.Save(state.Target.Resolve());
            return created;
        }

        /// <summary>Creates a disabled default interaction for configuration after Add.</summary>
        /// <param name="target">Prefab object receiving the component.</param>
        /// <param name="type">Validated interaction type.</param>
        /// <param name="recordUndo">Whether the target belongs to a live Prefab Mode workspace.</param>
        /// <returns>The new component with its standard catalog name.</returns>
        internal static ObjectInteraction Create(GameObject target, Type type, bool recordUndo)
        {
            ObjectInteraction feature = (ObjectInteraction)(recordUndo ? Undo.AddComponent(target, type) : target.AddComponent(type));
            if (feature == null)
                throw new InvalidOperationException("Unity could not add this interaction.");
            using SerializedObject data = new SerializedObject(feature);
            data.FindProperty("interactionName").stringValue = ObjectInteractionCatalog.Name(feature);
            data.FindProperty("m_Enabled").boolValue = false;
            if (recordUndo)
                data.ApplyModifiedProperties();
            else
                data.ApplyModifiedPropertiesWithoutUndo();
            return feature;
        }

        /// <summary>Adds Grab before release actions and removes it after dependent actions.</summary>
        /// <param name="change">Staged component operation.</param>
        /// <returns>The dependency order used by the transaction.</returns>
        private static int Priority(ObjectStructureChange change)
        {
            return change.TypeName == typeof(ObjectGrab).FullName ? change.Add ? 0 : 3 : change.Add ? 1 : 2;
        }

        /// <summary>Prepares existing visual and staging dependencies in Edit mode.</summary>
        /// <param name="feature">New or imported component.</param>
        internal static void Prepare(ObjectInteraction feature)
        {
            switch (feature)
            {
                case ObjectOutline outline:
                    OutlineAuthoring.Rebuild(outline);
                    break;
                case ObjectElasticDeformation or ObjectSpraySauce:
                    ElasticAuthoring.Prepare(feature.gameObject);
                    break;
                case ObjectAssemblyStation station:
                    AssemblyAuthoring.Prepare(station);
                    break;
                case ObjectSpawnManager manager:
                    if (manager.Settings.Mode == SpawnManagementMode.DayFlow || manager.Settings.Animation.Enabled)
                        InteractionStagingAuthoring.Prepare(manager, "Spawn Staging");
                    if (manager.Settings.Mode == SpawnManagementMode.DayFlow)
                        SpawnFlowAuthoring.Prepare(manager);
                    break;
            }
        }

        #endregion

        #endregion
    }
}
