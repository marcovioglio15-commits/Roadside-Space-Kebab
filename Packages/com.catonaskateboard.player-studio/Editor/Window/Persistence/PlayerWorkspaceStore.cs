using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Saves Player Studio workspace data and reconnects its object references when loaded.</summary>
    internal static class PlayerWorkspaceStore
    {
        #region Storage

        internal const string FilePath = "UserSettings/PlayerStudio/workspace.json";
        private const string processKey = "PlayerStudio.Workspace.Process";
        private static readonly Regex references = new Regex(@"((?:\\*"")(?:entityId|instanceID|prefabId)(?:\\*""):[ ]*)([0-9]+)", RegexOptions.Compiled);

        #endregion

        #region Data

        /// <summary>Pairs an ID in the draft JSON with a Unity global object ID.</summary>
        [Serializable]
        internal sealed class Reference
        {
            [Tooltip("Instance ID to replace in the saved draft JSON.")]
            public ulong Instance;
            [Tooltip("Global ID used to find the asset or saved scene object again.")]
            public string Global;
        }

        /// <summary>Stores the draft, its object IDs and the window layout.</summary>
        [Serializable]
        internal sealed class Snapshot
        {
            [Tooltip("Format version used to check whether the workspace can be loaded.")]
            public int Version = 1;
            [Tooltip("Editor session ID used when resolving objects by instance ID.")]
            public string Process;
            [Tooltip("Draft values and saved comparison values as JSON.")]
            public string State;
            [Tooltip("Global ID lookup for the objects referenced by the draft.")]
            public List<Reference> References = new List<Reference>();
            [Tooltip("Window position used when reopened as a floating window.")]
            public Rect Position;
            [Tooltip("Preview camera pivot.")]
            public Vector3 Pivot;
            [Tooltip("Preview camera rotation.")]
            public Quaternion Rotation;
            [Tooltip("Scene view size used for preview zoom.")]
            public float Size;
            [Tooltip("Whether the preview uses an orthographic camera.")]
            public bool Orthographic;
            [Tooltip("Width or height of the controls pane.")]
            public float Split = 320f;
            [Tooltip("Preset controls scroll offset.")]
            public Vector2 ControlsScroll;
            [Tooltip("Preview transform controls scroll offset.")]
            public Vector2 TransformScroll;
        }

        #endregion

        #region Methods

        #region Capture

        /// <summary>Captures the session, object references and preview camera for recovery.</summary>
        /// <param name="state">Current Player Studio session.</param>
        /// <param name="window">Scene view that supplies the window and camera settings.</param>
        /// <returns>The snapshot to save or keep through Play Mode.</returns>
        internal static Snapshot Capture(PlayerStudioState state, SceneView window)
        {
            Snapshot snapshot = new Snapshot
            {
                State = JsonUtility.ToJson(state),
                Process = Process(),
                Position = window.position,
                Pivot = window.pivot,
                Rotation = window.rotation,
                Size = window.size,
                Orthographic = window.orthographic
            };
            // Record the global ID for each distinct object ID in the draft JSON.
            HashSet<ulong> found = new HashSet<ulong>();
            foreach (Match match in references.Matches(snapshot.State))
            {
                ulong instance = ulong.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                if (instance == 0 || !found.Add(instance))
                    continue;
                UnityEngine.Object target = EditorUtility.EntityIdToObject(EntityId.FromULong(instance));
                snapshot.References.Add(new Reference
                {
                    Instance = instance,
                    Global = target != null ? GlobalObjectId.GetGlobalObjectIdSlow(target).ToString() : string.Empty
                });
            }
            return snapshot;
        }

        /// <summary>Writes the workspace to a temporary file before replacing the previous copy.</summary>
        /// <param name="snapshot">Captured session and layout.</param>
        internal static void Save(Snapshot snapshot)
        {
            // Write the complete new JSON before replacing the workspace in UserSettings.
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            string temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(snapshot, true));
            if (File.Exists(FilePath))
                File.Replace(temporary, FilePath, null);
            else
                File.Move(temporary, FilePath);
        }

        #endregion

        #region Recovery

        /// <summary>Loads the saved workspace and checks its format version.</summary>
        /// <returns>The stored snapshot, or null before the first saved workspace.</returns>
        internal static Snapshot Load()
        {
            // A missing file means there is no workspace to restore yet.
            if (!File.Exists(FilePath))
                return null;
            Snapshot snapshot = JsonUtility.FromJson<Snapshot>(File.ReadAllText(FilePath));
            if (snapshot == null || snapshot.Version != 1 || string.IsNullOrEmpty(snapshot.State))
                throw new IOException("The saved Player Studio workspace is invalid or uses an unsupported version.");
            return snapshot;
        }

        /// <summary>Resolves saved references and rebuilds the draft using current Unity IDs.</summary>
        /// <param name="snapshot">Disk or pre-Play snapshot to recover.</param>
        /// <param name="warning">Receives instructions when some scenes or assets are unavailable.</param>
        /// <returns>Recovered session with unresolved references left unassigned.</returns>
        internal static PlayerStudioState Restore(Snapshot snapshot, out string warning)
        {
            // Try the global ID first. Instance IDs are valid only in the same Editor session.
            Dictionary<ulong, ulong> resolved = new Dictionary<ulong, ulong>();
            int missing = 0;
            foreach (Reference reference in snapshot.References)
            {
                UnityEngine.Object target = null;
                if (GlobalObjectId.TryParse(reference.Global, out GlobalObjectId identity))
                    target = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(identity);
                if (target == null && snapshot.Process == Process())
                    target = EditorUtility.EntityIdToObject(EntityId.FromULong(reference.Instance));
                if (target == null)
                    missing++;
                resolved[reference.Instance] = target != null ? EntityId.ToULong(target.GetEntityId()) : 0;
            }
            // Replace old IDs before loading the draft fields.
            string json = references.Replace(snapshot.State, match =>
            {
                ulong previous = ulong.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                return match.Groups[1].Value + (resolved.TryGetValue(previous, out ulong current) ? current : 0)
                    .ToString(CultureInfo.InvariantCulture);
            });
            warning = missing > 0 ? "Some workspace references are missing. Load their scenes or restore their assets, then retry. You can also discard the saved workspace." : string.Empty;
            return JsonUtility.FromJson<PlayerStudioState>(json);
        }

        /// <summary>Gets the ID for this Editor process and keeps it across script reloads.</summary>
        /// <returns>The session ID used to check saved instance IDs.</returns>
        private static string Process()
        {
            // Unsaved scene objects can only be reconnected inside their original Editor process.
            string value = SessionState.GetString(processKey, string.Empty);
            if (value.Length > 0)
                return value;
            value = Guid.NewGuid().ToString();
            SessionState.SetString(processKey, value);
            return value;
        }

        #endregion

        #endregion
    }
}
