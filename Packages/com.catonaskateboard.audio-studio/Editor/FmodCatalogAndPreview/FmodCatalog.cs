using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace CatOnASkateboard.AudioStudio.Editor
{
    /// <summary>Builds the event list from an FMOD Studio project or the Unity integration's bank cache.</summary>
    internal static class FmodCatalog
    {
        #region Methods
        #region Reading
        /// <summary>Loads the requested Studio project or the installed integration's bank catalog.</summary>
        /// <param name="connection">FMOD source selected in the preset.</param>
        /// <param name="entries">Destination event list.</param>
        /// <returns>Event count or an explanation of why the catalog could not load.</returns>
        internal static string Load(AudioConnection connection, List<FmodCatalogEntry> entries)
        {
            // The Load Catalog button calls this once. The window searches the results in memory.
            entries.Clear();
            try
            {
                if (connection.UseStudioProject)
                    LoadProject(FmodEditorBridge.ResolvePath(connection.ProjectPath), entries);
                else if (!FmodEditorBridge.ReadCatalog(entries))
                    return "Bank catalogs require the official FMOD integration. A .fspro can be browsed directly.";
                entries.Sort((left, right) => string.Compare(left.Path, right.Path, StringComparison.OrdinalIgnoreCase));
                return entries.Count + " events loaded.";
            }
            catch (Exception exception)
            {
                entries.Clear();
                return "Catalog: " + exception.GetBaseException().Message;
            }
        }

        /// <summary>Reads event names, folder paths and banks from the project's Studio metadata.</summary>
        /// <param name="project">Existing .fspro file.</param>
        /// <param name="entries">Destination catalog.</param>
        private static void LoadProject(string project, List<FmodCatalogEntry> entries)
        {
            if (!File.Exists(project) || !string.Equals(Path.GetExtension(project), ".fspro", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Select an existing .fspro file.");
            string metadata = Path.Combine(Path.GetDirectoryName(project), "Metadata");
            Dictionary<string, XElement> folders = ReadObjects(Path.Combine(metadata, "EventFolder"), "EventFolder");
            Dictionary<string, XElement> banks = ReadObjects(Path.Combine(metadata, "Bank"), "Bank");
            foreach (XElement item in ReadObjects(Path.Combine(metadata, "Event"), "Event").Values)
            {
                string folder = Relation(item, "folder").FirstOrDefault();
                List<string> segments = new List<string> { Property(item, "name") };
                HashSet<string> visited = new HashSet<string>();
                // Walk up to the root and reject folder loops in invalid metadata.
                while (!string.IsNullOrEmpty(folder) && folders.TryGetValue(folder, out XElement parent))
                {
                    if (!visited.Add(folder))
                        throw new InvalidDataException("Cyclic Studio event folder relationship.");
                    segments.Add(Property(parent, "name"));
                    folder = Relation(parent, "folder").FirstOrDefault();
                }
                segments.Reverse();
                FmodCatalogEntry entry = new FmodCatalogEntry { Path = "event:/" + string.Join("/", segments), Guid = (string)item.Attribute("id") };
                foreach (string bank in Relation(item, "banks"))
                    if (banks.TryGetValue(bank, out XElement bankObject))
                        entry.Banks.Add(Property(bankObject, "name"));
                entries.Add(entry);
            }

            // Add preview and parameter details only if the built event ID matches.
            List<FmodCatalogEntry> built = new List<FmodCatalogEntry>();
            if (!FmodEditorBridge.ReadCatalog(built))
                return;
            foreach (FmodCatalogEntry entry in entries)
            {
                FmodCatalogEntry match = built.Find(candidate => SameGuid(candidate.Guid, entry.Guid));
                if (match == null)
                    continue;
                entry.Source = match.Source;
                entry.Spatial = match.Spatial;
                entry.OneShot = match.OneShot;
                entry.Parameters.AddRange(match.Parameters);
            }
        }

        /// <summary>Reads one kind of Studio object from its XML folder.</summary>
        /// <param name="directory">Metadata directory for a single object category.</param>
        /// <param name="className">Studio object class to extract.</param>
        /// <returns>Objects indexed by their Studio IDs.</returns>
        private static Dictionary<string, XElement> ReadObjects(string directory, string className)
        {
            // Keep each XML read local and cap the number of characters per file.
            Dictionary<string, XElement> result = new Dictionary<string, XElement>();
            if (!Directory.Exists(directory))
                return result;
            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 16000000 };
            foreach (string path in Directory.EnumerateFiles(directory, "*.xml"))
                using (XmlReader reader = XmlReader.Create(path, settings))
                    foreach (XElement item in XDocument.Load(reader).Descendants("object"))
                        if ((string)item.Attribute("class") == className && item.Attribute("id") != null)
                            result[(string)item.Attribute("id")] = item;
            return result;
        }
        #endregion

        #region XML Values
        /// <summary>Reads a named value, such as a folder or bank name, from the Studio XML.</summary>
        /// <param name="item">Studio object element.</param>
        /// <param name="name">Requested property.</param>
        /// <returns>Property text or an empty string.</returns>
        private static string Property(XElement item, string name)
        {
            return item.Elements("property").FirstOrDefault(property => (string)property.Attribute("name") == name)?.Element("value")?.Value ?? string.Empty;
        }

        /// <summary>Lists linked object IDs, such as the banks assigned to an event.</summary>
        /// <param name="item">Studio object element.</param>
        /// <param name="name">Relationship name.</param>
        /// <returns>Related object GUIDs.</returns>
        private static IEnumerable<string> Relation(XElement item, string name)
        {
            return item.Elements("relationship").Where(relation => (string)relation.Attribute("name") == name)
                .SelectMany(relation => relation.Elements("destination")).Select(destination => destination.Value);
        }

        /// <summary>Matches an XML event with a built-bank event even if their IDs use different formatting.</summary>
        /// <param name="left">SDK or Studio identity.</param>
        /// <param name="right">SDK or Studio identity.</param>
        /// <returns>Whether both values represent the same GUID.</returns>
        private static bool SameGuid(string left, string right)
        {
            return Guid.TryParse(left, out Guid first) && Guid.TryParse(right, out Guid second) && first == second;
        }
        #endregion
        #endregion
    }

    /// <summary>Stores one event for the catalog picker and preview.</summary>
    internal sealed class FmodCatalogEntry
    {
        #region Fields
        internal string Path;
        internal string Guid;
        internal bool Spatial;
        internal bool OneShot;
        internal object Source;
        internal readonly List<string> Banks = new List<string>();
        internal readonly List<FmodCatalogParameter> Parameters = new List<FmodCatalogParameter>();
        #endregion
    }

    /// <summary>Stores one bank parameter's slider range, default and labels.</summary>
    internal sealed class FmodCatalogParameter
    {
        #region Fields
        internal string Name;
        internal float Minimum;
        internal float Maximum;
        internal float Default;
        internal bool Global;
        internal string[] Labels = Array.Empty<string>();
        #endregion
    }
}
