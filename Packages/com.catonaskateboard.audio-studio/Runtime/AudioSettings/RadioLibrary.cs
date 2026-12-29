using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Shares the player's station preference and scanned playlists across menus and scenes.</summary>
    public static class RadioLibrary
    {
        #region State

        private const string preference = "Radio.ChannelMode";
        private static readonly string[] formatExtensions =
            { ".wav", ".mp3", ".ogg", ".flac", ".aif", ".aiff", ".it", ".mod", ".s3m", ".xm" };
        private static readonly HashSet<string> extensions = new HashSet<string>(formatExtensions, StringComparer.OrdinalIgnoreCase);
        private static IReadOnlyList<RadioFileChannel> channels = Array.Empty<RadioFileChannel>();
        private static bool initialized;
        private static RadioChannelMode mode;

        #endregion

        #region Properties

        /// <summary>Folder beside the standalone executable, or beside Assets in the editor.</summary>
        public static string Folder => Path.Combine(Application.platform == RuntimePlatform.OSXPlayer
            ? Path.GetDirectoryName(Path.GetDirectoryName(Application.dataPath)) : Path.GetDirectoryName(Application.dataPath), "Radio");
        /// <summary>Saved station preference used by every radio.</summary>
        public static RadioChannelMode Mode { get { Initialize(); return mode; } }
        /// <summary>Scanned stations in button-press order.</summary>
        public static IReadOnlyList<RadioFileChannel> Channels => channels;

        /// <summary>Plain text summary of the last scan, including any inaccessible folders.</summary>
        public static string ScanResult { get; private set; } = string.Empty;
        /// <summary>File extensions accepted by the scanner, in the order shown in Settings.</summary>
        public static string SupportedFormats { get; } = string.Join(", ", formatExtensions);
        /// <summary>Changes when an applied setting or scan updates the available stations.</summary>
        public static uint Revision { get; private set; }

        #endregion

        #region Methods

        /// <summary>Counts the entries that play before the first local playlist.</summary>
        /// <param name="mode">Source mode selected for playback or preview.</param>
        /// <param name="defaultCount">Number of configured default entries.</param>
        /// <returns>The configured count or the virtual Off entry in Your channels.</returns>
        public static int LocalChannelStart(RadioChannelMode mode, int defaultCount) =>
            mode == RadioChannelMode.YourChannels ? 1 : defaultCount;

        /// <summary>Resets static state when entering Play Mode without a domain reload.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            initialized = false;
            mode = RadioChannelMode.DefaultChannels;
            channels = Array.Empty<RadioFileChannel>();
            ScanResult = string.Empty;
            Revision++;
        }

        /// <summary>Loads the preference once and scans when the saved mode uses local stations.</summary>
        public static void Initialize()
        {
            if (initialized)
                return;
            initialized = true;
            int stored = PlayerPrefs.GetInt(preference, 0);
            mode = stored is >= 0 and <= 2 ? (RadioChannelMode)stored : RadioChannelMode.DefaultChannels;
            if (mode != RadioChannelMode.DefaultChannels)
                Scan();
        }

        /// <summary>Applies and stores the player's selected source for radio stations.</summary>
        /// <param name="value">Confirmed menu setting.</param>
        public static void Apply(RadioChannelMode value)
        {
            Initialize();
            if (value == mode)
                return;
            mode = value;
            PlayerPrefs.SetInt(preference, (int)mode);
            Revision++;
            if (mode != RadioChannelMode.DefaultChannels && ScanResult.Length == 0)
                Scan();
        }

        /// <summary>Rebuilds stations from supported file names in the radio folder.</summary>
        public static void Scan()
        {
            List<RadioFileChannel> found = new List<RadioFileChannel>();
            List<string> results = new List<string>();
            int skipped = 0;
            int total = 0;
            try
            {
                string root = Folder;
                Directory.CreateDirectory(root);
                List<string> loose = new List<string>();
                ReadTracks(root, loose, ref skipped, false);
                // Divide loose files across up to three stations. Named folders each become one station.
                int looseStations = Math.Min(3, loose.Count);
                for (int index = 0; index < looseStations; index++)
                {
                    List<string> tracks = new List<string>();
                    for (int track = index; track < loose.Count; track += looseStations)
                        tracks.Add(loose[track]);
                    AddChannel("loose:" + index, "Your Channel " + (index + 1), tracks, found, results, ref total);
                }
                string[] folders = Directory.GetDirectories(root);
                Array.Sort(folders, ComparePaths);
                foreach (string folder in folders)
                {
                    List<string> tracks = new List<string>();
                    ReadTracks(folder, tracks, ref skipped, true);
                    string name = Path.GetFileName(folder);
                    AddChannel("folder:" + name, name, tracks, found, results, ref total);
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                found.Clear();
                ScanResult = "Radio folder unavailable. " + error.Message;
                channels = found.AsReadOnly();
                Revision++;
                return;
            }
            ScanResult = total == 0 ? "No supported audio files found." : $"{total} tracks across {found.Count} channels\n"
                + string.Join("\n", results);
            if (skipped > 0)
                ScanResult += $"\nSkipped {skipped} inaccessible folders or links.";
            channels = found.AsReadOnly();
            Revision++;
        }

        /// <summary>Reads supported files from one folder and optionally walks its physical subfolders.</summary>
        /// <param name="folder">Folder owned by the player's radio library.</param>
        /// <param name="tracks">Playlist receiving the discovered files.</param>
        /// <param name="skipped">Count of unreadable folders and links to skip.</param>
        /// <param name="recursive">Whether subfolders belong to the same station.</param>
        private static void ReadTracks(string folder, List<string> tracks, ref int skipped, bool recursive)
        {
            EnumerationOptions options = new EnumerationOptions
            {
                AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = false
            };
            Stack<string> pending = new Stack<string>();
            pending.Push(folder);
            while (pending.Count > 0)
            {
                string current = pending.Pop();
                try
                {
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    {
                        skipped++;
                        continue;
                    }
                    foreach (string file in Directory.EnumerateFiles(current, "*", options))
                        if (extensions.Contains(Path.GetExtension(file)))
                            tracks.Add(file);
                    if (recursive)
                        foreach (string child in Directory.EnumerateDirectories(current, "*", options))
                            pending.Push(child);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    skipped++;
                }
            }
            tracks.Sort(ComparePaths);
        }

        /// <summary>Adds a nonempty station and records its track count for the settings page.</summary>
        /// <param name="id">Stable station identifier.</param>
        /// <param name="name">Station label shown in the scan summary.</param>
        /// <param name="tracks">Supported files belonging to this station.</param>
        /// <param name="found">Station list being built.</param>
        /// <param name="results">Text summaries for each station.</param>
        /// <param name="total">Total track count across the scan.</param>
        private static void AddChannel(string id, string name, List<string> tracks, List<RadioFileChannel> found,
            List<string> results, ref int total)
        {
            if (tracks.Count == 0)
                return;
            found.Add(new RadioFileChannel(id, name, tracks));
            results.Add($"{name} ({tracks.Count})");
            total += tracks.Count;
        }

        /// <summary>Sorts names consistently and breaks case-insensitive ties by exact spelling.</summary>
        /// <param name="first">First path.</param>
        /// <param name="second">Second path.</param>
        /// <returns>Order of the paths.</returns>
        private static int ComparePaths(string first, string second)
        {
            int result = StringComparer.OrdinalIgnoreCase.Compare(first, second);
            return result != 0 ? result : StringComparer.Ordinal.Compare(first, second);
        }

        #endregion
    }
}
