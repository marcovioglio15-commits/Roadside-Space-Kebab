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

        #endregion

        #region Methods

        /// <summary>Clears the scene editing selection after a source or track change.</summary>
        private void ClearSelection()
        {
            Point = Timing = PosePoint = -1;
            pathMenu.Clear();
        }

        /// <summary>Selects a spatial point and samples the time at its location.</summary>
        /// <param name="index">Index of the selected point.</param>
        internal void SelectPoint(int index)
        {
            Point = index;
            selectionExpanded = true;
            Timing = PosePoint = -1;
            if (path != null && index >= 0 && index < path.Points.Length)
                Seek(path.PlaybackTimeAt(path.Points[index].Location));
        }

        /// <summary>Selects an arrival marker and samples the pose at that time.</summary>
        /// <param name="index">Index of the selected marker.</param>
        internal void SelectTiming(int index)
        {
            Timing = index;
            selectionExpanded = true;
            Point = PosePoint = -1;
            if (path != null && index >= 0 && index < path.Timing.Length)
                Seek(path.PlaybackTimeAt(path.Timing[index].Location));
        }

        /// <summary>Selects the stationary pose sequence attached to a control point.</summary>
        /// <param name="index">Index of the point owning the pose key.</param>
        internal void SelectPoseKey(int index)
        {
            PosePoint = index;
            selectionExpanded = true;
            Point = Timing = -1;
            poseStep = 0;
            if (path != null && index >= 0 && index < path.Points.Length)
                Seek(path.PlaybackTimeAt(path.Points[index].Location));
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
            spline.Points[Point] = point;
            Changed(retain: GUIUtility.hotControl == 0);
        }

        /// <summary>Edits optional local pose overrides and the selected point's outgoing segment.</summary>
        /// <param name="spline">Spline containing the point.</param>
        private void DrawPoint(TweenSpline spline)
        {
            TweenSplinePoint point = spline.Points[Point];
            EditorGUI.BeginChangeCheck();
            DrawPointPose(spline, ref point);
            if (EditorGUI.EndChangeCheck())
                SetPoint(spline, point, true);
            bool hasKey = point.PoseSteps is { Length: > 0 };
            if (StudioFields.Button(hasKey ? "Edit Pose Key" : "Add Pose Key", "Change rotation or scale while holding position at this point."))
            {
                if (hasKey)
                    SelectPoseKey(Point);
                else
                    AddPoseKey(spline, Point);
                return;
            }
            if (Point + 1 >= spline.Points.Length)
                return;
            TweenInterpolation next = (TweenInterpolation)StudioFieldGUI.EnumPopup(
                new GUIContent("Segment", "Shape of the spline as it leaves this point."), point.Interpolation);
            if (next == point.Interpolation)
                return;
            TweenSplinePoint end = spline.Points[Point + 1];
            if (next == TweenInterpolation.Cubic && point.Outgoing == Vector3.zero && end.Incoming == Vector3.zero)
            {
                point.Outgoing = (end.Position - point.Position) / 3f;
                end.Incoming = -point.Outgoing;
            }
            point.Interpolation = next;
            Undo.RegisterCompleteObjectUndo(Draft, "Change spline interpolation");
            spline.Points[Point + 1] = end;
            SetPoint(spline, point, false);
        }

        /// <summary>Shows the values and transitions only for the enabled pose overrides.</summary>
        /// <param name="spline">Spline containing the selected point.</param>
        /// <param name="point">Point being edited.</param>
        private void DrawPointPose(TweenSpline spline, ref TweenSplinePoint point)
        {
            bool rotate = EditorGUILayout.ToggleLeft(new GUIContent("Override Rotation", "Reach a specific local rotation at this point."), point.OverrideRotation);
            if (rotate && !point.OverrideRotation && !point.HasRotationValue)
            {
                Seek(spline.PlaybackTimeAt(point.Location));
                Transform target = Preview.Target(Track.Slot);
                point.Rotation = target != null ? target.localEulerAngles : Vector3.zero;
            }
            point.OverrideRotation = rotate;
            if (rotate)
            {
                point.HasRotationValue = true;
                point.Rotation = planar
                    ? new Vector3(point.Rotation.x, point.Rotation.y,
                        EditorGUILayout.FloatField("Local Z (°)", point.Rotation.z))
                    : EditorGUILayout.Vector3Field("Local Rotation (°)", point.Rotation);
                point.RotationTransition = DrawPoseTransition(point.RotationTransition);
                if (point.RotationTransition != TweenPoseTransition.Instant)
                    point.RotationEasing = DrawTravelEasing(point.RotationEasing);
            }

            bool scale = EditorGUILayout.ToggleLeft(new GUIContent("Override Scale", "Reach a specific local scale at this point."), point.OverrideScale);
            if (scale && !point.OverrideScale && !point.HasScaleValue)
            {
                Seek(spline.PlaybackTimeAt(point.Location));
                Transform target = Preview.Target(Track.Slot);
                point.Scale = target != null ? target.localScale : Vector3.one;
            }
            point.OverrideScale = scale;
            if (scale)
            {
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
        }

        /// <summary>Chooses the easing used while traveling to a point's pose.</summary>
        /// <param name="easing">Current easing profile.</param>
        /// <returns>Selected profile.</returns>
        private static TweenPoseEase DrawTravelEasing(TweenPoseEase easing) => (TweenPoseEase)StudioFieldGUI.EnumPopup(
            new GUIContent("Smoothing", "Shape the change to this pose while moving along the spline."), easing);

        #region Stationary Pose Keys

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
                if (SetPoseSteps(spline, point, updated))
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
                if (SetPoseSteps(spline, point, updated))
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
            if (SetPoseSteps(spline, point, remaining))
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

        /// <summary>Shows sliders for the axes editable in the current workspace.</summary>
        /// <param name="value">Local values to edit.</param>
        /// <param name="rotation">Whether the values are Euler degrees or scale.</param>
        /// <returns>Edited values, retaining axes outside the current workspace.</returns>
        private Vector3 DrawStepAxes(Vector3 value, bool rotation)
        {
            float range = rotation ? 360f : 5f;
            string tooltip = rotation ? "Local angle reached at the end of the step, in degrees." : "Local scale reached at the end of the step.";
            EditorGUILayout.LabelField(rotation ? "Local Rotation (°)" : "Local Scale", EditorStyles.miniLabel);
            if (!rotation || !planar)
            {
                value.x = StudioFieldGUI.FloatField(new GUIContent("X", tooltip), value.x, -range, range);
                value.y = StudioFieldGUI.FloatField(new GUIContent("Y", tooltip), value.y, -range, range);
            }
            if (rotation || !planar)
                value.z = StudioFieldGUI.FloatField(new GUIContent("Z", tooltip), value.z, -range, range);
            return value;
        }

        /// <summary>Adds the first stationary step at the selected point.</summary>
        /// <param name="spline">Spline containing the point.</param>
        /// <param name="index">Point to receive the new pose key.</param>
        private void AddPoseKey(TweenSpline spline, int index)
        {
            if (spline.Points[index].PoseSteps is { Length: > 0 })
                return;
            TweenPoseStep initial = CapturePoseStep(spline.PlaybackTimeAt(spline.Points[index].Location));
            if (SetPoseSteps(spline, index, new[] { initial }))
                SelectPoseKey(index);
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
        /// <param name="index">Point receiving the steps.</param>
        /// <param name="steps">Replacement step sequence.</param>
        /// <returns>True when the change was recorded.</returns>
        private bool SetPoseSteps(TweenSpline spline, int index, TweenPoseStep[] steps)
        {
            foreach (TweenPoseStep step in steps)
                if (!float.IsFinite(step.Duration) || !float.IsFinite(step.Wait) || step.Duration < 0f || step.Wait < 0f)
                {
                    warning = "Stationary step duration and wait need finite values of zero or more.";
                    return false;
                }
            TweenSplinePoint next = spline.Points[index];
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

        /// <summary>Retimes the selected arrival within its neighboring keys.</summary>
        /// <param name="spline">Spline containing the marker.</param>
        private void DrawTiming(TweenSpline spline)
        {
            TweenTimingKey key = spline.Timing[Timing];
            bool last = Timing == spline.Timing.Length - 1;
            TweenTimingKey previousKey = Timing > 0 ? spline.Timing[Timing - 1] : new TweenTimingKey { Time = -1f };
            float previous = previousKey.Time + previousKey.Wait;
            float next = last ? float.PositiveInfinity : spline.Timing[Timing + 1].Time;
            float inserted = spline.PoseDelay(key.Location);
            float low = Mathf.Max(0f, previous);
            float high = last ? Mathf.Max(2f, Mathf.Max(Draft.Duration * 2f, key.Time)) : Mathf.Min(Draft.Duration, next - key.Wait);
            EditorGUI.BeginChangeCheck();
            float shownArrival = key.Time + inserted;
            float arrival = StudioFieldGUI.FloatField(new GUIContent(last && spline.Timing.Length > 1 ? "End Arrival (s)" : "Arrival (s)",
                "Time when the target reaches this spot. Moving the final arrival can change the animation's end."),
                shownArrival, low + inserted, high + inserted);
            float requested = arrival == shownArrival ? key.Time : arrival - inserted;
            float wait = last ? key.Wait : StudioFieldGUI.FloatField(new GUIContent("Wait (s)", "Time to hold after any stationary steps at this location."),
                key.Wait, 0f, Mathf.Max(0f, next - requested));
            if (!EditorGUI.EndChangeCheck())
                return;
            if (!float.IsFinite(requested) || !float.IsFinite(wait) || !float.IsFinite(requested + wait)
                || requested < 0f || wait < 0f || requested <= previous || requested + wait >= next)
            {
                warning = "The arrival must follow the previous wait and leave time to reach the next key.";
                return;
            }
            Undo.RegisterCompleteObjectUndo(Draft, "Change spline arrival or wait");
            Track.Spline = spline;
            spline.Timing[Timing].Time = requested;
            spline.Timing[Timing].Wait = wait;
            if (last)
                Draft.Duration = TweenDurationEdit.LatestEnd(Draft);
            Seek(requested + inserted);
            Changed();
        }

        /// <summary>Offers spatial and arrival operations at the picked viewport location.</summary>
        /// <param name="spline">Path displayed in the viewport.</param>
        /// <param name="point">Picked spatial marker or minus one.</param>
        /// <param name="timing">Picked arrival marker or minus one.</param>
        /// <param name="pose">Picked stationary pose marker or minus one.</param>
        /// <param name="curveLocation">Coordinate of a curve hit, or minus one.</param>
        /// <param name="segment">Segment hit under the pointer, or minus one.</param>
        internal void ShowPathMenu(TweenSpline spline, int point, int timing, int pose, float curveLocation, int segment)
        {
            pathMenu.Clear();
            TweenPreset expected = Draft;
            int expectedIndex = trackIndex;
            float location = pose >= 0 ? spline.Points[pose].Location : timing >= 0 ? spline.Timing[timing].Location
                : point >= 0 ? spline.Points[point].Location : curveLocation;
            int last = spline.Points.Length - 1;
            float end = spline.Points[last].Location;
            if (point >= 0)
                pathMenu.Add(("Select Spline Point", () => SelectPoint(point)));
            int poseIndex = pose >= 0 ? pose : point;
            if (poseIndex >= 0)
            {
                if (spline.Points[poseIndex].PoseSteps is { Length: > 0 })
                {
                    pathMenu.Add(("Edit Pose Key", () => SelectPoseKey(poseIndex)));
                    pathMenu.Add(("Remove Pose Key", () =>
                    {
                        if (Draft == expected && trackIndex == expectedIndex && SetPoseSteps(spline, poseIndex, Array.Empty<TweenPoseStep>()))
                            SelectPoint(poseIndex);
                    }));
                }
                else
                    pathMenu.Add(("Add Pose Key", () =>
                    {
                        if (Draft == expected && trackIndex == expectedIndex)
                            AddPoseKey(spline, poseIndex);
                    }));
            }
            if (last > 0)
            {
                int knot = pose >= 0 ? pose : point;
                int selectedSegment = knot >= 0 ? Mathf.Min(knot, last - 1)
                    : segment >= 0 ? segment : Mathf.Min(spline.PointAtOrBefore(location), last - 1);
                pathMenu.Add(("Straighten Segment", () => Straighten(selectedSegment)));
                if (knot > 0 && knot < last)
                    pathMenu.Add(("Straighten Incoming Segment", () => Straighten(knot - 1)));
            }
            if (point >= 0 && last > 0)
                pathMenu.Add(("Remove Spline Point", () => Edit("Remove spline point", () =>
                {
                    float padding = Mathf.Max(0f, Draft.Duration - TweenDurationEdit.LatestEnd(Draft));
                    TweenSplineEditing.RemovePoint(spline, point);
                    Draft.Duration = TweenDurationEdit.LatestEnd(Draft) + padding;
                    SelectPoint(Mathf.Min(point, spline.Points.Length - 1));
                })));
            if (spline.Points.Length == 1 || point == spline.Points.Length - 1)
                pathMenu.Add(("Extend Path", () => ExtendPath(spline)));
            if (location > 0f && location < end && !Array.Exists(spline.Points, knot => Mathf.Abs(knot.Location - location) < 0.0001f))
                pathMenu.Add(("Insert Spline Point", () => Edit("Insert spline point", () =>
                    SelectPoint(TweenSplineEditing.InsertPoint(spline, location)))));
            int existing = Array.FindIndex(spline.Timing, key => Mathf.Abs(key.Location - location) < 0.001f);
            if (existing >= 0)
                pathMenu.Add(("Edit Arrival Key", () => SelectTiming(existing)));
            else if (location > 0f && location < end)
                pathMenu.Add(("Add Arrival Key", () => Edit("Add spline arrival", () =>
                    SelectTiming(TweenSplineEditing.InsertTiming(spline, location)))));
            if (existing > 0 && existing + 1 < spline.Timing.Length)
                pathMenu.Add(("Remove Arrival Key", () => Edit("Remove spline arrival", () =>
                {
                    TweenSplineEditing.Remove(ref spline.Timing, existing);
                    ClearSelection();
                })));
            menuScreenPoint = Preview.HandleToScreenPoint(Event.current.mousePosition);
            menuIndex = -1;
            Repaint();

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
                if ((Track.Axes & TweenAxes.X) == 0)
                    chord = (Track.Axes & TweenAxes.Y) != 0 ? Vector3.up * 2f : Vector3.forward * 2f;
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
