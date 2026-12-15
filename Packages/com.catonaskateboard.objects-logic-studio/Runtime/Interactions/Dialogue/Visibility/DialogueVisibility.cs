using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Reuses dialogue sight checks from the same camera and frame.</summary>
    internal sealed class DialogueVisibility
    {
        #region State

        private readonly HoverPhysics physics = new HoverPhysics();
        private readonly Dictionary<(ObjectDialogue, int), bool> results = new Dictionary<(ObjectDialogue, int), bool>();
        private HoverObserver observer;
        private int frame = -1;

        #endregion

        #region Methods

        #region Queries

        /// <summary>Checks whether the cursor can reach the dialogue's colliders.</summary>
        /// <param name="context">Observer with the player and camera for this check.</param>
        /// <param name="dialogue">Dialogue that requires sight.</param>
        /// <param name="mask">Layers that can block sight for the candidate block.</param>
        /// <returns>True if the cursor hits the dialogue and the obstacle mask permits the hit.</returns>
        internal bool HasSight(HoverObserver context, ObjectDialogue dialogue, LayerMask mask)
        {
            if (context == null || context.View == null || context.Player == null || dialogue == null)
                return false;
            // Projectile input already provides a specific hit point.
            if (InteractionProjectileInput.CursorUse)
                return InteractionProjectileInput.Allows(dialogue) && physics.HasSight(context, dialogue.transform,
                    InteractionProjectileInput.TargetPoint, mask);
            // Update physics once for this observer before checking its first dialogue.
            if (frame != Time.frameCount || observer != context)
            {
                results.Clear();
                frame = Time.frameCount;
                observer = context;
                Physics.SyncTransforms();
            }
            if (!results.TryGetValue((dialogue, mask.value), out bool visible))
            {
                visible = dialogue.SightGeometry.Visible(context, dialogue, physics, mask);
                results.Add((dialogue, mask.value), visible);
            }
            return visible;
        }

        /// <summary>Clears sight results when the observer or Play session changes.</summary>
        internal void Reset()
        {
            results.Clear();
            observer = null;
            frame = -1;
        }

        #endregion

        #endregion
    }
}
