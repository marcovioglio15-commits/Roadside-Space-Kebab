using CatOnASkateboard.AudioStudio;
using CatOnASkateboard.StudioIdentity;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Filters physical and swept dish contacts without polling or runtime prefab discovery.</summary>
    internal sealed class DegradationCollisionAudio
    {
        #region State

        private float lastPlayed = float.NegativeInfinity;
        private List<ObjectDispenser> dispensers;

        #endregion

        #region Methods
        #region Playback

        /// <summary>Plays one eligible clash and suppresses the counterpart's duplicate callback.</summary>
        /// <param name="owner">Degrading object that received the contact.</param>
        /// <param name="collider">Solid counterpart resolved by physics or a carry sweep.</param>
        /// <param name="speed">Closing speed in metres per second.</param>
        /// <param name="progressed">Whether this contact counted toward degradation.</param>
        internal void Play(ObjectDegradation owner, Collider collider, float speed, bool progressed)
        {
            DegradationCollisionAudioSettings settings = owner.Settings.CollisionAudio;
            // Final stages and unavailable objects are rejected by the interaction before this boundary.
            if (!settings.Enabled || collider == null || !progressed && !settings.WithoutDegradation
                || !float.IsFinite(speed) || speed < settings.MinimumSpeed || Time.time <= lastPlayed || Time.time - lastPlayed < settings.Cooldown)
                return;
            ObjectItem counterpart = collider.GetComponentInParent<ObjectItem>();
            ObjectDegradation peer = counterpart != null ? counterpart.GetComponent<ObjectDegradation>() : null;
            if (settings.FilterTargets && !Matches(owner, collider, peer, settings.Targets))
                return;
            // A plate pair produces one cue even when both bodies publish the same impact.
            lastPlayed = Time.time;
            if (peer != null && peer.Settings?.CollisionAudio is { Enabled: true })
                peer.CollisionAudio.lastPlayed = lastPlayed;
            StudioAudio.Play("sfx_dishclash", owner.transform);
        }

        /// <summary>Rearms collision sound when a pooled object explicitly resets its degradation.</summary>
        internal void Reset()
        {
            lastPlayed = float.NegativeInfinity;
        }

        #endregion
        #region Matching

        /// <summary>Accepts any enabled direct-object or dispenser-supply match.</summary>
        /// <param name="owner">Impacting object and its saved prefab asset ID.</param>
        /// <param name="collider">Counterpart geometry.</param>
        /// <param name="peer">Optional degradation interaction on the counterpart.</param>
        /// <param name="targets">Enabled alternatives.</param>
        /// <returns>True when at least one counterpart rule matches.</returns>
        private bool Matches(ObjectDegradation owner, Collider collider, ObjectDegradation peer, DegradationCollisionTargets targets)
        {
            string source = owner.PrefabId;
            // Asset IDs avoid Unity remapping a self-prefab reference to each separate clone.
            if ((targets & DegradationCollisionTargets.SamePrefab) != 0 && !string.IsNullOrEmpty(source) && source == peer?.PrefabId
                || (targets & DegradationCollisionTargets.SharedFlag) != 0 && Shares(owner.Identity, collider.GetComponentInParent<ObjectIdentity>()))
                return true;
            if ((targets & (DegradationCollisionTargets.DispenserPrefab | DegradationCollisionTargets.DispenserFlag)) == 0)
                return false;
            dispensers ??= new List<ObjectDispenser>(2);
            collider.GetComponentsInParent(false, dispensers);
            // Several supply cards may share a root. Inspect their current stored item or configured prefab.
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

        /// <summary>Tests current identity membership without allocating temporary flag collections.</summary>
        /// <param name="first">Impacting object's identity.</param>
        /// <param name="second">Counterpart or supplied-prefab identity.</param>
        /// <returns>True when both identities contain at least one common flag.</returns>
        private static bool Shares(ObjectIdentity first, ObjectIdentity second)
        {
            if (first == null || second == null)
                return false;
            // Identity changes from degradation or contact are respected at the collision boundary.
            foreach (ObjectFlag flag in first.ActiveFlags)
                if (second.Has(flag))
                    return true;
            return false;
        }

        #endregion
        #endregion
    }
}
