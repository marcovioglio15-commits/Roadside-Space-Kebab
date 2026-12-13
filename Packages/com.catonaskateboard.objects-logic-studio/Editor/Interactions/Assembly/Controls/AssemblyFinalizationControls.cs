using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioInput.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws assembly holds, dismantle controls and the progress HUD settings.</summary>
    internal static class AssemblyFinalizationControls
    {
        #region Methods

        #region Controls

        /// <summary>Shows the inputs and options for finalizing or dismantling a product.</summary>
        /// <param name="settings">Product draft or preset.</param>
        /// <param name="sections">Saved foldout state.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (!sections.Draw("Assembly completion", "Set how to finish or take apart a recipe.", settings, "Charge", "Dismantle"))
                return;
            using StudioIndentScope sectionContent1 = new StudioIndentScope();
            GameObject source = HierarchyPathMenu.Source(settings);
            bool hasGrab = source == null || source.GetComponent<ObjectGrab>() != null;
            SerializedProperty charge = settings.FindPropertyRelative("Charge");
            StudioInputActionMenu.Draw(settings.serializedObject, charge.FindPropertyRelative("Action").propertyPath,
                "ObjectsLogicStudio.Assembly.Charge", ExtendedInteractionControls.Button);
            HoverControls.Field(charge, "Duration");
            HoverControls.Field(charge, "CompleteOnRelease");
            // Only a product with Grab can go straight into the player's hand.
            if (hasGrab)
                HoverControls.Field(charge, "GrabOnComplete");
            TransferInteractionControls.Target(charge.FindPropertyRelative("Target"), sections);
            DrawHud(charge, sections);
            DrawDismantle(settings.FindPropertyRelative("Dismantle"));
        }

        /// <summary>Shows dismantle controls when a button is assigned, with hold and camera options when enabled.</summary>
        /// <param name="settings">Dismantle draft.</param>
        private static void DrawDismantle(SerializedProperty settings)
        {
            SerializedProperty action = settings.FindPropertyRelative("Action");
            StudioInputActionMenu.Draw(settings.serializedObject, action.propertyPath,
                "ObjectsLogicStudio.Assembly.Dismantle", ExtendedInteractionControls.Button);
            if (action.objectReferenceValue == null)
                return;
            HoverControls.Field(settings, "AllowUnfinished");
            HoverControls.Field(settings, "Hold");
            if (settings.FindPropertyRelative("Hold").boolValue)
                HoverControls.Field(settings, "Duration");
            HoverControls.Field(settings, "Lift");
            HoverControls.Field(settings, "Spread");
            HoverControls.Field(settings, "CameraImpact");
            if (settings.FindPropertyRelative("CameraImpact").boolValue)
            {
                HoverControls.Field(settings, "CameraDuration");
                HoverControls.Field(settings, "CameraArcHeight");
                HoverControls.Field(settings, "CameraClearance");
            }
        }

        /// <summary>Shows the progress ring settings when the product uses the HUD.</summary>
        /// <param name="charge">Hold and progress display settings.</param>
        /// <param name="sections">Saved foldout state.</param>
        private static void DrawHud(SerializedProperty charge, ObjectStudioSections sections)
        {
            HoverControls.Field(charge, "ShowHud");
            if (!charge.FindPropertyRelative("ShowHud").boolValue
                || !sections.Draw("Assembly Progress", "Set the progress ring and optional icon shown during the hold.", charge,
                    "Icon", "IconColor", "RingColor", "TrackColor", "Size", "Thickness", "OffsetX", "OffsetY", "Drain", "Clockwise"))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(charge, "Icon");
            if (charge.FindPropertyRelative("Icon").objectReferenceValue != null)
                HoverControls.Field(charge, "IconColor");
            HoverControls.Field(charge, "RingColor");
            HoverControls.Field(charge, "TrackColor");
            HoverControls.Field(charge, "Size");
            HoverControls.Field(charge, "Thickness");
            HoverControls.Field(charge, "OffsetX");
            HoverControls.Field(charge, "OffsetY");
            HoverControls.Field(charge, "Drain");
            HoverControls.Field(charge, "Clockwise");
        }

        #endregion

        #endregion
    }
}
