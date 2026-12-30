using System.Collections.Generic;
using UnityEngine;
using Guid = System.Guid;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Routes assembly input and tracks recipes that share one table.</summary>
    internal static class AssemblyInteractionRegistry
    {
        #region State

        private static readonly List<ObjectAssemblyStation> items = new List<ObjectAssemblyStation>();
        private static readonly Dictionary<ObjectAssemblyStation, InteractionButton> bindings = new Dictionary<ObjectAssemblyStation, InteractionButton>();
        private static readonly InteractionInputRouter input = new InteractionInputRouter();
        private static readonly HoverPhysics physics = new HoverPhysics();
        private static bool dirty = true;
        private static int revision = -1;

        #endregion

        #region Properties

        /// <summary>Action already used by assembly this frame.</summary>
        internal static Guid Consumed { get; private set; }
        /// <summary>Enabled tables available to the dismantle input driver.</summary>
        internal static IReadOnlyList<ObjectAssemblyStation> Stations => items;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Finds active tables and resets their contact timers when Play starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            // Rebuild even if OnEnable did not run because scene reload is off.
            Reset();
            items.Clear();
            foreach (ObjectAssemblyStation station in Object.FindObjectsByType<ObjectAssemblyStation>())
                if (station.isActiveAndEnabled)
                {
                    items.Add(station);
                    station.InitializeContact();
                }
        }

        /// <summary>Adds the table and asks the assembly and dismantle input drivers to refresh.</summary>
        /// <param name="station">Table becoming active.</param>
        internal static void Register(ObjectAssemblyStation station)
        {
            if (!items.Contains(station))
                items.Add(station);
            dirty = true;
            SingleInteractionRegistry.Invalidate();
        }

        /// <summary>Removes the table from both assembly and dismantle selection.</summary>
        /// <param name="station">Table leaving the active list.</param>
        internal static void Unregister(ObjectAssemblyStation station)
        {
            items.Remove(station);
            dirty = true;
            SingleInteractionRegistry.Invalidate();
        }

        /// <summary>Clears subscriptions when the observer loses or replaces the player.</summary>
        internal static void Reset()
        {
            input.Reset();
            bindings.Clear();
            Consumed = Guid.Empty;
            dirty = true;
            revision = -1;
        }

        #endregion

        #region Recipe Alternatives

        /// <summary>Checks whether another recipe already uses this table's output surface.</summary>
        /// <param name="station">Station trying to use the table.</param>
        /// <param name="previous">Existing product that can be replaced, if any.</param>
        /// <returns>True if another recipe holds the table with a different product.</returns>
        internal static bool HasOtherProduct(ObjectAssemblyStation station, ObjectAssemblyProduct previous)
        {
            foreach (ObjectAssemblyStation other in items)
                if (other != station && SharesChoices(station, other) && other.CurrentProduct is ObjectAssemblyProduct product
                    && product != previous)
                    return true;
            return false;
        }

        /// <summary>Collects waiting ingredients from recipes that share this table and trigger.</summary>
        /// <param name="station">Recipe collecting the ingredients.</param>
        /// <param name="ingredients">List that receives each waiting ingredient once.</param>
        /// <param name="refresh">True to check whether the waiting pieces still qualify before transfer.</param>
        internal static void CollectPending(ObjectAssemblyStation station, List<ObjectGrab> ingredients, bool refresh = true)
        {
            foreach (ObjectAssemblyStation other in items)
                if (SharesChoices(station, other))
                    other.Pending.Collect(ingredients, refresh);
        }

        /// <summary>Tracks changes to the waiting stack across the table's recipes.</summary>
        /// <param name="station">Station that owns the dismantle command.</param>
        /// <returns>Sum of the participating stations' placement revisions.</returns>
        internal static ulong PendingRevision(ObjectAssemblyStation station)
        {
            // Dismantle holds and camera strikes use this to detect a changed stack.
            ulong revision = 0;
            foreach (ObjectAssemblyStation other in items)
                if (SharesChoices(station, other))
                    revision += other.Pending.Revision;
            return revision;
        }

        /// <summary>Releases waiting pieces from every recipe sharing this table.</summary>
        /// <param name="station">Table whose stack is being dismantled.</param>
        internal static void ReleasePending(ObjectAssemblyStation station)
        {
            // Dismantle needs the original body settings before it moves the pieces away.
            foreach (ObjectAssemblyStation other in items)
                if (SharesChoices(station, other))
                    other.Pending.Release();
        }

        /// <summary>Collects the recipes that can still use this table for the shared preview.</summary>
        /// <param name="station">Station owning the waiting ingredients.</param>
        /// <param name="choices">List to fill with available recipes.</param>
        internal static void CollectChoices(ObjectAssemblyStation station, List<ObjectAssemblyStation> choices)
        {
            choices.Clear();
            foreach (ObjectAssemblyStation other in items)
                if (SharesChoices(station, other) && other.CanPlan)
                    choices.Add(other);
        }

        /// <summary>Checks that a proposal uses all pieces already waiting on the table.</summary>
        /// <param name="station">Recipe testing the proposed pieces.</param>
        /// <param name="ingredients">Pieces included in the proposal.</param>
        /// <returns>True if the proposal keeps all waiting ingredients.</returns>
        internal static bool IncludesPending(ObjectAssemblyStation station, IReadOnlyList<ObjectGrab> ingredients)
        {
            // Only pieces already placed on a magnet are required here.
            foreach (ObjectAssemblyStation other in items)
                if (SharesChoices(station, other) && !other.Pending.IsIncluded(ingredients))
                    return false;
            return true;
        }

        /// <summary>Checks for a withdrawn ingredient across every recipe on the table.</summary>
        /// <param name="station">Station evaluating a physical contact.</param>
        /// <param name="item">Object moved by a different interaction.</param>
        /// <returns>True while a recipe on this table is still blocking the ingredient's return.</returns>
        internal static bool IsWithdrawn(ObjectAssemblyStation station, ObjectItem item)
        {
            // Share the withdrawal so another recipe cannot snap the removed piece back.
            foreach (ObjectAssemblyStation other in items)
                if (SharesChoices(station, other) && other.Pending.IsWithdrawn(item))
                    return true;
            return false;
        }

        /// <summary>Checks whether another recipe also fits or wins the choice.</summary>
        /// <param name="station">Station proposing a new product.</param>
        /// <param name="ingredients">Starting ingredients in insertion order.</param>
        /// <param name="complete">True if these ingredients already complete the proposed recipe.</param>
        /// <param name="contact">Accidental ingredient that already touched a shared participant, if any.</param>
        /// <returns>True if this recipe must wait or yield to another card.</returns>
        internal static bool IsAmbiguous(ObjectAssemblyStation station, IReadOnlyList<ObjectGrab> ingredients, bool complete, ObjectGrab contact = null)
        {
            // Keep recipes that could still use these pieces after an earlier magnet is filled.
            foreach (ObjectAssemblyStation other in items)
            {
                if (other == station || !SharesChoices(station, other) || !other.CanPlan
                    || !other.Template.CanAcceptSequence(ingredients, out bool otherComplete, enforceOrder: contact != null, contact: contact))
                    continue;
                if (contact != null && complete != otherComplete)
                {
                    if (otherComplete)
                        return true;
                }
                else if (contact != null || station.Settings.ProductPrefab == other.Settings.ProductPrefab || complete && otherComplete)
                {
                    if (EntityId.ToULong(other.GetEntityId()) < EntityId.ToULong(station.GetEntityId()))
                        return true;
                }
                else if (!complete)
                    return true;
            }
            return false;
        }

        /// <summary>Checks whether two recipe cards compete for the same action or contact area.</summary>
        /// <param name="first">Station testing its alternatives.</param>
        /// <param name="second">Other station to check.</param>
        /// <returns>True if both use the same table and share contact or the same button ID.</returns>
        private static bool SharesChoices(ObjectAssemblyStation first, ObjectAssemblyStation second)
        {
            // A separate button lets the player choose one recipe directly.
            return second != null && second.isActiveAndEnabled && first.gameObject == second.gameObject
                && first.Settings is AssemblyStationSettings firstSettings && second.Settings is AssemblyStationSettings secondSettings
                && (firstSettings.Trigger != AssemblyStationTrigger.InputAction && secondSettings.Trigger != AssemblyStationTrigger.InputAction
                    || firstSettings.Trigger == AssemblyStationTrigger.InputAction && secondSettings.Trigger == AssemblyStationTrigger.InputAction
                        && first.Action != null && second.Action != null && first.Action.action != null && second.Action.action != null
                        && first.Action.action.id == second.Action.action.id);
        }

        /// <summary>Finds another recipe that can take the old ingredients and the new piece.</summary>
        /// <param name="station">Station owning the unfinished prolonged product.</param>
        /// <param name="ingredients">Original insertion order followed by the new ingredient.</param>
        /// <param name="requireHeld">True for a button insertion from the player's hand.</param>
        /// <returns>Valid replacement, preferring a complete recipe and then the lower entity ID.</returns>
        internal static ObjectAssemblyStation FindContinuation(ObjectAssemblyStation station, IReadOnlyList<ObjectGrab> ingredients, bool requireHeld)
        {
            ObjectAssemblyStation selected = null;
            bool selectedComplete = false;
            ObjectAssemblyProduct previous = station.CurrentProduct;
            // Only an empty alternative on the same table can replace the old product.
            foreach (ObjectAssemblyStation other in items)
            {
                if (other == station || !SharesChoices(station, other) || !other.CanPlanFor(previous)
                    || other.Settings.ProductPrefab == previous.SourcePrefab
                    || !requireHeld && !AssemblyIngredientDock.Allows(other, ingredients[ingredients.Count - 1])
                    || !other.Template.CanAcceptSequence(ingredients, out bool complete, previous)
                    || selected != null && (!complete && selectedComplete || complete == selectedComplete
                        && EntityId.ToULong(other.GetEntityId()) > EntityId.ToULong(selected.GetEntityId())))
                    continue;
                selected = other;
                selectedComplete = complete;
            }
            return selected;
        }

        #endregion

        #region Input

        /// <summary>Sends one pending assembly press to the nearest table that can accept the held item.</summary>
        /// <param name="observer">Observer supplying the player, camera and held item.</param>
        internal static void Tick(HoverObserver observer)
        {
            Consumed = Guid.Empty;
            if (items.Count == 0)
                return;
            input.Refresh(observer.Player);
            if (dirty || revision != input.Revision)
                Bind();
            input.PrepareToolAction();
            foreach (Guid action in InteractionUnlockRegistry.Consumed)
                input.Consume(action);
            ObjectAssemblyStation selected = null;
            InteractionButton selectedButton = null;
            float nearest = float.PositiveInfinity;
            ObjectGrab held = observer.HeldObject;
            // Use one held item for the whole check, then confirm it is still held before placing it.
            if (input.Usable && Time.timeScale > 0f && held != null)
                foreach (KeyValuePair<ObjectAssemblyStation, InteractionButton> pair in bindings)
                {
                    if (input.Read(pair.Key, pair.Value) is not InteractionButton button)
                        continue;
                    ObjectAssemblyStation station = pair.Key;
                    float distance = (station.OutputPosition - observer.Player.position).sqrMagnitude;
                    if (!InteractionProjectileInput.IgnoreRange && distance > station.Settings.Distance * station.Settings.Distance || distance > nearest
                        || !station.CanAccept(held)
                        || !InteractionProjectileInput.PhysicalImpact && station.Settings.RequireSight && !physics.HasSight(observer, station.transform,
                            station.OutputPosition, station.Settings.Obstacles))
                        continue;
                    if (distance == nearest && selected != null
                        && EntityId.ToULong(station.GetEntityId()) > EntityId.ToULong(selected.GetEntityId()))
                        continue;
                    selected = station;
                    selectedButton = button;
                    nearest = distance;
                }
            if (selected != null && held != null && observer.HeldObject == held && selected.Execute(held))
                Consumed = selectedButton.Id;
            input.ClearSignals();
        }

        /// <summary>Checks button-driven tables and finds their actions in the player's input asset.</summary>
        private static void Bind()
        {
            input.ClearBindings();
            bindings.Clear();
            foreach (ObjectAssemblyStation station in items)
            {
                if (station == null || station.Settings?.Trigger != AssemblyStationTrigger.InputAction)
                    continue;
                if (!station.TryValidate(out string warning))
                {
                    if (station != null)
                        Debug.LogWarning("Object Assemble: " + warning, station);
                    continue;
                }
                InteractionButton button = input.Bind(station.Action);
                if (button != null)
                    bindings.Add(station, button);
            }
            dirty = false;
            revision = input.Revision;
        }

        #endregion

        #endregion
    }
}
