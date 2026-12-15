using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses the visitor's Walk, Idle, Talk, Pay and Death animation as the visit changes.</summary>
    internal sealed class SpawnFlowAnimatorRun : IDisposable
    {
        #region State

        private readonly SpawnFlowAnimatorSettings settings;
        private readonly Animator target;
        private readonly Transform root;
        private readonly ObjectContactModifier[] collectors;
        private readonly bool rootMotion;
        private readonly bool keepState;
        private readonly AnimatorCullingMode culling;
        private readonly SpawnFlowWalkPlayback playback;
        private readonly Dictionary<SpawnFlowAnimatorState, SpawnFlowTransformRun> transforms;
        private readonly HashSet<ObjectDialogue> speakers;
        private SpawnFlowTransformRun transformAnimation;
        private SpawnFlowAnimatorState activeRole;
        private SpawnFlowAnimatorState action;
        private int actionHash;
        private bool walking;
        private int[] initialStates;
        private int activeLayer = -1;
        private int activeHash;

        #endregion

        #region Properties

        /// <summary>True while a one-shot animation is holding departure.</summary>
        internal bool Busy => action != null;
        /// <summary>True once Death takes over the rest of the visit.</summary>
        internal bool Dying { get; private set; }

        #endregion

        #region Methods
        #region Lifecycle

        /// <summary>Binds the visitor's Animator or tracks and listens for payment and dialogue.</summary>
        /// <param name="settings">Animation roles from the visit step.</param>
        /// <param name="prefab">Visitor prefab that supplies the saved references.</param>
        /// <param name="instance">Inactive visitor that will play these roles.</param>
        internal SpawnFlowAnimatorRun(SpawnFlowAnimatorSettings settings, GameObject prefab, GameObject instance)
        {
            // Match prefab and instance components by order so duplicate names still work.
            this.settings = settings;
            root = instance.transform;
            if (settings.UsesAnimator)
            {
                int index = Array.IndexOf(prefab.GetComponentsInChildren<Animator>(true), settings.Target);
                Animator[] generated = instance.GetComponentsInChildren<Animator>(true);
                target = index >= 0 && index < generated.Length ? generated[index] : null;
            }
            // Find transform targets only when a role uses tracks.
            if (settings.UsesTransforms)
            {
                transforms = new Dictionary<SpawnFlowAnimatorState, SpawnFlowTransformRun>();
                Transform[] originalTransforms = prefab.GetComponentsInChildren<Transform>(true);
                Transform[] generatedTransforms = instance.GetComponentsInChildren<Transform>(true);
                foreach (SpawnFlowAnimatorState role in new[] { settings.Walk, settings.Idle, settings.Talk, settings.Pay, settings.Death })
                    if (role is { Mode: SpawnFlowAnimationMode.TransformKeyframes })
                        transforms.Add(role, new SpawnFlowTransformRun(role.Tracks, originalTransforms, generatedTransforms));
            }
            collectors = settings.Pay is { Selected: true }
                ? instance.GetComponentsInChildren<ObjectContactModifier>(true) : Array.Empty<ObjectContactModifier>();
            if (target != null)
            {
                rootMotion = target.applyRootMotion;
                keepState = target.keepAnimatorStateOnDisable;
                culling = target.cullingMode;
                // Day Flow moves the root. Keep the Animator running offscreen so actions can finish.
                target.applyRootMotion = false;
                target.keepAnimatorStateOnDisable = true;
                target.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (settings.SynchronizeWalk && settings.Walk is { ControllerSelected: true })
                    playback = new SpawnFlowWalkPlayback(target, root, prefab.transform, settings);
            }
            foreach (ObjectContactModifier collector in collectors)
                collector.PriceCollected += Pay;
            if (settings.Talk is { Selected: true })
            {
                speakers = new HashSet<ObjectDialogue>();
                DialogueHud.TalkingChanged += Talk;
            }
        }

        /// <summary>Unsubscribes from the visit and restores the Animator settings it changed.</summary>
        public void Dispose()
        {
            transformAnimation?.Restore();
            DialogueHud.TalkingChanged -= Talk;
            // Stop listening before the visitor's cleanup can release another payment.
            foreach (ObjectContactModifier collector in collectors)
                if (collector != null)
                    collector.PriceCollected -= Pay;
            if (target == null)
                return;
            playback?.Restore();
            target.applyRootMotion = rootMotion;
            target.keepAnimatorStateOnDisable = keepState;
            target.cullingMode = culling;
        }

        #endregion
        #region Playback

        /// <summary>Chooses Talk, Walk or Idle while no one-shot role owns playback.</summary>
        /// <param name="moving">True while the visitor is moving along its path.</param>
        internal void Move(bool moving)
        {
            // If that role is empty, hand the layer back to its starting state.
            walking = moving;
            if (!Busy && !Dying && !Play(speakers is { Count: > 0 } ? settings.Talk : walking ? settings.Walk : settings.Idle))
                RestoreLayer();
        }

        /// <summary>Updates Talk when one of this visitor's dialogues starts or stops speaking.</summary>
        /// <param name="source">Dialogue driving the HUD.</param>
        /// <param name="talking">True if the dialogue requests Talk.</param>
        private void Talk(ObjectDialogue source, bool talking)
        {
            // Only dialogues under the current visitor can change its animation.
            if (source == null || !source.transform.IsChildOf(root))
                return;
            if (talking)
                speakers.Add(source);
            else
                speakers.Remove(source);
            Move(walking);
        }

        /// <summary>Matches Walk to path speed and switches to Idle while the visitor is stopped.</summary>
        /// <param name="speed">World metres per game second measured along the path.</param>
        internal void Travel(float speed)
        {
            // Change the movement role only when the visitor starts or stops moving.
            playback?.Apply(speed);
            bool moving = speed > 0.001f;
            if (walking != moving)
                Move(moving);
        }

        /// <summary>Steps active tracks and clears the departure hold when Pay or Death finishes.</summary>
        /// <param name="delta">Seconds of game time since the last update.</param>
        internal void Tick(float delta)
        {
            transformAnimation?.Tick(delta);
            if (!Busy)
                return;
            if (action.Mode == SpawnFlowAnimationMode.TransformKeyframes)
            {
                if (transformAnimation is { Finished: false })
                    return;
                CompleteAction();
                return;
            }
            if (target == null || !target.isActiveAndEnabled || action.Layer < 0 || action.Layer >= target.layerCount)
            {
                CompleteAction();
                return;
            }
            AnimatorStateInfo state = target.GetCurrentAnimatorStateInfo(action.Layer);
            // Look at the next state too while the Animator blends into the action.
            if (state.fullPathHash != actionHash && target.IsInTransition(action.Layer))
                state = target.GetNextAnimatorStateInfo(action.Layer);
            if (state.fullPathHash == actionHash && state.normalizedTime < 1f)
                return;
            CompleteAction();
        }

        /// <summary>Takes off the previous track pose before the path moves the visitor.</summary>
        internal void RestoreTransforms()
        {
            transformAnimation?.Restore();
        }

        /// <summary>Adds the current track pose after the Animator has finished writing.</summary>
        internal void ApplyTransforms()
        {
            transformAnimation?.Apply();
        }

        /// <summary>Lets departure continue and returns to normal playback after Pay.</summary>
        private void CompleteAction()
        {
            // Death keeps its final pose until the visitor is removed.
            action = null;
            if (!Dying)
                Move(walking);
        }

        /// <summary>Starts Death when this visitor actually launches with Self Eject.</summary>
        /// <param name="source">Interaction that published the signal.</param>
        /// <param name="moment">Signal type, which must be Started for Death.</param>
        internal void Observe(ObjectInteraction source, InteractionMoment moment)
        {
            // Accept only this visitor's self-launch impulse. Death can interrupt Pay.
            if (Dying || moment != InteractionMoment.Started || source is not ObjectEject eject
                || !source.transform.IsChildOf(root) || eject.Settings is not { SelfEject: true, Behavior: EjectBehavior.Impulse }
                || settings.Death is not { Selected: true })
                return;
            Dying = StartAction(settings.Death, true);
        }

        /// <summary>Starts Pay when one of this visitor's collectors releases a payment.</summary>
        private void Pay()
        {
            if (!Dying)
                StartAction(settings.Pay, false);
        }

        /// <summary>Starts and tracks a one-shot if its animation can play.</summary>
        /// <param name="state">Pay or Death animation to start.</param>
        /// <param name="immediate">True when Death must start without a blend.</param>
        /// <returns>True if the new animation now holds departure.</returns>
        private bool StartAction(SpawnFlowAnimatorState state, bool immediate)
        {
            if (state is not { Selected: true } || !Play(state, true, immediate))
                return false;
            action = state;
            actionHash = state.Mode == SpawnFlowAnimationMode.Animator ? Animator.StringToHash(state.Path) : 0;
            return true;
        }

        /// <summary>Plays the selected role from its tracks or Animator state.</summary>
        /// <param name="state">Role to play, if configured.</param>
        /// <param name="restart">True to restart an action even if its role is already playing.</param>
        /// <param name="immediate">True to switch without a blend.</param>
        /// <returns>True if the visitor can play the role.</returns>
        private bool Play(SpawnFlowAnimatorState state, bool restart = false, bool immediate = false)
        {
            // Keep a loop that is already playing. Remove its offsets before switching roles.
            if (!restart && activeRole == state && state is { Selected: true })
                return true;
            transformAnimation?.Restore();
            transformAnimation = null;
            activeRole = null;
            if (state is not { Selected: true })
                return false;
            if (state.Mode == SpawnFlowAnimationMode.TransformKeyframes)
            {
                RestoreLayer();
                if (transforms == null || !transforms.TryGetValue(state, out transformAnimation))
                    return false;
                transformAnimation.Begin(state == settings.Walk || state == settings.Idle || state == settings.Talk);
                activeRole = state;
                return true;
            }
            if (!PlayController(state, restart, immediate))
                return false;
            activeRole = state;
            return true;
        }

        /// <summary>Plays a state on the visitor's Animator layer.</summary>
        /// <param name="state">Saved state, clip and layer.</param>
        /// <param name="restart">True to restart a state that is already playing.</param>
        /// <param name="immediate">True to play without blending.</param>
        /// <returns>True if the Animator has the state and can play it.</returns>
        private bool PlayController(SpawnFlowAnimatorState state, bool restart, bool immediate)
        {
            if (state?.Clip == null || target == null || !target.isActiveAndEnabled)
                return false;
            CaptureLayers();
            int hash = Animator.StringToHash(state.Path);
            if (!restart && activeLayer == state.Layer && activeHash == hash)
                return true;
            // A missing state cannot claim a departure hold.
            if (state.Layer < 0 || state.Layer >= target.layerCount || !target.HasState(state.Layer, hash))
            {
                Debug.LogWarning("Day Flow animation state is missing: " + state.Path, target);
                return false;
            }
            if (activeLayer != state.Layer)
                RestoreLayer();
            activeLayer = state.Layer;
            activeHash = hash;
            if (immediate || settings.BlendDuration <= 0f)
                target.Play(hash, state.Layer, 0f);
            else
                target.CrossFadeInFixedTime(hash, settings.BlendDuration, state.Layer, 0f);
            target.Update(0f);
            return true;
        }

        /// <summary>Saves each layer's starting state before Day Flow replaces it.</summary>
        private void CaptureLayers()
        {
            if (initialStates != null)
                return;
            target.Update(0f);
            initialStates = new int[target.layerCount];
            for (int layer = 0; layer < initialStates.Length; layer++)
                initialStates[layer] = target.GetCurrentAnimatorStateInfo(layer).fullPathHash;
        }

        /// <summary>Restores the last layer's starting state when a role releases it.</summary>
        private void RestoreLayer()
        {
            if (activeLayer < 0 || target == null || !target.isActiveAndEnabled)
                return;
            if (activeLayer < target.layerCount && activeLayer < initialStates.Length)
            {
                target.Play(initialStates[activeLayer], activeLayer, 0f);
                target.Update(0f);
            }
            activeLayer = -1;
            activeHash = 0;
        }

        #endregion
        #endregion
    }
}
