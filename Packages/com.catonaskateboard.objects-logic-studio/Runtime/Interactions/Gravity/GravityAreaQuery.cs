using System;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Finds colliders that may join an active gravity field.</summary>
    internal sealed class GravityAreaQuery
    {
        #region State

        private Collider[] hits = new Collider[32];

        #endregion
        #region Methods
        #region Query

        /// <summary>Checks the field area and offers nearby bodies and player motors to the generator.</summary>
        /// <param name="owner">Generator that decides which overlaps can join.</param>
        internal void Scan(ObjectGravityGenerator owner)
        {
            GravityArea area = owner.Settings.Area;
            int count;
            // Grow and retry only when the query fills the buffer.
            while (true)
            {
                count = area.Overlap(owner.transform, hits);
                if (count < hits.Length)
                    break;
                Array.Resize(ref hits, checked(hits.Length * 2));
            }
            // Offer each hit, then clear the stored collider reference.
            for (int index = 0; index < count; index++)
            {
                Collider hit = hits[index];
                if (owner.Settings.AffectObjects && hit.attachedRigidbody != null)
                    owner.Include(hit.attachedRigidbody);
                if (owner.Settings.AffectPlayer)
                    owner.IncludePlayer(hit.GetComponentInParent<PlayerCharacterControllerMotor>());
                hits[index] = null;
            }
        }

        #endregion
        #endregion
    }
}
