using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Lets Studio windows refresh after an asset write or Undo.</summary>
    public static class StudioSourceChanges
    {
        #region State

        private static bool pending;

        #endregion
        #region Events

        /// <summary>Tells windows that saved values may have changed. Each window decides whether to reload its draft.</summary>
        public static event Action Changed;

        #endregion
        #region Methods
        #region Notifications

        /// <summary>Queues one refresh on the next editor delay call after all current writes finish.</summary>
        public static void Notify()
        {
            if (pending)
                return;
            pending = true;
            EditorApplication.delayCall += Publish;
        }

        /// <summary>Calls each window and logs its refresh failures so the other windows can continue.</summary>
        private static void Publish()
        {
            pending = false;
            if (Changed == null)
                return;
            foreach (Action changed in Changed.GetInvocationList())
                try
                {
                    changed();
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Studio source refresh failed: " + exception.Message);
                }
        }

        #endregion
        #endregion
    }
}
