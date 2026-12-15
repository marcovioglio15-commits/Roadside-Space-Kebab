using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Fits and places the scene's speaker label above the dialogue box.</summary>
    internal static class DialogueSpeakerLayout
    {
        #region Methods

        #region Placement

        /// <summary>Places the speaker label at the requested point along the top of the box.</summary>
        /// <param name="speaker">Text object used for the speaker name.</param>
        /// <param name="box">Dialogue panel used to measure horizontal position.</param>
        /// <param name="position">Zero for left, one for right, or an intermediate position.</param>
        internal static void Apply(Text speaker, RectTransform box, float position)
        {
            RectTransform label = speaker.rectTransform;
            RectTransform parent = label.parent as RectTransform;
            if (parent == null)
                return;
            // Fit the label to the name so short names can sit at either edge.
            speaker.alignment = (TextAnchor)((int)speaker.alignment / 3 * 3 + 1);
            label.pivot = new Vector2(position, label.pivot.y);
            label.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(speaker.preferredWidth, box.rect.width));
            Vector3 local = label.localPosition;
            local.x = parent.InverseTransformPoint(box.TransformPoint(new Vector3(Mathf.Lerp(box.rect.xMin, box.rect.xMax, position), 0f))).x;
            label.localPosition = local;
        }

        #endregion

        #endregion
    }
}
