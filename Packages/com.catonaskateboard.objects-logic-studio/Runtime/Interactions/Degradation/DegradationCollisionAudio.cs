using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.StudioIdentity;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Plays dish clashes for qualifying physics contacts and carry sweeps.</summary>
    internal sealed class DegradationCollisionAudio
    {
        #region State

        private float lastPlayed = float.NegativeInfinity;
        private List<ObjectDispenser> dispensers;

        #endregion

        #region Methods
        #region Playback

        /// <summary>Checks a contact and plays one clash for the pair of objects.</summary>
        /// <param name="owner">Degrading object that received the contact.</param>
        /// <param name="collider">Solid counterpart resolved by physics or a carry sweep.</param>
        /// <param name="speed">Closing speed in metres per second.</param>
        /// <param name="progressed">Whether this contact counted toward degradation.</param>
        internal void Play(ObjectDegradation owner, Collider collider, float speed, bool progressed)
        {
            DegradationCollisionAudioSettings settings = owner.Settings.CollisionAudio;
            // The caller already checked the degradation stage. Apply the sound's own gates here.
            if (!settings.Enabled || collider == null || !progressed && !settings.WithoutDegradation
                || !float.IsFinite(speed) || speed < settings.MinimumSpeed || Time.time <= lastPlayed || Time.time - lastPlayed < settings.Cooldown)
                return;
            ObjectItem counterpart = collider.GetComponentInParent<ObjectItem>();
            ObjectDegradation peer = counterpart != null ? counterpart.GetComponent<ObjectDegradation>() : null;
            if (settings.FilterTargets && !Matches(owner, collider, peer, settings.Targets))
                return;
            // Record playback on both dishes so the second callback does not play it again.
            lastPlayed = Time.time;
            if (peer != null && peer.Settings?.CollisionAudio is { Enabled: true })
                peer.CollisionAudio.lastPlayed = lastPlayed;
            StudioAudio.Play("sfx_dishclash", owner.transform);
        }

        /// <summary>Clears the clash cooldown when a reused object resets.</summary>
        internal void Reset()
        {
            lastPlayed = float.NegativeInfinity;
        }

        #endregion
        #region Matching

        /// <summary>Checks whether the hit object or the supply it dispenses matches the filter.</summary>
        /// <param name="owner">Object that wants to play a clash.</param>
        /// <param name="collider">Counterpart geometry.</param>
        /// <param name="peer">Degradation component on the other object, if present.</param>
        /// <param name="targets">Enabled alternatives.</param>
        /// <returns>True when at least one counterpart rule matches.</returns>
        private bool Matches(ObjectDegradation owner, Collider collider, ObjectDegradation peer, DegradationCollisionTargets targets)
        {
            string source = owner.PrefabId;
            // Compare prefab IDs so two instances of the same saved dish can match.
            if ((targets & DegradationCollisionTargets.SamePrefab) != 0 && !string.IsNullOrEmpty(source) && source == peer?.PrefabId
                || (targets & DegradationCollisionTargets.SharedFlag) != 0 && Shares(owner.Identity, collider.GetComponentInParent<ObjectIdentity>()))
                return true;
            if ((targets & (DegradationCollisionTargets.DispenserPrefab | DegradationCollisionTargets.DispenserFlag)) == 0)
                return false;
            dispensers ??= new List<ObjectDispenser>(2);
            collider.GetComponentsInParent(false, dispensers);
            // Check each dispenser for the item it would supply now.
            foreach (ObjectDispenser dispenser in dispensers)
            {
                ObjectContainer container = dispenser.GetComponent<ObjectContainer>();
                ObjectItem stored = container != null && (dispenser.Settings.UseContainer
                    || container.Settings.LimitToDispenserSpace && !container.Settings.RefillDispenser) ? container.PeekStored() : null;
                GameObject supplied = stored != null ? stored.gameObject : !dispenser.Settings.StoredSupply ? dispenser.Settings.Prefab : null;
                ObjectIdentity identity = stored != null ? stored.Identity : supplied != null ? supplied.GetComponent<ObjectIdentity>() : null;
                if ((targets & DegradationCollisionTargets.DispenserPrefab) != 0 && !string.IsNullOrEmpty(source)
                    && source == supplied?.GetComponent<ObjectDegradation>()?.PrefabId
                    || (targets & DegradationCollisionTargets.DispenserFlag) != 0 && Shares(owner.Identity, identity))
                    return true;
            }
            return false;
        }

        /// <summary>Checks for a shared active flag when the objects collide.</summary>
        /// <param name="first">Impacting object's identity.</param>
        /// <param name="second">Counterpart or supplied-prefab identity.</param>
        /// <returns>True when both identities contain at least one common flag.</returns>
        private static bool Shares(ObjectIdentity first, ObjectIdentity second)
        {
            if (first == null || second == null)
                return false;
            foreach (ObjectFlag flag in first.ActiveFlags)
                if (second.Has(flag))
                    return true;
            return false;
        }

        #endregion
        #endregion
    }
}
