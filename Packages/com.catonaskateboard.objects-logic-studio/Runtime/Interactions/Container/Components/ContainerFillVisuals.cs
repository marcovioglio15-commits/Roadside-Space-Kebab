using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shows render copies of ingredients in the container's active fill layout.</summary>
    internal sealed class ContainerFillVisuals
    {
        #region State

        /// <summary>Keeps the model and source used by one fill slot.</summary>
        private sealed class Unit
        {
            internal Transform Root;
            internal GameObject Source;
            internal InventoryPortionLook Look;
            internal bool Visible;
        }

        private readonly Transform owner;
        private readonly List<InventoryPortionLook> scooped = new List<InventoryPortionLook>();
        private readonly List<Unit> units = new List<Unit>();
        private readonly Dictionary<GameObject, InventoryPortionLook> models = new Dictionary<GameObject, InventoryPortionLook>();
        private bool suppressed;

        #endregion

        #region Methods

        #region Content

        /// <summary>Sets the parent for fill models.</summary>
        /// <param name="owner">Container whose local coordinates define its fill layout.</param>
        internal ContainerFillVisuals(Transform owner)
        {
            this.owner = owner;
        }

        /// <summary>Saves a scooped portion's look before the original is consumed.</summary>
        /// <param name="source">Scooped item or its prefab when the stock has no scene instance.</param>
        internal void Record(GameObject source)
        {
            scooped.Add(source != null ? new InventoryPortionLook(source) : null);
        }

        /// <summary>Shows the filled slots, reusing existing models when their source stays the same.</summary>
        /// <param name="step">Active step or null when no items should show.</param>
        /// <param name="count">Committed content count.</param>
        /// <param name="initial">Number of portions already in the container at startup.</param>
        /// <param name="stored">Existing stored originals, or null for scoop mode.</param>
        internal void Update(InventoryItemFill step, int count, int initial, IReadOnlyList<StoredObject> stored)
        {
            int visible = step != null ? Mathf.Min(count, step.Magnets.Length) : 0;
            for (int index = 0; index < visible; index++)
            {
                if (index == units.Count)
                    units.Add(new Unit());
                Unit unit = units[index];
                // Use the step's model first. Otherwise copy the stored or scooped item.
                GameObject source = step.VisualPrefab;
                InventoryPortionLook look = null;
                if (source != null)
                {
                    if (!models.TryGetValue(source, out look))
                    {
                        look = new InventoryPortionLook(source);
                        models.Add(source, look);
                    }
                }
                else if (stored != null && index < stored.Count && stored[index].Grab != null)
                {
                    source = stored[index].Grab.gameObject;
                    look = unit.Source == source ? unit.Look : new InventoryPortionLook(source);
                }
                else if (index >= initial && index - initial < scooped.Count)
                    look = scooped[index - initial];

                // Rebuild only when the slot's look changes.
                if (unit.Look != look)
                {
                    Release(unit);
                    unit.Root = look?.Build(owner);
                    unit.Look = look;
                    unit.Source = source;
                }
                if (unit.Root != null)
                {
                    InventoryFillMagnet magnet = step.Magnets[index];
                    unit.Root.SetLocalPositionAndRotation(magnet.Position, Quaternion.Euler(magnet.Rotation));
                    unit.Root.localScale = magnet.Scale;
                    SetVisible(unit, true);
                }
            }
            // Hide unfilled slots so their models can be reused later.
            for (int index = visible; index < units.Count; index++)
                SetVisible(units[index], false);
        }

        #endregion

        #region Lifecycle

        /// <summary>Hides fill models while an assembly preview shows its own contents.</summary>
        /// <param name="value">Whether an assembly preview replaces the container's visible contents.</param>
        internal void SetSuppressed(bool value)
        {
            if (suppressed == value)
                return;
            suppressed = value;
            foreach (Unit unit in units)
                ApplyVisibility(unit);
        }

        /// <summary>Hides all fill models when their container is disabled.</summary>
        internal void Hide()
        {
            foreach (Unit unit in units)
                SetVisible(unit, false);
        }

        /// <summary>Removes generated render objects and clears the saved looks.</summary>
        internal void Clear()
        {
            foreach (Unit unit in units)
                Release(unit);
            units.Clear();
            scooped.Clear();
            models.Clear();
        }

        /// <summary>Stores whether the fill step wants to show a slot.</summary>
        /// <param name="unit">Reusable fill model.</param>
        /// <param name="visible">Whether this position is occupied.</param>
        private void SetVisible(Unit unit, bool visible)
        {
            // Keep the fill state current while the assembly preview hides the model.
            unit.Visible = visible;
            ApplyVisibility(unit);
        }

        /// <summary>Shows the model only when the slot is filled and the assembly preview allows it.</summary>
        /// <param name="unit">Existing visual copy whose activation may need to change.</param>
        private void ApplyVisibility(Unit unit)
        {
            bool visible = unit.Visible && !suppressed;
            if (unit.Root != null && unit.Root.gameObject.activeSelf != visible)
                unit.Root.gameObject.SetActive(visible);
        }

        /// <summary>Hides and destroys the render objects for one slot.</summary>
        /// <param name="unit">Visual instance being replaced or cleared.</param>
        private void Release(Unit unit)
        {
            if (unit.Root == null)
                return;
            SetVisible(unit, false);
            Object.Destroy(unit.Root.gameObject);
            unit.Root = null;
        }

        #endregion

        #endregion
    }
}
