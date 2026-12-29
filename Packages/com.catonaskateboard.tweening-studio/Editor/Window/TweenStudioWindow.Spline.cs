using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    internal sealed partial class TweenStudioWindow
    {
        #region Fields

        private readonly List<(string Label, Action Run)> pathMenu = new List<(string, Action)>();
        private const float menuRow = 23f;
        private const float menuWidth = 212f;
        private Vector2 menuScreenPoint;
        private int menuIndex = -1;
        private int poseStep;
        private float selectedPoseTime = -1f;
        private bool editCurvature;
        private bool editPointCoordinates;
        private bool timingExpanded = true;
        private bool positionExpanded;
        private bool rotationExpanded;
        private bool scaleExpanded;
        private bool stationaryExpanded;
        private static readonly string[] arrivalPoseModes = { "Follow Animation", "Set Local Pose" };

        #endregion

        #region Methods

        /// <summary>Clears the scene editing selection after a source or track change.</summary>
        private void ClearSelection()
        {
            PosePoint = -1;
            SelectedLocation = -1f;
            selectedPoseTime = -1f;
            editCurvature = false;
            pathMenu.Clear();
        }

        /// <summary>Selects a spatial point and samples the time at its location.</summary>
        /// <param name="index">Index of the selected point.</param>
        private void SelectPoint(int index) => SelectPin(path.Points[index].Location);

        /// <summary>Selects a numbered spline pin and previews its arrival time.</summary>
        /// <param name="location">Location shared by the point and arrival settings.</param>
        internal void SelectPin(float location)
        {
            SelectedLocation = location;
            selectedPoseTime = -1f;
            selectionExpanded = true;
            PosePoint = -1;
            editCurvature = false;
            Seek(TweenSplineEditing.ArrivalAt(path, location));
        }

        /// <summary>Selects a spline point and shows the tangent handles for its adjacent curves.</summary>
        /// <param name="location">Coordinate of the curve point in the spline.</param>
        internal void SelectCurvePoint(float location)
        {
            SelectPin(location);
            editCurvature = true;
        }

        /// <summary>Checks whether the curve point's tangent handles should be displayed.</summary>
        /// <param name="location">Spline coordinate of the point in the preview.</param>
        /// <returns>True while this point is selected for curvature editing.</returns>
        internal bool EditsCurvature(float location) => editCurvature && SelectedLocation == location;

        /// <summary>Checks whether the given point is selected, using location for position and time for pose-only points.</summary>
        /// <param name="point">Numbered point to compare with the current selection.</param>
        /// <returns>True when the editor is showing this point's settings.</returns>
        internal bool IsSelected(TweenEditorPoint point) => point.HasPosition
            ? point.Location == SelectedLocation : point.Time == selectedPoseTime;

        /// <summary>Selects a numbered point and samples the original channels at its time.</summary>
        /// <param name="point">Picked point.</param>
        internal void SelectEditorPoint(TweenEditorPoint point)
        {
            if (point.HasPosition)
            {
                SelectPin(point.Location);
                return;
            }
            SelectedLocation = -1f;
            selectedPoseTime = point.Time;
            selectionExpanded = true;
            PosePoint = -1;
            Seek(point.Time);
        }

        /// <summary>Selects the stationary pose sequence attached to a control point.</summary>
        /// <param name="index">Index of the point owning the pose key.</param>
        internal void SelectPoseKey(int index)
        {
            SelectPoint(index);
            PosePoint = index;
            stationaryExpanded = true;
            poseStep = 0;
        }

        /// <summary>Commits a point edit to the transient preset.</summary>
        /// <param name="spline">Spline containing the point.</param>
        /// <param name="point">Edited point.</param>
        /// <param name="recordUndo">Whether to start a new undo operation.</param>
        internal void SetPoint(TweenSpline spline, TweenSplinePoint point, bool recordUndo)
        {
            if (recordUndo)
                Undo.RegisterCompleteObjectUndo(Draft, "Edit spline point");
            Track.Spline = spline;
            int index = TweenSplineEditing.InsertPoint(spline, point.Location);
            spline.Points[index] = point;
            Changed(retain: GUIUtility.hotControl == 0);
        }

        /// <summary>Edits all channels attached to the selected point.</summary>
        /// <param name="point">Numbered point in the preview.</param>
        private void DrawSelectedPoint(TweenEditorPoint point)
        {
            timingExpanded = EditorGUILayout.Foldout(timingExpanded, "Timing", true);
            if (timingExpanded)
            {
                using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
                if (point.HasPosition)
                    DrawTiming(path, point);
                else
                    DrawPoseTime(point);
            }
            if (point.HasPosition && !Track.PoseOnly)
            {
                positionExpanded = EditorGUILayout.Foldout(positionExpanded, "Position & Curve", true);
                if (positionExpanded)
                {
                    using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
                    DrawPointCoordinates(path);
                    DrawSegment(path);
                }
            }
            DrawPoseChannel(point, TweenChannel.Rotation, ref rotationExpanded);
            DrawPoseChannel(point, TweenChannel.Scale, ref scaleExpanded);
            if (point.HasPosition)
                DrawStationarySteps(path);
        }

        /// <summary>Shows one property together with the source that drives it at the selected point.</summary>
        /// <param name="selected">Preview point with its matching arrival and track keys.</param>
        /// <param name="channel">Rotation or scale panel to show.</param>
        /// <param name="expanded">Saved open state for this property.</param>
        private void DrawPoseChannel(TweenEditorPoint selected, TweenChannel channel, ref bool expanded)
        {
            if (!selected.HasPosition && !HasPoseTrackKey(selected, channel))
                return;
            expanded = EditorGUILayout.Foldout(expanded, channel.ToString(), true);
            if (!expanded)
                return;
            using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
            if (selected.HasPosition)
            {
                TweenSplinePoint point = TweenSplineEditing.PointAt(path, selected.Location, out _);
                EditorGUI.BeginChangeCheck();
                bool localPose = DrawArrivalPose(path, ref point, channel == TweenChannel.Rotation);
                if (EditorGUI.EndChangeCheck())
                {
                    SetPoint(path, point, true);
                    return;
                }
                if (localPose)
                    return;
            }
            if (savedPoseKeys.Draw(Draft, selected, channel))
            {
                Seek(selected.HasPosition ? TweenSplineEditing.ArrivalAt(path, selected.Location) : selectedPoseTime);
                Changed();
            }
        }

        /// <summary>Checks whether a pose-only point needs a panel for this property.</summary>
        /// <param name="point">Selected point with its original track keys.</param>
        /// <param name="channel">Property to look for.</param>
        /// <returns>True when a saved track key for the channel occurs at this time.</returns>
        private bool HasPoseTrackKey(TweenEditorPoint point, TweenChannel channel)
        {
            foreach ((int track, int _) in point.PoseKeys)
                if (Draft.Tracks[track].Channel == channel)
                    return true;
            return false;
        }

        /// <summary>Shows the position in track space and lets enabled axes be adjusted when editing is on.</summary>
        /// <param name="spline">Spline containing the selected position.</param>
        private void DrawPointCoordinates(TweenSpline spline)
        {
            TweenSplinePoint point = TweenSplineEditing.PointAt(spline, SelectedLocation, out _);
            GUIContent label = new GUIContent("Position", "Position in the track's coordinate space. Relative tracks use offsets from the start pose.");
            editPointCoordinates = EditorGUILayout.ToggleLeft(new GUIContent("Edit Position",
                "Enable numerical edits for the track's active axes."), editPointCoordinates);
            if (!editPointCoordinates)
            {
                EditorGUILayout.LabelField(label, new GUIContent(point.Position.ToString("F3")));
                return;
            }
            TweenAxes axes = planar ? Track.EnabledAxes & TweenAxes.XY : Track.EnabledAxes;
            Vector3 position = TweenPointFields.Coordinates(label, point.Position, axes);
            if (position.Equals(point.Position))
                return;
            if (!float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z))
            {
                warning = "Position coordinates must be finite.";
                return;
            }
            point.Position = position;
            SetPoint(spline, point, true);
        }

        /// <summary>Sets the time for a point containing only saved rotation or scale keys.</summary>
        /// <param name="point">Point owning the keys being edited.</param>
        private void DrawPoseTime(TweenEditorPoint point)
        {
            float requested = StudioFieldGUI.FloatField(new GUIContent("Time (s)",
                "Playback time of this point's rotation and scale keys."), point.Time, 0f, Mathf.Max(2f, Draft.Duration * 2f));
            if (requested == point.Time)
                return;
            if (!point.CanRetime(Draft, requested))
            {
                warning = "This time must stay between the neighboring rotation and scale keys.";
                return;
            }
            Undo.RegisterCompleteObjectUndo(Draft, "Change tween point time");
            point.Retime(Draft, requested);
            Draft.Duration = Mathf.Max(Draft.Duration, requested);
            selectedPoseTime = requested;
            Seek(requested);
            Changed();
        }

        /// <summary>Edits the outgoing position segment of the selected spline point.</summary>
        /// <param name="spline">Spline containing the point.</param>
        private void DrawSegment(TweenSpline spline)
        {
            if (SelectedLocation == spline.Points[spline.Points.Length - 1].Location)
                return;
            TweenSplinePoint point = TweenSplineEditing.PointAt(spline, SelectedLocation, out _);
            TweenInterpolation next = (TweenInterpolation)StudioFieldGUI.EnumPopup(
                new GUIContent("Segment", "Shape of the spline as it leaves this point."), point.Interpolation);
            if (next == point.Interpolation)
                return;
            EditPath(spline, "Change spline interpolation", () =>
            {
                int start = TweenSplineEditing.InsertPoint(spline, SelectedLocation);
                TweenSplinePoint end = spline.Points[start + 1];
                if (next == TweenInterpolation.Cubic && point.Outgoing == Vector3.zero && end.Incoming == Vector3.zero)
                {
                    point.Outgoing = (end.Position - point.Position) / 3f;
                    end.Incoming = -point.Outgoing;
                }
                point.Interpolation = next;
                spline.Points[start] = point;
                spline.Points[start + 1] = end;
            });
        }

        /// <summary>Chooses whether this point supplies a local pose and edits its arrival transition.</summary>
        /// <param name="spline">Spline containing the selected point.</param>
        /// <param name="point">Point being edited.</param>
        /// <param name="rotate">True for rotation and false for scale.</param>
        /// <returns>True when the selected point supplies its own arrival pose.</returns>
        private bool DrawArrivalPose(TweenSpline spline, ref TweenSplinePoint point, bool rotate)
        {
            bool useLocal = (rotate ? point.OverrideRotation : point.OverrideScale);
            int mode = StudioFieldGUI.Popup(new GUIContent("Arrival Pose",
                "Set Local Pose enables spline control of this property for the whole target. Its saved track keys are kept and resume when no spline pose or stationary step uses the property."),
                useLocal ? 1 : 0, arrivalPoseModes);
            bool enabled = mode == 1;
            bool hasValue = rotate ? point.HasRotationValue : point.HasScaleValue;
            if (enabled && !useLocal && !hasValue)
            {
                Seek(spline.PlaybackTimeAt(point.Location));
                Transform target = Preview.Target(Track.Slot);
                if (rotate)
                    point.Rotation = target != null ? target.localEulerAngles : Vector3.zero;
                else
                    point.Scale = target != null ? target.localScale : Vector3.one;
            }
            if (rotate)
            {
                point.OverrideRotation = enabled;
                if (!enabled)
                    return false;
                point.HasRotationValue = true;
                point.Rotation = TweenPointFields.Coordinates(new GUIContent("Local Rotation (°)", "Local Euler angles to reach at this point."),
                    point.Rotation, planar ? TweenAxes.Z : TweenAxes.XYZ);
                point.RotationTransition = DrawPoseTransition(point.RotationTransition);
                if (point.RotationTransition != TweenPoseTransition.Instant)
                    point.RotationEasing = DrawTravelEasing(point.RotationEasing);
            }
            else
            {
                point.OverrideScale = enabled;
                if (!enabled)
                    return false;
                point.HasScaleValue = true;
                if (planar)
                {
                    Vector2 value = EditorGUILayout.Vector2Field("Local Scale", new Vector2(point.Scale.x, point.Scale.y));
                    point.Scale = new Vector3(value.x, value.y, point.Scale.z);
                }
                else
                    point.Scale = EditorGUILayout.Vector3Field("Local Scale", point.Scale);
                point.ScaleTransition = DrawPoseTransition(point.ScaleTransition);
                if (point.ScaleTransition != TweenPoseTransition.Instant)
                    point.ScaleEasing = DrawTravelEasing(point.ScaleEasing);
            }
            return true;
        }

        /// <summary>Chooses the easing used while traveling to a point's pose.</summary>
        /// <param name="easing">Current easing profile.</param>
        /// <returns>Selected profile.</returns>
        private static TweenPoseEase DrawTravelEasing(TweenPoseEase easing) => (TweenPoseEase)StudioFieldGUI.EnumPopup(
            new GUIContent("Smoothing", "Shape the change to this pose while moving along the spline."), easing);

        #region Stationary Pose Keys

        /// <summary>Opens the sequence of pose changes that play while position stays still.</summary>
        /// <param name="spline">Spline containing the selected point.</param>
        private void DrawStationarySteps(TweenSpline spline)
        {
            TweenSplinePoint point = TweenSplineEditing.PointAt(spline, SelectedLocation, out int index);
            string label = point.PoseSteps is { Length: > 0 } ? $"While Stopped · {point.PoseSteps.Length}" : "While Stopped";
            stationaryExpanded = EditorGUILayout.Foldout(stationaryExpanded, label, true);
            PosePoint = stationaryExpanded && point.PoseSteps is { Length: > 0 } ? index : -1;
            if (!stationaryExpanded)
                return;
            using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
            if (PosePoint >= 0)
                DrawPoseKey(spline);
            else if (StudioFields.Button("Add Step", "Change rotation or scale while holding position at this point."))
                AddPoseKey(spline, SelectedLocation);
        }

        /// <summary>Lists collapsible steps in the order the selected pose key plays them.</summary>
        /// <param name="spline">Spline containing the stationary pose key.</param>
        private void DrawPoseKey(TweenSpline spline)
        {
            int point = PosePoint;
            TweenPoseStep[] steps = spline.Points[point].PoseSteps;
            for (int index = 0; index < steps.Length; index++)
            {
                bool open = poseStep == index;
                TweenPoseStep step = steps[index];
                string kind = step.Rotate && step.Resize ? "Rotation and Scale" : step.Rotate ? "Rotation" : step.Resize ? "Scale" : "Empty";
                bool expanded = EditorGUILayout.Foldout(open, $"Step {index + 1} · {kind}", true);
                if (expanded != open)
                {
                    poseStep = expanded ? index : -1;
                    if (expanded)
                        Seek(PoseStepStart(spline, point, index) + step.Duration);
                    break;
                }
                if (open && DrawExpandedPoseStep(spline, point, index, steps))
                    return;
            }
            if (StudioFields.Button("Add Step", "Append another pose change at this point."))
            {
                TweenPoseStep[] updated = new TweenPoseStep[steps.Length + 1];
                Array.Copy(steps, updated, steps.Length);
                updated[steps.Length] = CapturePoseStep(PoseStepStart(spline, point, steps.Length));
                if (SetPoseSteps(spline, spline.Points[point].Location, updated))
                    poseStep = steps.Length;
            }
        }

        /// <summary>Edits and previews the currently expanded step.</summary>
        /// <param name="spline">Spline containing the pose key.</param>
        /// <param name="point">Point owning the pose key.</param>
        /// <param name="index">Index of the expanded step.</param>
        /// <param name="steps">Current pose sequence.</param>
        /// <returns>True when the step list changed and needs to be drawn again.</returns>
        private bool DrawExpandedPoseStep(TweenSpline spline, int point, int index, TweenPoseStep[] steps)
        {
            using EditorGUI.IndentLevelScope indent = new EditorGUI.IndentLevelScope();
            TweenPoseStep edited = steps[index];
            EditorGUI.BeginChangeCheck();
            DrawPoseStep(ref edited);
            if (EditorGUI.EndChangeCheck())
            {
                TweenPoseStep[] updated = (TweenPoseStep[])steps.Clone();
                updated[index] = edited;
                if (SetPoseSteps(spline, spline.Points[point].Location, updated))
                    Seek(PoseStepStart(spline, point, index) + edited.Duration);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (StudioFields.Button("Start", "Preview this step's starting pose."))
                    Seek(PoseStepStart(spline, point, index));
                if (StudioFields.Button("End", "Preview this step's final pose."))
                    Seek(PoseStepStart(spline, point, index) + edited.Duration);
                if (!StudioFields.Button("Remove", "Remove this step. Removing the last step also removes the key."))
                    return false;
            }
            TweenPoseStep[] remaining = (TweenPoseStep[])steps.Clone();
            TweenSplineEditing.Remove(ref remaining, index);
            if (SetPoseSteps(spline, spline.Points[point].Location, remaining))
            {
                if (remaining.Length == 0)
                    SelectPoint(point);
                else
                    poseStep = Mathf.Min(index, remaining.Length - 1);
            }
            return true;
        }

        /// <summary>Edits motion, wait and the independently enabled transform properties.</summary>
        /// <param name="step">Step to edit.</param>
        private void DrawPoseStep(ref TweenPoseStep step)
        {
            step.Duration = StudioFieldGUI.FloatField(new GUIContent("Duration (s)", "Time to reach this pose while position is fixed."),
                step.Duration, 0f, Mathf.Max(5f, step.Duration));
            step.Wait = StudioFieldGUI.FloatField(new GUIContent("Wait (s)", "Hold this pose before the next step or movement."),
                step.Wait, 0f, Mathf.Max(5f, step.Wait));
            step.Easing = (TweenPoseEase)StudioFieldGUI.EnumPopup(new GUIContent("Smoothing", "Shape the change from the starting pose."), step.Easing);
            step.Rotate = EditorGUILayout.ToggleLeft(new GUIContent("Rotation", "Animate local rotation in this step."), step.Rotate);
            if (step.Rotate)
            {
                step.Rotation = DrawStepAxes(step.Rotation, true);
                step.Turn = (TweenPoseTurn)StudioFieldGUI.EnumPopup(new GUIContent("Turn", "Choose the shortest turn or the direction around each changing local axis."),
                    step.Turn);
            }
            step.Resize = EditorGUILayout.ToggleLeft(new GUIContent("Scale", "Animate local scale in this step."), step.Resize);
            if (step.Resize)
                step.Scale = DrawStepAxes(step.Scale, false);
        }

        /// <summary>Shows local angles as exact numbers and scale with its existing value controls.</summary>
        /// <param name="value">Local values to edit.</param>
        /// <param name="rotation">Whether the values are Euler degrees or scale.</param>
        /// <returns>Edited values, retaining axes outside the current workspace.</returns>
        private Vector3 DrawStepAxes(Vector3 value, bool rotation)
        {
            if (rotation)
                return TweenPointFields.Coordinates(new GUIContent("Local Rotation (°)", "Local angles at the end of this step."),
                    value, planar ? TweenAxes.Z : TweenAxes.XYZ);
            EditorGUILayout.LabelField("Local Scale", EditorStyles.miniLabel);
            GUIContent axis = new GUIContent("X", "Local scale at the end of this step.");
            value.x = StudioFieldGUI.FloatField(axis, value.x, -5f, 5f);
            axis.text = "Y";
            value.y = StudioFieldGUI.FloatField(axis, value.y, -5f, 5f);
            if (!planar)
            {
                axis.text = "Z";
                value.z = StudioFieldGUI.FloatField(axis, value.z, -5f, 5f);
            }
            return value;
        }

        /// <summary>Adds the first stationary step at the selected point.</summary>
        /// <param name="spline">Spline containing the point.</param>
        /// <param name="location">Point to receive the new pose key.</param>
        private void AddPoseKey(TweenSpline spline, float location)
        {
            if (TweenSplineEditing.PointAt(spline, location, out _).PoseSteps is { Length: > 0 })
                return;
            TweenPoseStep initial = CapturePoseStep(spline.PlaybackTimeAt(location));
            if (SetPoseSteps(spline, location, new[] { initial }))
                SelectPoseKey(spline.PointAtOrBefore(location));
        }

        /// <summary>Seeds a new step from the preview pose at the given time.</summary>
        /// <param name="sampleTime">Time where the new step begins.</param>
        /// <returns>Initial rotation step with both local values ready to edit.</returns>
        private TweenPoseStep CapturePoseStep(float sampleTime)
        {
            Seek(sampleTime);
            Transform target = Preview.Target(Track.Slot);
            return new TweenPoseStep
            {
                Rotate = true, Duration = 0.5f, Easing = TweenPoseEase.SmoothStep,
                Rotation = target != null ? target.localEulerAngles : Vector3.zero,
                Scale = target != null ? target.localScale : Vector3.one
            };
        }

        /// <summary>Saves a stationary sequence and expands or shrinks its playback time.</summary>
        /// <param name="spline">Spline being edited.</param>
        /// <param name="location">Point receiving the steps.</param>
        /// <param name="steps">Replacement step sequence.</param>
        /// <returns>True when the change was recorded.</returns>
        private bool SetPoseSteps(TweenSpline spline, float location, TweenPoseStep[] steps)
        {
            foreach (TweenPoseStep step in steps)
                if (!float.IsFinite(step.Duration) || !float.IsFinite(step.Wait) || step.Duration < 0f || step.Wait < 0f)
                {
                    warning = "Stationary step duration and wait need finite values of zero or more.";
                    return false;
                }
            TweenSplinePoint next = TweenSplineEditing.PointAt(spline, location, out _);
            float previous = next.PoseDuration;
            next.PoseSteps = steps;
            if (!float.IsFinite(spline.EndTime - previous + next.PoseDuration))
            {
                warning = "The stationary steps exceed the supported animation duration.";
                return false;
            }
            float padding = Mathf.Max(0f, Draft.Duration - TweenDurationEdit.LatestEnd(Draft));
            EditPath(spline, "Edit stationary pose key", () =>
            {
                int index = TweenSplineEditing.InsertPoint(spline, location);
                spline.Points[index] = next;
                Draft.Duration = TweenDurationEdit.LatestEnd(Draft) + padding;
            });
            return true;
        }

        /// <summary>Finds when a stationary step begins in playback time.</summary>
        /// <param name="spline">Spline containing the pose key.</param>
        /// <param name="point">Point owning the sequence.</param>
        /// <param name="step">Step index or the length of the sequence for its end.</param>
        /// <returns>Playback time in seconds.</returns>
        private static float PoseStepStart(TweenSpline spline, int point, int step)
        {
            TweenSplinePoint key = spline.Points[point];
            float elapsed = 0f;
            for (int index = 0; index < step; index++)
                elapsed += key.PoseSteps[index].Duration + key.PoseSteps[index].Wait;
            return spline.PlaybackTimeAt(key.Location) + elapsed;
        }

        #endregion

        /// <summary>Chooses when the transform starts changing toward the point's value.</summary>
        /// <param name="transition">Current transition.</param>
        /// <returns>Selected transition.</returns>
        private static TweenPoseTransition DrawPoseTransition(TweenPoseTransition transition)
        {
            return (TweenPoseTransition)EditorGUILayout.EnumPopup(new GUIContent("Transition",
                "From Previous Point: blend while traveling from the preceding point. Instant at Point: change on arrival. "
                + "From Spline Start: blend from the beginning, or from the last override of this property to preserve that pose."), transition);
        }

        /// <summary>Shows the selected point's arrival and wait, including implied arrivals from older presets.</summary>
        /// <param name="spline">Spline containing the point.</param>
        /// <param name="point">Selected point and its saved rotation and scale keys.</param>
        private void DrawTiming(TweenSpline spline, TweenEditorPoint point)
        {
            float location = point.Location;
            int index = TweenSplineEditing.ArrivalIndex(spline, location);
            bool exact = spline.Timing[index].Location == location;
            TweenTimingKey key = exact ? spline.Timing[index] : new TweenTimingKey { Location = location, Time = spline.TimeAt(location) };
            bool last = exact && index == spline.Timing.Length - 1;
            TweenTimingKey previousKey = index > 0 ? spline.Timing[index - 1] : new TweenTimingKey { Time = -1f };
            float previous = previousKey.Time + previousKey.Wait;
            float next = last ? float.PositiveInfinity : spline.Timing[exact ? index + 1 : index].Time;
            float inserted = spline.PoseDelay(key.Location);
            float low = Mathf.Max(0f, previous);
            float high = last ? Mathf.Max(2f, Mathf.Max(Draft.Duration * 2f, key.Time)) : Mathf.Min(Draft.Duration, next - key.Wait);
            EditorGUI.BeginChangeCheck();
            float shownArrival = key.Time + inserted;
            float arrival = StudioFieldGUI.FloatField(new GUIContent(last && spline.Timing.Length > 1 ? "End Arrival (s)" : "Arrival (s)",
                "Time when the target reaches this point. Rotation and scale keys on this point move with it."),
                shownArrival, low + inserted, high + inserted);
            float requested = arrival == shownArrival ? key.Time : arrival - inserted;
            float maxWait = last ? Mathf.Max(2f, Draft.Duration, key.Wait) : Mathf.Max(key.Wait, next - requested);
            float wait = StudioFieldGUI.FloatField(new GUIContent("Wait (s)", "Time to hold after any stationary steps at this point."),
                key.Wait, 0f, maxWait);
            if (!EditorGUI.EndChangeCheck())
                return;
            if (!float.IsFinite(requested) || !float.IsFinite(wait) || !float.IsFinite(requested + wait)
                || !float.IsFinite(requested + wait + spline.PoseDelay(float.PositiveInfinity))
                || requested < 0f || wait < 0f || requested <= previous || requested + wait >= next)
            {
                warning = "The arrival must follow the previous wait and leave time to reach the next key.";
                return;
            }
            float playbackTime = requested + inserted;
            if (requested != key.Time && !point.CanRetime(Draft, playbackTime))
            {
                warning = "The arrival must stay between the neighboring rotation and scale keys.";
                return;
            }
            Undo.RegisterCompleteObjectUndo(Draft, "Change spline arrival or wait");
            Track.Spline = spline;
            TweenSplineEditing.SetArrival(spline, location, requested, wait);
            if (requested != key.Time)
                point.Retime(Draft, playbackTime);
            if (last)
                Draft.Duration = TweenDurationEdit.LatestEnd(Draft);
            Seek(playbackTime);
            Changed();
        }

        /// <summary>Offers point, pose and segment operations at the picked viewport location.</summary>
        /// <param name="spline">Path displayed in the viewport.</param>
        /// <param name="pin">Picked point location or minus one.</param>
        /// <param name="curveLocation">Coordinate of a curve hit, or minus one.</param>
        /// <param name="segment">Segment hit under the pointer, or minus one.</param>
        internal void ShowPathMenu(TweenSpline spline, float pin, float curveLocation, int segment)
        {
            pathMenu.Clear();
            TweenPreset expected = Draft;
            int expectedIndex = trackIndex;
            float location = pin >= 0f ? pin : curveLocation;
            int last = spline.Points.Length - 1;
            float end = spline.Points[last].Location;
            int knot = -1;
            if (pin >= 0f)
            {
                pathMenu.Add(("Select Spline Point", () => SelectPin(pin)));
                TweenSplinePoint point = TweenSplineEditing.PointAt(spline, pin, out knot);
                if (point.PoseSteps is { Length: > 0 })
                {
                    pathMenu.Add(("Edit Pose Key", () => SelectPoseKey(knot)));
                    pathMenu.Add(("Remove Pose Key", () =>
                    {
                        if (Draft == expected && trackIndex == expectedIndex && SetPoseSteps(spline, pin, Array.Empty<TweenPoseStep>()))
                            SelectPin(pin);
                    }));
                }
                else
                    pathMenu.Add(("Add Pose Key", () =>
                    {
                        if (Draft == expected && trackIndex == expectedIndex)
                            AddPoseKey(spline, pin);
                    }));
            }
            if (last > 0)
            {
                int selectedSegment = knot >= 0 ? Mathf.Min(knot, last - 1)
                    : segment >= 0 ? segment : Mathf.Min(spline.PointAtOrBefore(location), last - 1);
                pathMenu.Add(("Straighten Segment", () => Straighten(selectedSegment)));
                if (knot > 0 && knot < last)
                    pathMenu.Add(("Straighten Incoming Segment", () => Straighten(knot - 1)));
            }
            if (pin >= 0f && last > 0)
                pathMenu.Add(("Remove Spline Point", () => Edit("Remove spline point", () =>
                {
                    float padding = Mathf.Max(0f, Draft.Duration - TweenDurationEdit.LatestEnd(Draft));
                    float selected = TweenSplineEditing.RemovePin(spline, pin);
                    Draft.Duration = TweenDurationEdit.LatestEnd(Draft) + padding;
                    SelectPin(selected);
                })));
            if (spline.Points.Length == 1 || pin == end)
                pathMenu.Add(("Extend Path", () => ExtendPath(spline)));
            if (pin < 0f && location > 0f && location < end && !Array.Exists(spline.Points, point => Mathf.Abs(point.Location - location) < 0.0001f))
                pathMenu.Add(("Insert Spline Point", () => Edit("Insert spline point", () =>
                    SelectPoint(TweenSplineEditing.InsertPoint(spline, location)))));
            OpenPathMenu();

            void Edit(string label, Action change)
            {
                if (Draft == expected && trackIndex == expectedIndex)
                    EditPath(spline, label, change);
            }

            void Straighten(int index)
            {
                if (spline.Points[index].Interpolation != TweenInterpolation.Linear)
                    Edit("Straighten spline segment", () => spline.Points[index].Interpolation = TweenInterpolation.Linear);
            }
        }

        /// <summary>Shows the selection action for a point containing only saved rotation or scale.</summary>
        /// <param name="point">Picked point.</param>
        internal void ShowPosePointMenu(TweenEditorPoint point)
        {
            pathMenu.Clear();
            pathMenu.Add(("Select Spline Point", () => SelectEditorPoint(point)));
            OpenPathMenu();
        }

        /// <summary>Places the spline context menu at the current pointer.</summary>
        private void OpenPathMenu()
        {
            menuScreenPoint = Preview.HandleToScreenPoint(Event.current.mousePosition);
            menuIndex = -1;
            Repaint();
        }

        /// <summary>Keeps the spline menu inside the tool window.</summary>
        /// <returns>Menu bounds in window coordinates.</returns>
        private Rect PathMenuRect()
        {
            float height = menuRow * pathMenu.Count + 2f;
            Vector2 point = GUIUtility.ScreenToGUIPoint(menuScreenPoint);
            return new Rect(Mathf.Clamp(point.x, 0f, Mathf.Max(0f, position.width - menuWidth)),
                Mathf.Clamp(point.y, 0f, Mathf.Max(0f, position.height - height)), menuWidth, height);
        }

        /// <summary>Routes input to the context menu before any viewport handles can take it.</summary>
        private void HandlePathMenu()
        {
            if (pathMenu.Count == 0)
                return;
            Event current = Event.current;
            Rect rect = PathMenuRect();
            if (current.type == EventType.MouseDown)
            {
                if (!rect.Contains(current.mousePosition))
                    pathMenu.Clear();
                current.Use();
            }
            else if (current.type == EventType.MouseUp && current.button == 0 && rect.Contains(current.mousePosition))
            {
                int clicked = Mathf.Clamp(Mathf.FloorToInt((current.mousePosition.y - rect.y - 1f) / menuRow), 0, pathMenu.Count - 1);
                current.Use();
                RunPathMenuItem(clicked);
            }
            else if (current.type == EventType.KeyDown)
            {
                switch (current.keyCode)
                {
                    case KeyCode.Escape:
                        pathMenu.Clear();
                        break;
                    case KeyCode.DownArrow:
                        menuIndex = (menuIndex + 1) % pathMenu.Count;
                        break;
                    case KeyCode.UpArrow:
                        menuIndex = menuIndex > 0 ? menuIndex - 1 : pathMenu.Count - 1;
                        break;
                    case KeyCode.Return:
                    case KeyCode.KeypadEnter:
                        RunPathMenuItem(Mathf.Max(0, menuIndex));
                        break;
                }
                current.Use();
            }
        }

        /// <summary>Runs a context action after dismissing its menu.</summary>
        /// <param name="index">Index of the selected menu action.</param>
        private void RunPathMenuItem(int index)
        {
            Action run = pathMenu[index].Run;
            pathMenu.Clear();
            run();
            Repaint();
        }

        /// <summary>Draws the context actions over the preview.</summary>
        private void DrawPathMenu()
        {
            if (pathMenu.Count == 0 || Event.current.type != EventType.Repaint)
                return;
            Rect rect = PathMenuRect();
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(0.16f, 0.16f, 0.17f) : new Color(0.92f, 0.92f, 0.92f));
            for (int index = 0; index < pathMenu.Count; index++)
            {
                Rect row = new Rect(rect.x + 1f, rect.y + 1f + index * menuRow, rect.width - 2f, menuRow);
                if (menuIndex == index || row.Contains(Event.current.mousePosition))
                    EditorGUI.DrawRect(row, new Color(0.32f, 0.57f, 0.81f, 0.35f));
                row.xMin += 8f;
                EditorGUI.LabelField(row, pathMenu[index].Label);
            }
        }

        /// <summary>Extends the path and preserves the existing points and arrivals.</summary>
        /// <param name="spline">Spline to extend beyond its current end.</param>
        private void ExtendPath(TweenSpline spline)
        {
            EditPath(spline, "Extend spline", () =>
            {
                int last = spline.Points.Length - 1;
                TweenSplinePoint start = spline.Points[last];
                Vector3 chord = Vector3.right * 2f;
                if ((Track.EnabledAxes & TweenAxes.X) == 0)
                    chord = (Track.EnabledAxes & TweenAxes.Y) != 0 ? Vector3.up * 2f : Vector3.forward * 2f;
                if (last > 0)
                {
                    Vector3 direction = start.Position - spline.Points[last - 1].Position;
                    if (direction.sqrMagnitude > 0.0001f)
                        chord = direction;
                }
                start.Interpolation = TweenInterpolation.Cubic;
                start.Outgoing = chord / 3f;
                float location = start.Location + 1f;
                Array.Resize(ref spline.Points, last + 2);
                spline.Points[last] = start;
                spline.Points[last + 1] = new TweenSplinePoint
                {
                    Location = location, Position = start.Position + chord, Incoming = -start.Outgoing
                };
                int marker = spline.Timing.Length - 1;
                float departure = spline.Timing[marker].Time + spline.Timing[marker].Wait;
                float travelEnd = Draft.Duration - spline.PoseDelay(float.PositiveInfinity);
                if (travelEnd <= departure)
                    travelEnd = departure + (marker > 0 ? Mathf.Max(0.25f, departure - spline.Timing[marker - 1].Time) : 1f);
                Array.Resize(ref spline.Timing, marker + 2);
                spline.Timing[marker + 1] = new TweenTimingKey { Location = location, Time = travelEnd };
                Track.PoseOnly = false;
                Draft.Duration = Mathf.Max(Draft.Duration, spline.EndTime);
                SelectPoint(last + 1);
            });
        }

        /// <summary>Records a menu operation and converts legacy data only upon editing.</summary>
        /// <param name="spline">Path captured when the menu opened.</param>
        /// <param name="label">Undo label.</param>
        /// <param name="edit">Mutation to apply.</param>
        private void EditPath(TweenSpline spline, string label, Action edit)
        {
            TweenTrack track = Track;
            if (track == null)
                return;
            Undo.RegisterCompleteObjectUndo(Draft, label);
            track.Spline = spline;
            path = spline;
            edit();
            Changed();
        }

        #endregion
    }
}
