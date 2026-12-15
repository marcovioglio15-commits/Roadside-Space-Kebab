using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Sets where Up and Down move focus as menu controls appear or disappear.</summary>
    public static class MenuNavigationUtility
    {
        #region Methods
        #region Navigation
        /// <summary>Links the controls when a menu is built or Settings rows change visibility.</summary>
        /// <param name="controls">Controls in visual order.</param>
        /// <param name="wrap">Wrap the first and last reachable controls.</param>
        /// <param name="activeOnly">Skip currently inactive or disabled controls at runtime.</param>
        public static void Link(IReadOnlyList<Selectable> controls, bool wrap, bool activeOnly)
        {
            for (int index = 0; index < controls.Count; index++)
                if (controls[index] != null)
                    controls[index].navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnUp = Find(controls, index, -1, wrap, activeOnly),
                        selectOnDown = Find(controls, index, 1, wrap, activeOnly)
                    };
        }

        /// <summary>Looks up the next control in the requested direction.</summary>
        /// <param name="controls">Ordered selectable list.</param>
        /// <param name="origin">Starting control index.</param>
        /// <param name="direction">Minus one for Up, or one for Down.</param>
        /// <param name="wrap">Allow crossing either boundary.</param>
        /// <param name="activeOnly">Require active interactable controls.</param>
        /// <returns>Next eligible control, or null if none is reachable.</returns>
        private static Selectable Find(IReadOnlyList<Selectable> controls, int origin, int direction, bool wrap, bool activeOnly)
        {
            // Stop after one pass even if wrap is on and no control can take focus.
            int candidate = origin;
            for (int step = 0; step < controls.Count; step++)
            {
                candidate += direction;
                if (candidate < 0 || candidate >= controls.Count)
                {
                    if (!wrap)
                        return null;
                    candidate = (candidate + controls.Count) % controls.Count;
                }
                Selectable selectable = controls[candidate];
                if (selectable != null && (!activeOnly || selectable.isActiveAndEnabled && selectable.IsInteractable()))
                    return selectable;
            }
            return null;
        }
        #endregion
        #endregion
    }

    /// <summary>Stores the focus order for one Settings tab, including any shared buttons.</summary>
    [Serializable]
    public sealed class MenuTabNavigation
    {
        #region Fields
        [Tooltip("Existing controls in vertical order for this tab.")]
        public Selectable[] Controls = Array.Empty<Selectable>();
        #endregion
    }
}
