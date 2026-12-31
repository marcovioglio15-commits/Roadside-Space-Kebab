using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lets an empty-handed player finish a ready recipe through the pickup controls.</summary>
    internal sealed class AssemblyPickup
    {
        #region State

        internal static readonly List<AssemblyPickup> Registered = new List<AssemblyPickup>();
        internal readonly ObjectAssemblyProduct Owner;
        internal readonly ObjectGrab Grab;
        private Collider[] colliders;
        internal bool Confirmed;

        #endregion
        #region Properties

        /// <summary>Action that starts this product's finalization hold.</summary>
        internal InputActionReference Action => Owner.Settings.Charge.Action;
        /// <summary>Product and ingredient proxy colliders used to aim at the stack.</summary>
        internal Collider[] Colliders => colliders;
        /// <summary>Product colliders present before ingredient proxies are added.</summary>
        internal Collider[] RootColliders { get; }
        /// <summary>Whether the ready recipe can still be finalized.</summary>
        internal bool Waiting => Owner != null && Owner.RecipeReady && !Owner.IsFinalized && Owner.Item != null && !Owner.Item.IsReserved
            && Owner.Available(InteractionChannels.Assembly);

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Remembers the product and its Grab, if present, for pickup after finalization.</summary>
        /// <param name="owner">Product whose existing interactions will be unlocked.</param>
        internal AssemblyPickup(ObjectAssemblyProduct owner)
        {
            Owner = owner;
            Grab = owner.GetComponent<ObjectGrab>();
            RootColliders = owner.GetComponentsInChildren<Collider>(true);
        }

        /// <summary>Clears the previous Play session's list of products.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Registered.Clear();
        }

        /// <summary>Includes this product in the next shared input binding pass.</summary>
        internal void Register()
        {
            if (!Registered.Contains(this))
                Registered.Add(this);
            SingleInteractionRegistry.Invalidate();
        }

        /// <summary>Withdraws bindings when a product is suspended, pooled or destroyed.</summary>
        internal void Unregister()
        {
            Registered.Remove(this);
            SingleInteractionRegistry.Invalidate();
        }

        /// <summary>Refreshes the aim colliders when the composition changes.</summary>
        internal void RefreshGeometry()
        {
            colliders = Owner.GetComponentsInChildren<Collider>(true);
        }

        #endregion
        #region Pickup

        /// <summary>Checks the recipe's finalization target while the player's hands are empty.</summary>
        /// <param name="observer">Player and camera providing empty-hand targeting.</param>
        /// <param name="targeting">Shared reach and obstruction checks.</param>
        /// <param name="score">Receives the candidate distance for normal pickup arbitration.</param>
        /// <returns>True when a pending finalization is reachable.</returns>
        internal bool Eligible(HoverObserver observer, InteractionTargeting targeting, out float score)
        {
            score = float.PositiveInfinity;
            if (!Waiting || observer.HeldObject != null)
                return false;
            TransferTargetSettings target = Owner.Settings.Charge.Target;
            return Aim(observer, targeting, Owner.transform, colliders, Owner.transform.TransformPoint(target.Offset), target, out score);
        }

        /// <summary>Applies the same aim and reach checks for finalizing and dismantling a stack.</summary>
        /// <param name="observer">Player and camera supplying the aim.</param>
        /// <param name="targeting">Shared reach and obstruction checks.</param>
        /// <param name="root">Product or station hierarchy.</param>
        /// <param name="surfaces">Colliders that can be aimed at.</param>
        /// <param name="anchor">World-space aim fallback.</param>
        /// <param name="target">Configured completion target.</param>
        /// <param name="score">Receives the candidate distance.</param>
        /// <param name="extra">Preview colliders outside the station hierarchy.</param>
        /// <returns>True when the aim can reach the composition.</returns>
        internal static bool Aim(HoverObserver observer, InteractionTargeting targeting, Transform root, IReadOnlyList<Collider> surfaces,
            Vector3 anchor, TransferTargetSettings target, out float score, ISet<Collider> extra = null)
        {
            return targeting.Eligible(observer, root, surfaces, anchor,
                target.Distance, target.Mode, target.Mode == HoverTargetMode.Cursor ? float.PositiveInfinity : target.CenterRadius,
                target.ObstacleMask, target.SolidHitOnly, out score, extra: extra);
        }

        /// <summary>Finalizes the recipe, signals completion and tries Grab if the hold can also pick it up.</summary>
        /// <param name="observer">Observer whose carry slot must still be empty.</param>
        /// <param name="carried">Receives the grabbed product when carrying is supported and available.</param>
        /// <param name="allowGrab">Whether the same press can also pick up the product.</param>
        /// <returns>True when this press finalized the product.</returns>
        internal bool Execute(HoverObserver observer, out ObjectGrab carried, bool allowGrab = true)
        {
            carried = null;
            if (!Waiting || observer.HeldObject != null)
                return false;
            Owner.ConfirmPickup();
            Owner.PublishPending();
            // Let Grab check availability again. A completion listener may have removed or moved the product.
            if (allowGrab && Grab != null && Grab.Begin(observer))
                carried = Grab;
            return true;
        }

        #endregion
        #endregion
    }
}
