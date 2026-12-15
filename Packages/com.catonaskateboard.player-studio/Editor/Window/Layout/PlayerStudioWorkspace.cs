using CatOnASkateboard.StudioColors.Editor;
using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Builds the Player Studio panels around Unity's Scene view and shared Apply footer.</summary>
    internal sealed class PlayerStudioWorkspace
    {
        #region Elements

        private readonly TwoPaneSplitView split;
        private readonly Label warningLabel;
        private readonly Button applyButton;
        private readonly Button discardButton;
        private bool previewVisible;
        private bool modulesVisible;
        private readonly ScrollView controls;
        private readonly ScrollView transformScroll;
        private readonly ToolbarButton quickPlayButton;
        private readonly IMGUIContainer viewport;
        private readonly IMGUIContainer gameViewport;

        #endregion

        #region Methods

        #region Construction

        /// <summary>Builds the layout and reuses the Scene view for the preview.</summary>
        /// <param name="root">Window root created by SceneView.</param>
        /// <param name="drawControls">Draws the scrollable preset fields.</param>
        /// <param name="drawTransform">Draws the Transform fields above the preview.</param>
        /// <param name="apply">Saves the pending preset and scene edits.</param>
        /// <param name="discard">Drops the pending preset and scene edits.</param>
        /// <param name="togglePreview">Opens or closes the preview pane.</param>
        /// <param name="framePlayer">Frames the selected player.</param>
        /// <param name="editTransform">Opens or closes the Transform controls.</param>
        /// <param name="toggleModules">Opens or closes the module pane.</param>
        /// <param name="placement">Toggles scene placement above the preview.</param>
        /// <param name="defaults">Stages default slots for the selected player.</param>
        /// <param name="useSelected">Opens the player selected in the Hierarchy.</param>
        /// <param name="createDefault">Creates a default player and saves its prefab.</param>
        /// <param name="quickPlay">Tests current drafts in the dedicated test scene, or stops the active test.</param>
        /// <param name="synchronize">Prepares the saved presets to apply to the scene.</param>
        /// <param name="showModules">Saved visibility of the module pane.</param>
        /// <param name="showPreview">Saved visibility of the scene pane.</param>
        /// <param name="drawGame">Draws the Quick Play camera when a test runs.</param>
        public PlayerStudioWorkspace(VisualElement root, Action drawControls, Action drawTransform, Action apply, Action discard,
            Action togglePreview, Action framePlayer, Action editTransform, Action toggleModules, Action placement,
            Action defaults, Action useSelected, Action createDefault, Action quickPlay, Action synchronize, bool showModules, bool showPreview, Action drawGame)
        {
            // Move the existing Scene view into the preview pane.
            viewport = root.Q<IMGUIContainer>();
            if (viewport == null)
                throw new InvalidOperationException("Unity did not create the native Scene view viewport.");

            viewport.name = "player-scene-viewport";
            viewport.RemoveFromHierarchy();
            previewVisible = showPreview;
            modulesVisible = showModules;

            // Keep the menus above the split so either pane can be reopened.
            Toolbar toolbar = new Toolbar();
            ToolbarMenu viewsMenu = new ToolbarMenu { text = "Views", tooltip = "Show or hide Scene Preview and Modules." };
            viewsMenu.menu.AppendAction("Scene Preview", _ => togglePreview(),
                _ => previewVisible ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            viewsMenu.menu.AppendAction("Modules", _ => toggleModules(),
                _ => modulesVisible ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            toolbar.Add(viewsMenu);
            ToolbarMenu playerMenu = new ToolbarMenu { text = "Player", tooltip = "Choose or create a player, or load its presets." };
            playerMenu.menu.AppendAction("Create Default Player…", _ => createDefault());
            playerMenu.menu.AppendAction("Use Selected Player", _ => useSelected());
            playerMenu.menu.AppendAction("Load Default Configuration", _ => defaults());
            playerMenu.menu.AppendAction("Load Saved Presets into Draft", _ => synchronize());
            toolbar.Add(playerMenu);
            root.Add(toolbar);

            // Give the remaining height to the split and keep the footer below it.
            split = new TwoPaneSplitView(0, 320f, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1f;
            split.style.minHeight = 0f;
            split.viewDataKey = "player-studio-split";
            VisualElement controlsPane = new VisualElement();
            controlsPane.style.minHeight = 0f;
            controlsPane.style.minWidth = 0f;
            IMGUIContainer transformPanel = FieldPane(drawTransform);
            transformPanel.name = "preview-transform-panel";
            transformPanel.style.flexShrink = 0f;

            controls = new ScrollView(ScrollViewMode.Vertical);
            controls.style.flexGrow = 1f;
            controls.style.minWidth = 0f;
            controls.style.minHeight = 0f;
            controls.viewDataKey = "player-studio-controls";
            controls.Add(FieldPane(drawControls));
            controlsPane.Add(controls);
            split.Add(controlsPane);

            // Use separate views for editing the scene and playing the test.
            VisualElement scenePane = new VisualElement();
            scenePane.style.minWidth = 0f;
            scenePane.style.minHeight = 0f;
            Toolbar sceneToolbar = new Toolbar();
            sceneToolbar.style.flexShrink = 0f;
            sceneToolbar.style.flexWrap = Wrap.Wrap;
            sceneToolbar.style.height = StyleKeyword.Auto;
            sceneToolbar.style.minHeight = 20f;
            sceneToolbar.Add(new Label("Scene Preview"));
            quickPlayButton = new ToolbarButton(quickPlay)
            {
                text = "Quick Play",
                tooltip = "Test the current draft in a copy of Player Test. Stop returns to this workspace."
            };
            sceneToolbar.Add(quickPlayButton);
            ToolbarButton frameButton = new ToolbarButton(framePlayer)
            {
                text = "Frame Player",
                tooltip = "Fit the player and its draft capsule in the preview."
            };
            frameButton.style.marginLeft = StyleKeyword.Auto;
            sceneToolbar.Add(frameButton);
            sceneToolbar.Add(new ToolbarButton(editTransform) { text = "Edit Transform", tooltip = "Show or hide the player's draft Transform fields." });
            sceneToolbar.Add(new ToolbarButton(placement) { text = "Scene Placement", tooltip = "Show settings for placing a player in a saved scene." });
            sceneToolbar.Add(new ToolbarButton(togglePreview) { text = "Close", tooltip = "Hide the preview. Reopen it from Views." });
            scenePane.Add(sceneToolbar);
            transformScroll = new ScrollView(ScrollViewMode.Vertical);
            transformScroll.style.maxHeight = 270f;
            transformScroll.style.flexShrink = 1f;
            transformScroll.style.minHeight = 0f;
            transformScroll.Add(transformPanel);
            scenePane.Add(transformScroll);
            // Let the Scene view fill the space below its toolbar.
            viewport.style.position = Position.Relative;
            viewport.style.top = StyleKeyword.Auto;
            viewport.style.bottom = StyleKeyword.Auto;
            viewport.style.left = StyleKeyword.Auto;
            viewport.style.right = StyleKeyword.Auto;
            viewport.style.flexGrow = 1f;
            viewport.style.flexBasis = 0f;
            viewport.style.minHeight = 80f;
            scenePane.Add(viewport);
            gameViewport = new IMGUIContainer(drawGame) { name = "player-game-viewport", focusable = true };
            gameViewport.style.flexGrow = 1f;
            gameViewport.style.flexBasis = 0f;
            gameViewport.style.minHeight = 80f;
            gameViewport.style.display = DisplayStyle.None;
            scenePane.Add(gameViewport);
            split.Add(scenePane);
            root.Add(split);

            // Limit the warning height so Apply and Discard stay visible.
            VisualElement footer = new VisualElement();
            footer.style.flexShrink = 0f;
            footer.style.paddingLeft = 6f;
            footer.style.paddingRight = 6f;
            footer.style.paddingTop = 4f;
            footer.style.paddingBottom = 4f;
            warningLabel = new Label();
            warningLabel.style.whiteSpace = WhiteSpace.Normal;
            warningLabel.style.maxHeight = 54f;
            warningLabel.style.overflow = Overflow.Hidden;
            warningLabel.style.color = new Color(1f, 0.72f, 0.32f);
            footer.Add(warningLabel);
            VisualElement actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.flexShrink = 0f;
            applyButton = CreateAction("Apply", "Save the pending preset and scene edits together.", apply);
            discardButton = CreateAction("Discard", "Drop all pending edits and reload the saved values.", discard);
            actions.Add(applyButton);
            actions.Add(discardButton);
            footer.Add(actions);
            root.Add(footer);

            // Change the split direction when the window becomes too narrow for side-by-side panes.
            root.RegisterCallback<GeometryChangedEvent>(HandleGeometryChanged);
            SetPreviewVisible(showPreview);
        }

        /// <summary>Creates a footer button that shares the row width with the other action.</summary>
        /// <param name="text">Visible action name.</param>
        /// <param name="tooltip">Tooltip to show on hover.</param>
        /// <param name="clicked">Callback to run when clicked.</param>
        /// <returns>The sized footer button.</returns>
        private static Button CreateAction(string text, string tooltip, Action clicked)
        {
            Button button = new Button(clicked) { text = text, tooltip = tooltip };
            button.style.height = 26f;
            button.style.flexGrow = 1f;
            button.style.flexBasis = 0f;
            return button;
        }

        /// <summary>Wraps IMGUI fields so their layout uses the width of their own pane.</summary>
        /// <param name="draw">Draws the controls shown in the pane.</param>
        /// <returns>The IMGUI container for the controls.</returns>
        private static IMGUIContainer FieldPane(Action draw)
        {
            IMGUIContainer pane = new IMGUIContainer();
            pane.onGUIHandler = () =>
            {
                using StudioFieldLayout.WidthScope width = new StudioFieldLayout.WidthScope(pane.contentRect.width);
                draw();
            };
            return pane;
        }

        #endregion

        #region State

        /// <summary>Switches between the Scene view and the Quick Play view.</summary>
        /// <param name="available">Whether a configuration can currently start a test.</param>
        internal void UpdateQuickPlay(bool available)
        {
            bool running = PlayerQuickPlay.IsActive && EditorApplication.isPlaying;
            quickPlayButton.text = running ? "Stop Test" : "Quick Play";
            quickPlayButton.SetEnabled(running || available && !EditorApplication.isPlayingOrWillChangePlaymode);
            viewport.style.display = running ? DisplayStyle.None : DisplayStyle.Flex;
            gameViewport.style.display = running ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Saves the current split size and scroll offsets in the workspace snapshot.</summary>
        /// <param name="snapshot">Snapshot receiving the current layout.</param>
        internal void Capture(PlayerWorkspaceStore.Snapshot snapshot)
        {
            // Read the actual split size only while both panes are visible.
            if (previewVisible && modulesVisible && split.fixedPane != null)
                snapshot.Split = split.orientation == TwoPaneSplitViewOrientation.Horizontal
                ? split.fixedPane.resolvedStyle.width : split.fixedPane.resolvedStyle.height;
            snapshot.ControlsScroll = controls.scrollOffset;
            snapshot.TransformScroll = transformScroll.scrollOffset;
        }

        /// <summary>Restores scroll and splitter values after the new window finishes its first layout.</summary>
        /// <param name="snapshot">Previously captured layout.</param>
        internal void Restore(PlayerWorkspaceStore.Snapshot snapshot)
        {
            // Wait one layout pass so saved offsets survive UI Toolkit's own view restore.
            controls.schedule.Execute(() =>
            {
                if (float.IsFinite(snapshot.Split) && snapshot.Split > 0f)
                {
                    split.fixedPaneInitialDimension = snapshot.Split;
                    if (split.orientation == TwoPaneSplitViewOrientation.Horizontal)
                        split.fixedPane.style.width = snapshot.Split;
                    else
                        split.fixedPane.style.height = snapshot.Split;
                }
                controls.scrollOffset = snapshot.ControlsScroll;
                transformScroll.scrollOffset = snapshot.TransformScroll;
            });
        }


        /// <summary>Updates the footer buttons and shows the current warning.</summary>
        /// <param name="canApply">Whether Apply can run.</param>
        /// <param name="canDiscard">Whether Edit mode has an open or pending session.</param>
        /// <param name="warning">Warning to show in the label and tooltip, or empty to hide it.</param>
        public void UpdateActions(bool canApply, bool canDiscard, string warning)
        {
            applyButton.SetEnabled(canApply);
            discardButton.SetEnabled(canDiscard);
            warningLabel.text = warning;
            warningLabel.tooltip = warning;
            warningLabel.style.display = warning.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Shows or hides the scene preview pane.</summary>
        /// <param name="visible">Whether the scene pane should receive space and input.</param>
        public void SetPreviewVisible(bool visible)
        {
            previewVisible = visible;
            RefreshVisibility();
        }

        /// <summary>Shows or hides the module controls pane.</summary>
        /// <param name="visible">Whether the module pane receives layout space.</param>
        public void SetModulesVisible(bool visible)
        {
            modulesVisible = visible;
            RefreshVisibility();
        }

        /// <summary>Updates the split to show whichever panes are open.</summary>
        private void RefreshVisibility()
        {
            // Open both sides before hiding the requested pane.
            split.style.display = previewVisible || modulesVisible ? DisplayStyle.Flex : DisplayStyle.None;
            split.UnCollapse();
            if (!modulesVisible)
                split.CollapseChild(0);
            else if (!previewVisible)
                split.CollapseChild(1);
        }

        /// <summary>Stacks the scene below the controls when a dock cannot fit both panels side by side.</summary>
        /// <param name="change">New workspace geometry provided by UI Toolkit.</param>
        private void HandleGeometryChanged(GeometryChangedEvent change)
        {
            // Keep the existing panes and update only the split direction and size.
            TwoPaneSplitViewOrientation orientation = change.newRect.width >= 720f
                ? TwoPaneSplitViewOrientation.Horizontal : TwoPaneSplitViewOrientation.Vertical;
            if (split.orientation == orientation)
                return;

            split.fixedPaneInitialDimension = orientation == TwoPaneSplitViewOrientation.Horizontal ? 320f : 220f;
            split.orientation = orientation;
            if (orientation == TwoPaneSplitViewOrientation.Vertical)
                split.fixedPane.style.height = 220f;
            else
                split.fixedPane.style.width = 320f;
            SetPreviewVisible(previewVisible);
        }

        #endregion

        #endregion
    }
}
