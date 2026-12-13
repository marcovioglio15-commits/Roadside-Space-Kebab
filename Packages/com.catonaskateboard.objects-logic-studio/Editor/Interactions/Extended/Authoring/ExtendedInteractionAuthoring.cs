using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Adds and removes extended interaction cards in an open prefab with Undo.</summary>
    internal static class ExtendedInteractionAuthoring
    {
        #region Methods

        #region Structure

        /// <summary>Adds the Object Item used for contacts, state and consumption receipts.</summary>
        /// <param name="target">Selected editable prefab branch.</param>
        /// <returns>The existing or newly added item component.</returns>
        internal static ObjectItem Prepare(GameObject target)
        {
            // A passive contact target can use Object Item on its own.
            Validate(target);
            ObjectItem item = target.GetComponent<ObjectItem>();
            if (item == null)
                item = Undo.AddComponent<ObjectItem>(target);
            ObjectAuthoringSave.Save(target);
            return item;
        }

        /// <summary>Adds the requested card and prepares any components it needs.</summary>
        /// <param name="target">Open prefab branch receiving the component.</param>
        /// <param name="kind">Type of card to add.</param>
        /// <returns>New card saved on the prefab.</returns>
        internal static ObjectExtendedInteraction Add(GameObject target, ExtendedInteractionKind kind)
        {
            Validate(target);
            if (kind == ExtendedInteractionKind.TemporaryWeapon && !ObjectStructureChanges.CanAdd(target, typeof(ObjectTemporaryWeapon), out string warning))
                throw new InvalidOperationException(warning);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Add object interaction");
            // The card and any new dependencies share one Undo step.
            if (target.GetComponent<ObjectItem>() == null)
                Undo.AddComponent<ObjectItem>(target);
            ObjectExtendedInteraction feature = kind switch
            {
                ExtendedInteractionKind.ObjectDegradation => Undo.AddComponent<ObjectDegradation>(target),
                ExtendedInteractionKind.Knockback => Undo.AddComponent<ObjectKnockback>(target),
                ExtendedInteractionKind.GravityGenerator => Undo.AddComponent<ObjectGravityGenerator>(target),
                ExtendedInteractionKind.ElasticDeformation => Undo.AddComponent<ObjectElasticDeformation>(target),
                ExtendedInteractionKind.DirtTrail => Undo.AddComponent<ObjectDirtTrail>(target),
                ExtendedInteractionKind.Deathbox => Undo.AddComponent<ObjectDeathbox>(target),
                ExtendedInteractionKind.PresenceCap => Undo.AddComponent<ObjectPresenceCap>(target),
                ExtendedInteractionKind.TemporaryWeapon => Undo.AddComponent<ObjectTemporaryWeapon>(target),
                ExtendedInteractionKind.SpraySauce => Undo.AddComponent<ObjectSpraySauce>(target),
                ExtendedInteractionKind.AvailableOrders => Undo.AddComponent<ObjectAvailableOrders>(target),
                ExtendedInteractionKind.PlayAmbient => Undo.AddComponent<ObjectAmbient>(target),
                ExtendedInteractionKind.Slice => Undo.AddComponent<ObjectSlice>(target),
                ExtendedInteractionKind.SpawnManagement => Undo.AddComponent<ObjectSpawnManager>(target),
                ExtendedInteractionKind.AssemblyStation => Undo.AddComponent<ObjectAssemblyStation>(target),
                ExtendedInteractionKind.AssemblyProduct => Undo.AddComponent<ObjectAssemblyProduct>(target),
                ExtendedInteractionKind.ModifyByContact => Undo.AddComponent<ObjectContactModifier>(target),
                ExtendedInteractionKind.Dialogue => Undo.AddComponent<ObjectDialogue>(target),
                ExtendedInteractionKind.Outline => Undo.AddComponent<ObjectOutline>(target),
                ExtendedInteractionKind.Unlock => Undo.AddComponent<ObjectInteractionUnlock>(target),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            using (SerializedObject data = new SerializedObject(feature))
            {
                data.FindProperty("interactionName").stringValue = kind == ExtendedInteractionKind.Unlock
                    ? "Availability Rule" : kind == ExtendedInteractionKind.AvailableOrders ? "Available Orders" : ObjectNames.NicifyVariableName(kind.ToString());
                data.ApplyModifiedProperties();
            }
            if (feature is ObjectOutline outline)
                OutlineAuthoring.Rebuild(outline);
            if (feature is ObjectElasticDeformation or ObjectSpraySauce)
                ElasticAuthoring.Prepare(target);
            if (feature is ObjectAssemblyStation station)
                AssemblyAuthoring.Prepare(station);
            ObjectAuthoringSave.Save(target);
            Undo.CollapseUndoOperations(group);
            return feature;
        }

        /// <summary>Removes the selected card and saves the open prefab.</summary>
        /// <param name="feature">Component represented by the selected card.</param>
        internal static void Remove(ObjectExtendedInteraction feature)
        {
            Validate(feature.gameObject);
            GameObject target = feature.gameObject;
            Undo.DestroyObjectImmediate(feature);
            ObjectAuthoringSave.Save(target);
        }

        /// <summary>Checks that Prefab Mode is open on an editable object.</summary>
        /// <param name="target">Object that will receive the structural edit.</param>
        private static void Validate(GameObject target)
        {
            if (!ObjectAuthoringSave.TryValidate(target, out string warning) || EditorUtility.IsPersistent(target)
                || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException(warning.Length > 0 ? warning : "Open the prefab workspace in Edit mode first.");
        }

        #endregion

        #endregion
    }
}
