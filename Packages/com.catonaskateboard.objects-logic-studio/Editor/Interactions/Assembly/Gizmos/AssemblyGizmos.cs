using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows the table's output and the product's ingredient magnets in the Scene view.</summary>
    internal static class AssemblyGizmos
    {
        #region Methods

        #region Guides

        /// <summary>Marks the output direction and reach for the selected table.</summary>
        /// <param name="station">Selected assembly table.</param>
        /// <param name="type">Selection flags supplied by Unity.</param>
        [DrawGizmo(GizmoType.Selected)]
        private static void DrawStation(ObjectAssemblyStation station, GizmoType type)
        {
            AssemblyStationSettings settings = station.Settings;
            // A draft can have an invalid pose while the user is still editing it.
            if (!station.DrawGizmos || settings == null || !InteractionValues.Finite(settings.OutputPosition)
                || !InteractionValues.Finite(settings.OutputRotation))
                return;
            Vector3 point = station.OutputPosition;
            using (new Handles.DrawingScope(new Color(0.2f, 0.8f, 1f, 0.75f)))
            {
                if (settings.Trigger == AssemblyStationTrigger.InputAction && InteractionValues.Positive(settings.Distance))
                    Handles.DrawWireDisc(point, Vector3.up, settings.Distance);
                float size = HandleUtility.GetHandleSize(point) * 0.2f;
                Handles.ArrowHandleCap(0, point, station.transform.rotation * Quaternion.Euler(settings.OutputRotation), size, EventType.Repaint);
                Handles.Label(point, settings.Trigger switch
                {
                    AssemblyStationTrigger.IngredientContact => "Assembly · contact " + settings.ContactDuration.ToString("0.##") + " s",
                    AssemblyStationTrigger.ImmediateContact => "Assembly · immediate contact",
                    _ => "Assembly output"
                });
            }
        }

        /// <summary>Marks valid magnet positions and shows their order and flag counts.</summary>
        /// <param name="product">Selected product with the recipe magnets.</param>
        /// <param name="type">Selection flags supplied by Unity.</param>
        [DrawGizmo(GizmoType.Selected)]
        private static void DrawProduct(ObjectAssemblyProduct product, GizmoType type)
        {
            // Skip missing or invalid magnets while leaving the others visible.
            if (!product.DrawGizmos || product.Settings?.Magnets == null)
                return;
            using (new Handles.DrawingScope(new Color(1f, 0.72f, 0.18f, 0.9f), product.transform.localToWorldMatrix))
                foreach (AssemblyMagnet magnet in product.Settings.Magnets)
                    if (AssemblyValidation.ValidMagnet(magnet))
                    {
                        Handles.DrawWireDisc(magnet.Position, Quaternion.Euler(magnet.Rotation) * Vector3.up, 0.04f);
                        Handles.Label(magnet.Position, magnet.Name + (magnet.Order > 0 ? " · #" + magnet.Order : string.Empty)
                            + (magnet.AnyIngredient ? " · Any recipe ingredient" : " · " + magnet.Flags.Length + " accepted flags"));
                    }
        }

        #endregion

        #endregion
    }
}
