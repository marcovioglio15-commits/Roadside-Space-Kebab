using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Turns a world counter to face the gameplay camera.</summary>
    [DisallowMultipleComponent]
    public sealed class CounterFacing : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Facing")]
        [Tooltip("Camera the counter faces. Leave empty to use the Hover Observer camera.")]
        [SerializeField]
        private Camera view;

        #endregion

        #region Methods

        #region Rotation

        /// <summary>Copies the camera rotation after the camera moves.</summary>
        private void LateUpdate()
        {
            // Use the observer's cached view if no camera was assigned.
            Camera current = view != null ? view : HoverObserver.ActiveView;
            if (current != null)
                transform.rotation = current.transform.rotation;
        }

        #endregion

        #endregion
    }
}
