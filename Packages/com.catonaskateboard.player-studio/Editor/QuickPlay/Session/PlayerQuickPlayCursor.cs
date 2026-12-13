using System;
using System.Linq.Expressions;
using System.Reflection;
using UnityEditor;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Lets the Quick Play view request cursor lock from the Unity Editor.</summary>
    [InitializeOnLoad]
    internal static class PlayerQuickPlayCursor
    {
        #region State

        private static readonly Action<bool> setAllowLock = FindPermission();

        #endregion

        #region Methods

        #region Permission

        /// <summary>Looks up Unity's internal Editor cursor lock method once.</summary>
        /// <returns>A cached delegate, or null if the Editor lacks the expected API.</returns>
        private static Action<bool> FindPermission()
        {
            // The embedded test view needs the cursor permission Unity gives the Game view.
            Type reasons = typeof(Unsupported).GetNestedType("DisallowCursorLockReasons", BindingFlags.NonPublic);
            if (reasons == null || !Enum.IsDefined(reasons, "Other"))
                return null;
            MethodInfo method = typeof(Unsupported).GetMethod("SetAllowCursorLock", BindingFlags.Static | BindingFlags.NonPublic,
                null, new[] { typeof(bool), reasons }, null);
            if (method == null)
                return null;
            ParameterExpression allowed = Expression.Parameter(typeof(bool), "allowed");
            // Use the Other reason so Unity's focus, pause and dialog restrictions still apply.
            return Expression.Lambda<Action<bool>>(Expression.Call(method, allowed,
                Expression.Constant(Enum.Parse(reasons, "Other"), reasons)), allowed).Compile();
        }

        /// <summary>Grants or releases cursor lock and hide permission for Quick Play.</summary>
        /// <param name="allowed">True when the view is taking control of input.</param>
        /// <returns>True when the Editor supports the permission change.</returns>
        internal static bool TrySetAllowed(bool allowed)
        {
            if (setAllowLock == null)
                return false;
            setAllowLock(allowed);
            Unsupported.SetAllowCursorHide(allowed);
            return true;
        }

        #endregion

        #endregion
    }
}
