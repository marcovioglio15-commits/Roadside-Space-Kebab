using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity
{
    /// <summary>Combines an item's saved flags with changes from inventory and contact rules.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Studio Identity/Object Identity")]
    public sealed class ObjectIdentity : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Object Identity")]
        [Tooltip("Flags this object starts with in Play. Assign all categories that apply.")]
        [SerializeField]
        private ObjectFlag[] flags = Array.Empty<ObjectFlag>();

        #endregion

        #region State

        private readonly HashSet<ObjectFlag> current = new HashSet<ObjectFlag>();
        private readonly HashSet<ObjectFlag> effective = new HashSet<ObjectFlag>();
        private readonly List<ObjectFlagState> states = new List<ObjectFlagState>();
        private int changeDepth;
        private bool changed;
        private readonly List<(UnityEngine.Object Owner, ObjectFlag Flag, ObjectFlagOperation Operation)> temporary
            = new List<(UnityEngine.Object, ObjectFlag, ObjectFlagOperation)>();
        private int initializationSession = -1;
        private static int session;

        #endregion

        #region Properties

        /// <summary>Lets listeners check their filters again when the item's flags are rebuilt.</summary>
        public static event Action<ObjectIdentity> Changed;

#if UNITY_EDITOR
        /// <summary>Asks the editor to validate the flag references once assets are ready.</summary>
        public static event Action<ObjectIdentity> ValidationRequested;
#endif

        /// <summary>Saved flags read by the editors and used to start a new Play session.</summary>
        public IReadOnlyList<ObjectFlag> AuthoredFlags => flags;
        /// <summary>Current flags, including temporary changes. Delivery receipts capture this set.</summary>
        public IReadOnlyCollection<ObjectFlag> ActiveFlags
        {
            get
            {
                // Inactive objects can be checked during staging before OnEnable.
                Initialize();
                return temporary.Count > 0 || states.Count > 0 ? effective : current;
            }
        }

        #endregion

        #region Methods

        #region Lifecycle

#if UNITY_EDITOR
        /// <summary>Asks the editor to validate the saved flag selection.</summary>
        private void OnValidate()
        {
            // Defer validation because OnValidate can run during asset loading.
            ValidationRequested?.Invoke(this);
        }
#endif

        /// <summary>Adds the item to active lookup and keeps changes made in this Play session.</summary>
        private void OnEnable()
        {
            Initialize();
            ObjectIdentityRegistry.Register(this);
        }

        /// <summary>Removes the item from active lookup and drops its temporary contact operations.</summary>
        private void OnDisable()
        {
            // Keep the base changes and state layers through pooling and storage.
            ObjectIdentityRegistry.Unregister(this);
            temporary.Clear();
            RefreshTemporary();
        }

        /// <summary>Starts a new flag session and clears old listeners before scene callbacks run.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            // Each object resets when first needed, including inactive scene objects.
            session++;
            Changed = null;
        }

        /// <summary>Starts this item's flags from the saved list once per Play session.</summary>
        private void Initialize()
        {
            if (initializationSession == session)
                return;
            initializationSession = session;
            current.Clear();
            temporary.Clear();
            states.Clear();
            changeDepth = 0;
            changed = false;
            effective.Clear();
            if (flags != null)
                foreach (ObjectFlag flag in flags)
                    if (flag != null)
                        current.Add(flag);
        }

        #endregion

        #region Matching

        /// <summary>Checks for a flag by asset reference.</summary>
        /// <param name="flag">Required flag asset.</param>
        /// <returns>True when this identity contains the requested flag.</returns>
        public bool Has(ObjectFlag flag)
        {
            // Editor tools check the saved flags. In Play, use the current flags after overrides.
            if (flag == null)
                return false;
            if (!Application.isPlaying)
                return flags != null && Array.IndexOf(flags, flag) >= 0;
            Initialize();
            return temporary.Count > 0 || states.Count > 0 ? effective.Contains(flag) : current.Contains(flag);
        }

        /// <summary>Checks a combination of flags using the requested any/all rule.</summary>
        /// <param name="required">Selected required flags.</param>
        /// <param name="match">Whether one or all flags must match.</param>
        /// <returns>True when a nonempty selection satisfies the requested match mode.</returns>
        public bool Matches(IReadOnlyList<ObjectFlag> required, ObjectFlagMatch match = ObjectFlagMatch.Any)
        {
            if (required == null || required.Count == 0)
                return false;
            foreach (ObjectFlag flag in required)
                if (Has(flag) != (match == ObjectFlagMatch.All))
                    return match == ObjectFlagMatch.Any;
            return match == ObjectFlagMatch.All;
        }

        /// <summary>Looks for the nearest parent identity that has the required flag.</summary>
        /// <param name="branch">Collider or camera branch being examined.</param>
        /// <param name="flag">Required stable flag.</param>
        /// <returns>The nearest matching identity, or null.</returns>
        public static ObjectIdentity FindInParents(Transform branch, ObjectFlag flag)
        {
            // Collider and camera children can use flags set on their parent.
            while (branch != null)
            {
                if (branch.TryGetComponent(out ObjectIdentity identity) && identity.Has(flag))
                    return identity;
                branch = branch.parent;
            }
            return null;
        }

        #endregion

        #region Changes

        /// <summary>Changes the base flag set for the current Play session.</summary>
        /// <param name="flag">Flag to use. Clear can pass null.</param>
        /// <param name="operation">Change to make to the base flags.</param>
        /// <returns>True when the operation is valid and was applied.</returns>
        public bool Change(ObjectFlag flag, ObjectFlagOperation operation)
        {
            if (!Application.isPlaying || !ObjectFlagRules.IsValidOperation(operation) || operation != ObjectFlagOperation.Clear && flag == null)
                return false;
            Initialize();
            Apply(current, flag, operation);
            RefreshTemporary();
            return true;
        }

        /// <summary>Adds or updates the flag change a contact owner wants while its effect is active.</summary>
        /// <param name="owner">Interaction responsible for removing this change.</param>
        /// <param name="flag">Flag to use. Clear can pass null.</param>
        /// <param name="operation">Temporary membership operation.</param>
        /// <returns>True when the operation was accepted.</returns>
        public bool SetTemporary(UnityEngine.Object owner, ObjectFlag flag, ObjectFlagOperation operation)
        {
            // Keep the original order when an active contact updates its operation.
            if (!Application.isPlaying || owner == null || !ObjectFlagRules.IsValidOperation(operation)
                || operation != ObjectFlagOperation.Clear && flag == null)
                return false;
            Initialize();
            for (int index = 0; index < temporary.Count; index++)
                if (temporary[index].Owner == owner)
                {
                    temporary[index] = (owner, flag, operation);
                    RefreshTemporary();
                    return true;
                }
            temporary.Add((owner, flag, operation));
            RefreshTemporary();
            return true;
        }

        /// <summary>Removes this contact owner's change and reapplies the flags from the remaining owners.</summary>
        /// <param name="owner">Interaction ending its contact or being disabled.</param>
        public void RemoveTemporary(UnityEngine.Object owner)
        {
            Initialize();
            bool removed = false;
            for (int index = temporary.Count - 1; index >= 0; index--)
                if (temporary[index].Owner == owner)
                {
                    temporary.RemoveAt(index);
                    removed = true;
                }
            if (removed)
                RefreshTemporary();
        }

        /// <summary>Groups edits so listeners see the final flags after a transfer or inventory update.</summary>
        /// <returns>Scope to dispose after the last edit in the group.</returns>
        public ObjectIdentityChangeScope GroupChanges()
        {
            Initialize();
            return new ObjectIdentityChangeScope(this);
        }

        /// <summary>Delays change events while another flag edit group is open.</summary>
        internal void BeginChangeScope()
        {
            changeDepth++;
        }

        /// <summary>Reports a change once the outermost group closes and an edit has been recorded.</summary>
        internal void EndChangeScope()
        {
            changeDepth--;
            if (changeDepth == 0 && changed)
            {
                changed = false;
                Changed?.Invoke(this);
            }
        }

        /// <summary>Updates a state layer such as an inventory fill tier. Contact changes apply after it.</summary>
        /// <param name="owner">Component responsible for removing this state.</param>
        /// <param name="replace">Whether underlying membership is replaced.</param>
        /// <param name="add">Validated flags included by this state.</param>
        /// <param name="remove">Validated flags excluded by this state.</param>
        /// <param name="priority">Order of this layer. Higher values apply later.</param>
        public void SetState(UnityEngine.Object owner, bool replace, ObjectFlag[] add, ObjectFlag[] remove, int priority)
        {
            Initialize();
            RemoveState(owner, false);
            ObjectFlagState state = new ObjectFlagState(owner, replace, add, remove, priority);
            int index = 0;
            while (index < states.Count && states[index].Priority <= priority)
                index++;
            states.Insert(index, state);
            RefreshTemporary();
        }

        /// <summary>Removes a state layer when its owner changes tiers or stops applying it.</summary>
        /// <param name="owner">Component that supplied the layer.</param>
        /// <param name="notify">Whether to recompute membership immediately.</param>
        public void RemoveState(UnityEngine.Object owner, bool notify = true)
        {
            Initialize();
            for (int index = states.Count - 1; index >= 0; index--)
                if (states[index].Owner == owner)
                    states.RemoveAt(index);
            if (notify)
                RefreshTemporary();
        }

        /// <summary>Builds the final flags from the base set, ordered state layers and then contact changes.</summary>
        private void RefreshTemporary()
        {
            effective.Clear();
            if (temporary.Count > 0 || states.Count > 0)
            {
                effective.UnionWith(current);
                foreach (ObjectFlagState state in states)
                {
                    if (state.Owner == null)
                        continue;
                    if (state.Replace)
                        effective.Clear();
                    effective.ExceptWith(state.Remove);
                    effective.UnionWith(state.Add);
                }
                // Contact operations run last so they can override an inventory state while touching.
                foreach ((UnityEngine.Object Owner, ObjectFlag Flag, ObjectFlagOperation Operation) entry in temporary)
                    if (entry.Owner != null)
                        Apply(effective, entry.Flag, entry.Operation);
            }
            if (changeDepth > 0)
                changed = true;
            else
                Changed?.Invoke(this);
        }

        /// <summary>Runs the same flag operation for base changes and contact overrides.</summary>
        /// <param name="membership">Flag set to update.</param>
        /// <param name="flag">Selected flag.</param>
        /// <param name="operation">Validated operation.</param>
        private static void Apply(HashSet<ObjectFlag> membership, ObjectFlag flag, ObjectFlagOperation operation)
        {
            switch (operation)
            {
                case ObjectFlagOperation.Replace:
                    membership.Clear();
                    membership.Add(flag);
                    break;
                case ObjectFlagOperation.Add:
                    membership.Add(flag);
                    break;
                case ObjectFlagOperation.Remove:
                    membership.Remove(flag);
                    break;
                case ObjectFlagOperation.Toggle:
                    if (!membership.Remove(flag))
                        membership.Add(flag);
                    break;
                case ObjectFlagOperation.Clear:
                    membership.Clear();
                    break;
            }
        }

        #endregion

        #endregion
    }
}
