using System.IO;
using System.Xml;

namespace CatOnASkateboard.AudioStudio.Editor
{
    /// <summary>Resolves the bank destination set in an FMOD Studio project.</summary>
    public static class FmodBankPaths
    {
        #region Methods

        #region Project Paths

        /// <summary>Finds where the Studio project exports banks. Uses the Build folder by default.</summary>
        /// <param name="project">Absolute path of an existing fspro project.</param>
        /// <returns>Full path to the folder containing the platform bank folders.</returns>
        public static string FromProject(string project)
        {
            // Resolve relative export paths from the folder containing the .fspro file.
            string directory = Path.GetDirectoryName(project);
            string workspace = Path.Combine(directory, "Metadata", "Workspace.xml");
            string output = null;
            if (File.Exists(workspace))
            {
                XmlDocument document = new XmlDocument { XmlResolver = null };
                using (XmlReader reader = XmlReader.Create(workspace, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                    document.Load(reader);
                output = document.SelectSingleNode("/objects/object[@class='Workspace']/property[@name='builtBanksOutputDirectory']/value")?.InnerText;
            }
            return Path.GetFullPath(Path.Combine(directory, string.IsNullOrWhiteSpace(output) ? "Build" : output));
        }

        #endregion

        #endregion
    }
}
