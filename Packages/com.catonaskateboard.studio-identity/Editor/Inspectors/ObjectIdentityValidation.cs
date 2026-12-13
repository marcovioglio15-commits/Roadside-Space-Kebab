using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Validates identity selections on the editor thread after asset and scene loading.</summary>
    [InitializeOnLoad]
    internal static class ObjectIdentityValidation
    {
        #region State

        private static readonly ConcurrentQueue<ObjectIdentity> pending = new ConcurrentQueue<ObjectIdentity>();
        private static readonly HashSet<ObjectIdentity> batch = new HashSet<ObjectIdentity>();

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Queues identity changes and checks them on the editor update loop.</summary>
        static ObjectIdentityValidation()
        {
            ObjectIdentity.ValidationRequested += Queue;
            EditorApplication.update += ValidatePending;
        }

        /// <summary>Stores the request for the editor thread so validation can wait for assets.</summary>
        /// <param name="identity">Component whose saved flags changed.</param>
        private static void Queue(ObjectIdentity identity)
        {
            pending.Enqueue(identity);
        }

        #endregion
        #region Validation

        /// <summary>Checks each queued identity once and logs invalid flag lists.</summary>
        internal static void ValidatePending()
        {
            // Wait for imports and compilation so references have time to resolve.
            if (pending.IsEmpty || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;
            while (pending.TryDequeue(out ObjectIdentity identity))
                if (identity != null)
                    batch.Add(identity);
            try
            {
                foreach (ObjectIdentity identity in batch)
                    if (identity != null && !ObjectFlagRules.TryValidate(identity.AuthoredFlags, true, out string warning))
                    {
                        string path = EditorUtility.IsPersistent(identity) ? AssetDatabase.GetAssetPath(identity) : identity.gameObject.scene.path;
                        Debug.LogWarning((string.IsNullOrEmpty(path) ? identity.name : ObjectFlagLabels.Root(identity, path)) + ": " + warning, identity);
                    }
            }
            finally
            {
                batch.Clear();
            }
        }

        #endregion
        #endregion
    }
}
