using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Shows editor errors when a flag edit cannot be applied.</summary>
    internal static class ObjectFlagOperations
    {
        #region Methods
        #region Diagnostics

        /// <summary>Shows the failure details in a dialog and the Console.</summary>
        /// <param name="message">Reason the operation failed.</param>
        /// <param name="details">Paths or validation warnings that explain the failure.</param>
        internal static void Report(string message, IEnumerable<string> details)
        {
            string complete = message + "\n" + string.Join("\n", details);
            Debug.LogWarning(complete);
            EditorUtility.DisplayDialog("Identity Flags", complete, "OK");
        }

        #endregion
        #endregion
    }
}
