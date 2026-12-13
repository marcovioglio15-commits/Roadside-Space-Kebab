using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Saves and resolves Unity object IDs for Player Studio's Play Mode recovery.</summary>
    internal static class PlayerStudioSceneReference
    {
        #region Methods

        #region Identity

        /// <summary>Reads the Unity ID used to find the object after Play Mode.</summary>
        /// <param name="value">Scene object or asset to look up, if assigned.</param>
        /// <returns>The global object ID as text, or an empty string when there is no object.</returns>
        public static string Capture(Object value)
        {
            return value != null ? GlobalObjectId.GetGlobalObjectIdSlow(value).ToString() : string.Empty;
        }

        /// <summary>Finds the loaded object with the saved Unity ID.</summary>
        /// <typeparam name="T">Expected object type.</typeparam>
        /// <param name="identity">Global object ID saved before Play Mode.</param>
        /// <returns>The matching object, or null when it is missing or has a different type.</returns>
        public static T Resolve<T>(string identity) where T : Object
        {
            return GlobalObjectId.TryParse(identity, out GlobalObjectId id)
                ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as T : null;
        }

        #endregion

        #endregion
    }
}
