using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Marks the starting position and facing direction for Player Studio Quick Play.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerTestSpawn : MonoBehaviour
    {
        #region Methods

#if UNITY_EDITOR
        /// <summary>Draws the player start point and forward direction when selected.</summary>
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.85f, 1f);
            Gizmos.DrawWireSphere(transform.position, 0.2f);
            Gizmos.DrawRay(transform.position, transform.forward);
        }
#endif

        #endregion
    }
}
