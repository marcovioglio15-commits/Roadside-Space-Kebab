using CatOnASkateboard.StudioInput.Editor;
using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows the action bindings needed by the extended card's current mode.</summary>
    internal static class ObjectInteractionBindings
    {
        #region Methods

        #region Input

        /// <summary>Shows the start button when required and the advance button for Dialogue.</summary>
        /// <param name="data">Serialized workspace or group draft.</param>
        /// <param name="state">Workspace supplying the selected interaction.</param>
        internal static void Draw(SerializedObject data, ObjectWorkspace state)
        {
            bool start = state.Extended.Kind switch
            {
                ExtendedInteractionKind.Dialogue => state.Extended.Draft.Dialogue.NeedsStartAction,
                ExtendedInteractionKind.SpraySauce or ExtendedInteractionKind.Slice => true,
                ExtendedInteractionKind.GravityGenerator => state.Extended.Draft.GravityGenerator.UsesRestoreInput,
                ExtendedInteractionKind.PlayAmbient => state.Extended.Draft.Ambient.Mode == AmbientMode.Radio,
                ExtendedInteractionKind.AssemblyStation => state.Extended.Draft.AssemblyStation.Trigger == AssemblyStationTrigger.InputAction,
                ExtendedInteractionKind.ModifyByContact => state.Extended.Draft.Contact.RequiresInput,
                _ => false
            };
            if (start)
                StudioInputActionMenu.Draw(data, "Extended.Draft.StartAction", "ObjectsLogicStudio.Start", ExtendedInteractionControls.Button);
            if (state.Extended.Kind == ExtendedInteractionKind.Dialogue)
                StudioInputActionMenu.Draw(data, "Extended.Draft.AdvanceAction", "ObjectsLogicStudio.Advance", ExtendedInteractionControls.Button);
        }

        #endregion

        #endregion
    }
}
