using UnityEngine;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Lets Play and the day flow read the same fade times from a flow asset.</summary>
    public abstract class MenuTransitionProfile : ScriptableObject
    {
        #region Properties

        /// <summary>Real seconds to cover the outgoing scene.</summary>
        public abstract float FadeOutSeconds { get; }
        /// <summary>Real seconds to stay at black after loading or resetting the scene.</summary>
        public abstract float BlackSeconds { get; }
        /// <summary>Real seconds to reveal the scene.</summary>
        public abstract float FadeInSeconds { get; }

        #endregion
    }
}
