using System;

namespace CatOnASkateboard.StudioIdentity
{
    /// <summary>Stores a flag layer such as the one supplied by an inventory fill state.</summary>
    internal readonly struct ObjectFlagState
    {
        #region State

        internal readonly UnityEngine.Object Owner;
        internal readonly bool Replace;
        internal readonly ObjectFlag[] Add;
        internal readonly ObjectFlag[] Remove;
        internal readonly int Priority;

        #endregion

        #region Methods

        #region Construction

        /// <summary>Keeps the validated flag arrays and the position of this layer in the stack.</summary>
        /// <param name="owner">Component that applies and removes this layer.</param>
        /// <param name="replace">True to clear earlier flags before applying this layer.</param>
        /// <param name="add">Flags included by this layer.</param>
        /// <param name="remove">Flags removed by this layer.</param>
        /// <param name="priority">Order among state layers. Higher values apply later.</param>
        internal ObjectFlagState(UnityEngine.Object owner, bool replace, ObjectFlag[] add, ObjectFlag[] remove, int priority)
        {
            Owner = owner;
            Replace = replace;
            Add = add ?? Array.Empty<ObjectFlag>();
            Remove = remove ?? Array.Empty<ObjectFlag>();
            Priority = priority;
        }

        #endregion

        #endregion
    }

    /// <summary>Delays the flag change event until a group of edits is done.</summary>
    public readonly struct ObjectIdentityChangeScope : IDisposable
    {
        #region State

        private readonly ObjectIdentity identity;

        #endregion

        #region Methods

        #region Ownership

        /// <summary>Starts an edit group that can also sit inside another group.</summary>
        /// <param name="identity">Identity receiving the grouped changes.</param>
        internal ObjectIdentityChangeScope(ObjectIdentity identity)
        {
            this.identity = identity;
            identity.BeginChangeScope();
        }

        /// <summary>Ends this group and lets the outermost group report the final flags.</summary>
        public void Dispose()
        {
            identity.EndChangeScope();
        }

        #endregion

        #endregion
    }
}
