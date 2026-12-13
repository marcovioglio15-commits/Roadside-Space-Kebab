using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Selects which points the preview edits.</summary>
    internal enum ObjectPointLayout { Nozzle, Outlets, Magnets, OrbitCenters }

    /// <summary>Stores the point poses edited by the layout window.</summary>
    [Serializable]
    internal sealed class OutletLayout
    {
        #region Fields

        [Tooltip("Local positions and rotations shown in the preview.")]
        public DispenserOutlet[] Points = { new DispenserOutlet() };

        #endregion
    }

    /// <summary>Reads and saves the layout points for the card or preset that opened the preview.</summary>
    [Serializable]
    internal sealed class OutletLayoutSession
    {
        #region Fields

        [Header("Layout")]
        [Tooltip("Card or preset that opened this layout.")]
        [SerializeField]
        private ObjectLayoutSource source = new ObjectLayoutSource();
        [Tooltip("Kind of point this layout edits.")]
        public ObjectPointLayout Layout;
        [Tooltip("Prefab shown as a guide at each scoop magnet.")]
        public GameObject Portion;
        [Tooltip("Point positions and rotations edited in this preview.")]
        public OutletLayout Draft = new OutletLayout();
        [Tooltip("Point poses read at open or after Apply. Used to check for other edits.")]
        [SerializeField]
        private string baseline = string.Empty;

        #endregion

        #region Properties

        /// <summary>True when the layout can add or remove points.</summary>
        internal bool Multiple => Layout != ObjectPointLayout.Nozzle;
        /// <summary>True when this layout stores a rotation for each point.</summary>
        internal bool Rotatable => Layout != ObjectPointLayout.Magnets;
        /// <summary>Name used for one point in the preview toolbar.</summary>
        internal string PointName => Layout switch
        {
            ObjectPointLayout.OrbitCenters => "Orbit Center",
            ObjectPointLayout.Magnets => "Magnet",
            ObjectPointLayout.Outlets => "Outlet",
            _ => "Nozzle"
        };
        /// <summary>Object used for the preview geometry.</summary>
        internal ObjectWorkspaceTarget Target => source.Target;
        /// <summary>Saved source card or preset, including its preview sample.</summary>
        internal ObjectLayoutSource Source => source;

        /// <summary>True if any poses differ from the last read or saved layout.</summary>
        internal bool HasChanges => baseline.Length > 0 && JsonUtility.ToJson(Draft) != baseline;

        #endregion

        #region Methods

        #region Transactions

        /// <summary>Checks whether pending edits belong to the prefab or card being changed.</summary>
        /// <param name="prefabGuid">Prefab involved in the operation.</param>
        /// <param name="componentId">Card file ID, or zero to check the whole prefab.</param>
        /// <returns>True if this layout needs Apply or Discard before the operation.</returns>
        internal bool HasPendingFor(string prefabGuid, long componentId)
        {
            return HasChanges && source.Uses(prefabGuid, componentId);
        }
        /// <summary>Opens the layout with a copy of the source's current poses.</summary>
        /// <param name="workspace">Draft that opened the preview.</param>
        /// <param name="layout">Pose list selected by the caller.</param>
        internal void Read(ObjectWorkspace workspace, ObjectPointLayout layout)
        {
            Layout = layout;
            source.Capture(workspace);
            ReadDraft(workspace);
        }

        /// <summary>Reloads the source layout only when this preview has no pending edits.</summary>
        internal void Refresh()
        {
            if (!HasChanges)
                Discard();
        }

        /// <summary>Discards local pose edits and reloads the card or preset draft.</summary>
        internal void Discard()
        {
            if (!source.Edit(ReadDraft, out _))
                baseline = string.Empty;
        }

        /// <summary>Checks the points and saves the layout fields back to the source.</summary>
        /// <param name="warning">Missing source, invalid pose or outside change to fix.</param>
        /// <returns>True if the layout could be saved.</returns>
        internal bool Apply(out string warning)
        {
            string path = Layout switch
            {
                ObjectPointLayout.OrbitCenters => "Extended.Draft.GravityGenerator.Float.Centers",
                ObjectPointLayout.Magnets => "Single.Draft.Dispenser.ScoopDisplay.Magnets",
                ObjectPointLayout.Outlets => "Single.Draft.Dispenser.Outlets",
                _ => "Extended.Draft.SpraySauce.Nozzle"
            };
            return source.Apply(workspace =>
            {
                // Compare the original poses before writing to the source.
                if (JsonUtility.ToJson(ReadLayout(workspace)) != baseline)
                    throw new InvalidOperationException("The layout changed in another window. Discard to reload it.");
                if (Draft?.Points == null || Draft.Points.Length == 0 || !Multiple && Draft.Points.Length != 1)
                    throw new InvalidOperationException("Add at least one point. Spray Sauce uses one nozzle.");
                foreach (DispenserOutlet point in Draft.Points)
                    if (point is not { IsValid: true })
                        throw new InvalidOperationException("Use finite position and rotation values for every point.");
                switch (Layout)
                {
                    case ObjectPointLayout.OrbitCenters:
                        workspace.Extended.Draft.GravityGenerator.Float.Centers = Array.ConvertAll(Draft.Points,
                            point => new GravityOrbitCenter { Position = point.Position, Rotation = point.Rotation });
                        break;
                    case ObjectPointLayout.Magnets:
                        workspace.Single.Draft.Dispenser.ScoopDisplay.Magnets = Array.ConvertAll(Draft.Points, point => point.Position);
                        break;
                    case ObjectPointLayout.Outlets:
                        workspace.Single.Draft.Dispenser.Outlets = ObjectWorkspace.Copy(Draft).Points;
                        break;
                    case ObjectPointLayout.Nozzle:
                        workspace.Extended.Draft.SpraySauce.Nozzle = new SprayNozzle
                        {
                            Position = Draft.Points[0].Position,
                            Rotation = Draft.Points[0].Rotation
                        };
                        break;
                }
            }, new[] { path }, ReadDraft, out warning);
        }

        #endregion

        #region Snapshots

        /// <summary>Reloads the guide prefab and points and saves a fresh copy for comparison.</summary>
        /// <param name="workspace">Workspace draft that owns this layout.</param>
        private void ReadDraft(ObjectWorkspace workspace)
        {
            Portion = Layout == ObjectPointLayout.Magnets ? workspace.Single.Draft.Dispenser.Prefab : null;
            Draft = ReadLayout(workspace);
            baseline = JsonUtility.ToJson(Draft);
        }

        /// <summary>Reads the points from the source settings into the layout's common format.</summary>
        /// <param name="workspace">Draft that contains the point settings.</param>
        /// <returns>Copy of the points in their saved order.</returns>
        private OutletLayout ReadLayout(ObjectWorkspace workspace)
        {
            return new OutletLayout
            {
                Points = Layout switch
                {
                    ObjectPointLayout.OrbitCenters => Array.ConvertAll(workspace.Extended.Draft.GravityGenerator.Float.Centers,
                        center => new DispenserOutlet { Position = center.Position, Rotation = center.Rotation }),
                    ObjectPointLayout.Magnets => Array.ConvertAll(workspace.Single.Draft.Dispenser.ScoopDisplay.Magnets,
                        position => new DispenserOutlet { Position = position }),
                    ObjectPointLayout.Outlets => ObjectWorkspace.Copy(workspace.Single.Draft.Dispenser).Outlets,
                    _ => new[]
                    {
                        new DispenserOutlet
                        {
                            Position = workspace.Extended.Draft.SpraySauce.Nozzle.Position,
                            Rotation = workspace.Extended.Draft.SpraySauce.Nozzle.Rotation
                        }
                    }
                }
            };
        }

        #endregion

        #endregion
    }
}
