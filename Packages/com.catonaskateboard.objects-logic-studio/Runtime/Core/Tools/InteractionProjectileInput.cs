using System;
using System.Collections.Generic;
using CatOnASkateboard.PlayerStudio;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lets a tool hit act as one press for the interaction on the hit target.</summary>
    internal static class InteractionProjectileInput
    {
        #region State

        private static readonly Queue<Pulse> pending = new Queue<Pulse>(32);
        private static readonly HashSet<Transform> targets = new HashSet<Transform>();
        private static Pulse current;
        private static bool active;
        private static int serial;
        private static int sequence;
        private static int impactSequence;
        private static int confirmedImpact;

        #endregion

        #region Properties

        /// <summary>Whether the observer is handling a tool contact instead of normal input.</summary>
        internal static bool Active => active;
        /// <summary>Whether the current request came directly from the cursor.</summary>
        internal static bool CursorUse => active && current.Hit.IsCursorUse && !current.IsArea;
        /// <summary>Whether the captured shot bypasses the target interaction's reach limit.</summary>
        internal static bool IgnoreRange => active && current.Hit.IgnoreInteractionRange;
        /// <summary>Whether a sweep or blast establishes contact independently of camera aim.</summary>
        internal static bool PhysicalImpact => active && (!current.Hit.IsCursorUse || current.IsArea);
        /// <summary>Whether this pulse came from a nearby collider in the impact area.</summary>
        internal static bool AreaContact => active && current.IsArea;
        /// <summary>Captured collider for the current target.</summary>
        internal static Collider TargetCollider => current.Collider;
        /// <summary>Point on the current target used for range and visibility checks.</summary>
        internal static Vector3 TargetPoint => current.Point;
        /// <summary>Request number used to consume this hit once per action.</summary>
        internal static int Serial => serial;
        /// <summary>Shared impact identity for all output bursts created by the same shot.</summary>
        internal static int Impact => active ? current.Impact : 0;
        /// <summary>Use Tool action ID saved at launch.</summary>
        internal static Guid ActionId => current.Hit.ActionId;
        /// <summary>Tool captured when the active projectile was fired.</summary>
        internal static PlayerTool Tool => current.Hit.Tool;
        /// <summary>Incoming velocity during this hit, or zero in normal input.</summary>
        internal static Vector3 Velocity => active ? current.Hit.Velocity : Vector3.zero;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Resets old contacts and reconnects the observer after Player Studio resets its events.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            pending.Clear();
            targets.Clear();
            active = false;
            serial = sequence = 0;
            impactSequence = confirmedImpact = 0;
            PlayerTools.ImpactContacts -= Enqueue;
            PlayerTools.ImpactContacts += Enqueue;
            PlayerTools.CarriedTargetShapes -= HoverObserver.CarriedTargetShapes;
            PlayerTools.CarriedTargetShapes += HoverObserver.CarriedTargetShapes;
        }

        /// <summary>Queues the direct hit and one request per nearby item.</summary>
        /// <param name="hit">Captured weapon and primary contact.</param>
        /// <param name="area">Nearby contacts in order of distance from the impact.</param>
        private static void Enqueue(PlayerToolHit hit, IReadOnlyList<PlayerToolAreaContact> area)
        {
            // A hit needs a player, tool and action ID to enter the input pass.
            if (!hit.TriggersInteractions || hit.Shooter == null || hit.Tool == null || hit.ActionId == Guid.Empty)
                return;
            int impact = ++impactSequence;
            Collider primary = hit.Contact.collider;
            Transform root = area != null && area.Count > 0 ? TargetRoot(primary) : null;
            if (primary != null)
                pending.Enqueue(new Pulse(hit, primary, hit.Contact.point, root, impact, false));
            if (area == null || area.Count == 0)
                return;
            // Several colliders on one item share an area request. The direct hit counts for its item too.
            if (root != null)
                targets.Add(root);
            foreach (PlayerToolAreaContact contact in area)
                if (TargetRoot(contact.Collider) is Transform target && targets.Add(target))
                    pending.Enqueue(new Pulse(hit, contact.Collider, contact.Point, target, impact, true));
            targets.Clear();
        }

        /// <summary>Finds the item or interaction root used to group area colliders.</summary>
        /// <param name="collider">Shape reached by the impact.</param>
        /// <returns>Nearest item or standalone interaction root.</returns>
        private static Transform TargetRoot(Collider collider)
        {
            if (collider == null)
                return null;
            return collider.GetComponentInParent<ObjectItem>() is ObjectItem item ? item.transform
                : collider.GetComponentInParent<ObjectInteraction>()?.transform;
        }

        /// <summary>Returns the next valid contact belonging to this observer's player.</summary>
        /// <param name="observer">Sole active scene observer.</param>
        /// <param name="hit">Receives the next matching shot.</param>
        /// <returns>True when a live collider and the correct shooter still exist.</returns>
        internal static bool TryTake(HoverObserver observer, out Pulse hit)
        {
            // Skip a hit if its shooter or original collider is gone.
            while (pending.Count > 0)
            {
                hit = pending.Dequeue();
                if (Time.timeScale > 0f && hit.Hit.Shooter == HoverObserver.ActiveTools && hit.Hit.Shooter != null
                    && hit.Hit.Shooter.IsReady && hit.Hit.Shooter.isActiveAndEnabled && hit.Collider != null
                    && hit.Collider.enabled && hit.Collider.gameObject.activeInHierarchy && hit.Hit.Shooter.transform.IsChildOf(observer.Player))
                    return true;
            }
            hit = default;
            return false;
        }

        #endregion

        #region Eligibility

        /// <summary>Checks whether the action matches the ID saved for this hit.</summary>
        /// <param name="action">Interaction action being evaluated.</param>
        /// <returns>True only for the currently dispatched projectile action.</returns>
        internal static bool Matches(InputAction action)
        {
            return active && action != null && action.id == ActionId;
        }

        /// <summary>Reserves an impact weapon's Use Tool action for contact dispatch.</summary>
        /// <param name="action">Interaction action from the player's private input asset.</param>
        /// <returns>True when a physical button press must wait for a real bullet impact.</returns>
        internal static bool Blocks(InputAction action)
        {
            // Compare action IDs so a different action can still use the same physical button.
            PlayerTools tools = HoverObserver.ActiveTools;
            return !active && action != null && tools != null
                && (tools.AdditionalWeaponActionId == action.id
                    || tools.ActiveTool is { UsesImpactInteractions: true } && tools.UseActionId == action.id);
        }

        /// <summary>Checks that the current hit lies within the requested hierarchy.</summary>
        /// <param name="root">Interaction or target hierarchy being evaluated.</param>
        /// <returns>True during normal input, or when this hierarchy contains the struck collider.</returns>
        internal static bool Allows(Transform root)
        {
            return !active || root != null && current.Collider != null && current.Collider.transform.IsChildOf(root)
                && (current.Root == null || root.IsChildOf(current.Root));
        }

        /// <summary>Checks the interaction's tool requirement and the hit hierarchy.</summary>
        /// <param name="feature">Interaction being considered for this pulse.</param>
        /// <returns>True if the tool is allowed and the current hit, if any, belongs to the interaction.</returns>
        internal static bool Allows(ObjectInteraction feature)
        {
            return feature != null && feature.RequestToolAllowed && Allows(feature.transform);
        }

        /// <summary>Plays cursor impact feedback once after a matching interaction succeeds.</summary>
        /// <param name="feature">Interaction accepting the currently dispatched pointer contact.</param>
        internal static void Confirm(ObjectInteraction feature)
        {
            // Confirm before callbacks can replace or disable the collider.
            if (!active || !current.Hit.IsCursorUse || confirmedImpact == current.Impact || !Allows(feature.transform) || current.Hit.Shooter == null)
                return;
            confirmedImpact = current.Impact;
            current.Hit.Shooter.ConfirmCursorHit(current.Hit);
        }

        #endregion

        #endregion

        #region Scope

        /// <summary>Stores one target and the shot details used to dispatch its request.</summary>
        internal readonly struct Pulse
        {
            internal readonly PlayerToolHit Hit;
            internal readonly Collider Collider;
            internal readonly Vector3 Point;
            internal readonly Transform Root;
            internal readonly int Impact;
            internal readonly bool IsArea;

            #region Methods

            /// <summary>Captures one interaction request from a direct hit or its surrounding area.</summary>
            /// <param name="hit">Original confirmed shot.</param>
            /// <param name="collider">Collider belonging to this request.</param>
            /// <param name="point">World point on that collider.</param>
            /// <param name="root">Logical owner when the shot has several targets.</param>
            /// <param name="impact">Shared ID for this shot's impact feedback.</param>
            /// <param name="area">Whether the request came from the surrounding area.</param>
            internal Pulse(PlayerToolHit hit, Collider collider, Vector3 point, Transform root, int impact, bool area)
            {
                Hit = hit;
                Collider = collider;
                Point = point;
                Root = root;
                Impact = impact;
                IsArea = area;
            }

            #endregion
        }

        /// <summary>Restores the previous routing context after one contact, including nested interaction callbacks.</summary>
        internal readonly struct Scope : IDisposable
        {
            #region State

            private readonly Pulse previous;
            private readonly bool wasActive;
            private readonly int previousSerial;

            #endregion

            #region Methods

            /// <summary>Sets the current hit and assigns it a request number for this scope.</summary>
            /// <param name="hit">Physical contact currently being dispatched.</param>
            internal Scope(Pulse hit)
            {
                previous = current;
                wasActive = active;
                previousSerial = serial;
                current = hit;
                active = true;
                serial = ++sequence;
            }

            /// <summary>Restores the previous input context when this hit ends.</summary>
            public void Dispose()
            {
                current = previous;
                active = wasActive;
                serial = previousSerial;
            }

            #endregion
        }

        #endregion
    }
}
