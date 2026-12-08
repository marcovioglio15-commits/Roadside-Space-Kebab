using CatOnASkateboard.PlayerStudio;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws compact selected-object guides for dialogue range and contact tolerance.</summary>
    internal static class ExtendedInteractionGizmos
    {
        #region Methods

        #region Guides

        /// <summary>Shows activation and interruption distances without covering the object with filled volumes.</summary>
        /// <param name="dialogue">Selected dialogue component.</param>
        /// <param name="type">Unity's current gizmo drawing context.</param>
        [DrawGizmo(GizmoType.Selected)]
        private static void DrawDialogue(ObjectDialogue dialogue, GizmoType type)
        {
            // Rings remain in world units even when the prefab has a scaled root.
            if (!dialogue.DrawGizmos || dialogue.Settings == null)
                return;
            Color previous = Handles.color;
            Handles.color = new Color(0.2f, 0.8f, 1f, 0.9f);
            if (dialogue.Settings.Distance > 0f)
                Handles.DrawWireDisc(dialogue.transform.position, Vector3.up, dialogue.Settings.Distance);
            Handles.color = new Color(1f, 0.65f, 0.25f, 0.65f);
            if (dialogue.Settings.ExitDistance > 0f)
                Handles.DrawWireDisc(dialogue.transform.position, Vector3.up, dialogue.Settings.ExitDistance);
            if ((dialogue.Settings.RequireSightToStart || dialogue.Settings.RequireSightToContinue || dialogue.Settings.HideWhenSightLost)
                && dialogue.Settings.TryValidate(out _))
            {
                // Bounds identify the collider branches that can receive the centered player cursor.
                Handles.color = new Color(0.4f, 1f, 0.6f, 0.8f);
                foreach (Collider collider in dialogue.GetComponentsInChildren<Collider>())
                    if (collider.enabled)
                        Handles.DrawWireCube(collider.bounds.center, collider.bounds.size);
            }
            Handles.color = previous;
        }

        /// <summary>Outlines owned collider bounds and their configured contact allowance.</summary>
        /// <param name="contact">Selected contact interaction.</param>
        /// <param name="type">Unity's current gizmo drawing context.</param>
        [DrawGizmo(GizmoType.Selected)]
        private static void DrawContact(ObjectContactModifier contact, GizmoType type)
        {
            // Drawing uses current collider bounds, so replacing a collider in the prefab stays visible.
            if (!contact.DrawGizmos || contact.Settings == null)
                return;
            ObjectItem item = contact.GetComponent<ObjectItem>();
            float tolerance = 0f;
            // One outer envelope keeps overlapping modification tolerances legible.
            if (contact.Settings.Modifications != null)
                foreach (ContactModificationDefinition definition in contact.Settings.Modifications)
                    if (definition != null && definition.Settings != null && float.IsFinite(definition.Settings.ContactTolerance))
                        tolerance = Mathf.Max(tolerance, definition.Settings.ContactTolerance);
            Color previous = Gizmos.color;
            Gizmos.color = contact.IsModifying ? new Color(0.4f, 1f, 0.4f, 0.85f) : new Color(0.3f, 0.85f, 1f, 0.65f);
            foreach (Collider collider in contact.GetComponentsInChildren<Collider>())
                if (collider.enabled && collider.GetComponentInParent<ObjectItem>() == item)
                    Gizmos.DrawWireCube(collider.bounds.center, collider.bounds.size + Vector3.one * (2f * tolerance));
            Gizmos.color = previous;
            if (contact.Settings.MagnetLock is { Enabled: true } magnets && magnets.TryValidate(out _))
                foreach (ContactMagnet magnet in magnets.Magnets)
                    using (new Handles.DrawingScope(new Color(1f, 0.72f, 0.18f)))
                        CommandInteractionGizmos.Endpoint(contact.transform,
                            new PlayerToolPose { Position = magnet.Position, Rotation = magnet.Rotation, Scale = Vector3.one }, magnet.Name);
            if (contact.Settings.Modifications != null)
                foreach (ContactModificationDefinition definition in contact.Settings.Modifications)
                    if (definition != null && definition.Settings?.Preparation != null && definition.Settings.Preparation.TryValidate(out _))
                        Preparation(contact.transform, definition.Settings.Preparation, definition.Settings.Name, contact.Settings.MagnetLock is { Enabled: true });
            if (contact.Settings.ScoopAnimation is { Motion: { Animate: true } } batch && batch.TryValidate(out _))
                Preparation(contact.transform, batch.Motion, "Scoop Batch", false);
        }

        /// <summary>Projects snap and animation endpoints in the same reference spaces used by contact execution.</summary>
        /// <param name="owner">Modifying object's pivot.</param>
        /// <param name="settings">Validated preparation coordinates.</param>
        /// <param name="name">Modification name distinguishing overlapping guides.</param>
        /// <param name="magnetLocked">Hide the legacy snap that owner-local magnets replace.</param>
        private static void Preparation(Transform owner, ContactPreparationSettings settings, string name, bool magnetLocked)
        {
            // Mark only authored stages and reuse the compact endpoint style from Trigger Animation.
            if (settings.Snap && !magnetLocked)
                using (new Handles.DrawingScope(new Color(0.35f, 1f, 0.65f, 0.85f)))
                {
                    Vector3 snap = CommandInteractionGizmos.Endpoint(settings.SnapSpace == ContactPoseSpace.Owner ? owner : null,
                        new PlayerToolPose { Position = settings.Position, Rotation = settings.Rotation, Scale = Vector3.one }, name + " / Snap");
                    Handles.DrawDottedLine(owner.position, snap, 4f);
                }
            if (!settings.Animate || Application.isPlaying && !settings.AnimateOther && string.IsNullOrEmpty(settings.Path))
                return;
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(0.45f, 0.85f, 1f));
            Transform frame = settings.AnimationSpace == ContactPoseSpace.Owner ? owner : null;
            Vector3 first = CommandInteractionGizmos.Endpoint(frame, settings.StateA, name + " / A");
            Vector3 second = CommandInteractionGizmos.Endpoint(frame, settings.StateB, name + " / B");
            Handles.DrawDottedLine(first, second, 4f);
        }

        /// <summary>Shows the authored force direction without drawing lines to every affected scene body.</summary>
        /// <param name="generator">Selected gravity generator.</param>
        /// <param name="type">Unity's current gizmo context.</param>
        [DrawGizmo(GizmoType.Selected)]
        private static void DrawGravity(ObjectGravityGenerator generator, GizmoType type)
        {
            if (!generator.DrawGizmos)
                return;
            GravitySettings settings = generator.Settings;
            if (settings.Area is { Enabled: true } area && area.TryValidate(out _))
            {
                Vector3 center = generator.transform.TransformPoint(area.Offset);
                using Handles.DrawingScope areaScope = new Handles.DrawingScope(new Color(0.3f, 0.85f, 0.75f, 0.8f),
                    Matrix4x4.TRS(center, generator.transform.rotation * Quaternion.Euler(area.Rotation), Vector3.one));
                if (area.Shape == GravityAreaShape.Sphere)
                {
                    Handles.DrawWireDisc(Vector3.zero, Vector3.up, area.Radius);
                    Handles.DrawWireDisc(Vector3.zero, Vector3.right, area.Radius);
                    Handles.DrawWireDisc(Vector3.zero, Vector3.forward, area.Radius);
                }
                else
                    Handles.DrawWireCube(Vector3.zero, area.Size);
            }
            if (settings.Continuous)
            {
                // Show the orbit axes without drawing lines to individual participants.
                if (settings.Float is { Rotation: GravityFloatRotation.Orbit, Centers: not null })
                    foreach (GravityOrbitCenter center in settings.Float.Centers)
                        if (center != null && InteractionValues.Finite(center.Position) && InteractionValues.Finite(center.Rotation))
                            GravityOrbitGizmos.Draw(generator.transform.TransformPoint(center.Position),
                                generator.transform.rotation * Quaternion.Euler(center.Rotation), false);
                return;
            }
            if (!settings.Push || settings.RandomDirection
                || !float.IsFinite(settings.Direction.x) || !float.IsFinite(settings.Direction.y)
                || !float.IsFinite(settings.Direction.z) || settings.Direction.sqrMagnitude < 0.000001f)
                return;
            Vector3 direction = settings.LocalDirection ? generator.transform.TransformDirection(settings.Direction) : settings.Direction;
            using (new Handles.DrawingScope(new Color(0.85f, 0.65f, 1f, 0.85f)))
                Handles.ArrowHandleCap(0, generator.transform.position, Quaternion.LookRotation(direction),
                    HandleUtility.GetHandleSize(generator.transform.position) * 0.7f, EventType.Repaint);
        }

        /// <summary>Shows the same reach and anchor used by confirmation and gravity restoration input.</summary>
        /// <param name="interaction">Selected process with optional input.</param>
        /// <param name="type">Unity's current gizmo context.</param>
        [DrawGizmo(GizmoType.Selected)]
        private static void DrawRequest(ObjectRequestedInteraction interaction, GizmoType type)
        {
            if (!interaction.DrawGizmos || !interaction.UsesInput || interaction.Target is not { DrawGizmos: true } target
                || !target.TryValidate(out _))
                return;
            Vector3 anchor = interaction.transform.TransformPoint(target.Offset);
            using (new Handles.DrawingScope(new Color(0.3f, 0.8f, 1f, 0.7f)))
            {
                Handles.DrawWireDisc(anchor, Vector3.up, target.Distance);
                Handles.DrawDottedLine(interaction.transform.position, anchor, 4f);
                Handles.SphereHandleCap(0, anchor, Quaternion.identity, HandleUtility.GetHandleSize(anchor) * 0.06f, EventType.Repaint);
            }
        }

        #endregion

        #endregion
    }
}
