using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace CatOnASkateboard.TweeningStudio.Editor
{
    /// <summary>Shows Unity layers as a scene-preview mask without changing scene objects.</summary>
    internal static class TweenSceneLayerField
    {
        #region Methods

        /// <summary>Draws the layer selector and returns its Unity layer mask.</summary>
        /// <param name="mask">Layers the preview already hides.</param>
        /// <returns>Current or newly selected Unity layer mask.</returns>
        internal static int Draw(int mask)
        {
            string[] names = InternalEditorUtility.layers;
            int current = ToOptions(mask, names);
            int selected = EditorGUILayout.MaskField(new GUIContent("Excluded Layers",
                "Hide these layers in the scene context. The animated hierarchy stays visible."), current, names);
            return selected == current ? mask : FromOptions(selected, names);
        }

        /// <summary>Maps Unity layer bits to the contiguous options of the layer dropdown.</summary>
        /// <param name="mask">Unity layer mask.</param>
        /// <param name="names">Named layers shown in the dropdown.</param>
        /// <returns>Bits indexed by dropdown row.</returns>
        internal static int ToOptions(int mask, string[] names)
        {
            if (mask == -1)
                return -1;
            int options = 0;
            for (int index = 0; index < names.Length; index++)
                if ((mask & (1 << LayerMask.NameToLayer(names[index]))) != 0)
                    options |= 1 << index;
            return options;
        }

        /// <summary>Maps dropdown options back to Unity layer indices, including Everything.</summary>
        /// <param name="options">Bits indexed by dropdown row.</param>
        /// <param name="names">Named layers shown in the dropdown.</param>
        /// <returns>Unity layer mask.</returns>
        internal static int FromOptions(int options, string[] names)
        {
            if (options == -1 || names.Length < 32 && options == (1 << names.Length) - 1)
                return -1;
            int mask = 0;
            for (int index = 0; index < names.Length; index++)
                if ((options & (1 << index)) != 0)
                    mask |= 1 << LayerMask.NameToLayer(names[index]);
            return mask;
        }

        #endregion
    }
}
