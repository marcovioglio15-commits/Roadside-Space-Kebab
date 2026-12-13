using UnityEngine;
using UnityEngine.UI;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Draws a marker on the scene Canvas while the camera owns the locked cursor.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    [AddComponentMenu("Player Studio/Centered Cursor")]
    public sealed class PlayerCenteredCursor : MaskableGraphic
    {
        #region State

        private PlayerCameraRig rig;
        private Texture2D texture;
        private float sizeScale;
        private bool visible;

        #endregion

        #region Properties

        /// <summary>Cursor texture, or white so the default crosshair can be drawn from colored quads.</summary>
        public override Texture mainTexture => texture != null ? texture : Texture2D.whiteTexture;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Reads cursor state from the rig selected by the observer.</summary>
        /// <param name="owner">Selected rig, or null to hide the marker.</param>
        public void Bind(PlayerCameraRig owner)
        {
            rig = owner;
            visible = false;
            SetVerticesDirty();
        }

        /// <summary>Tracks the camera viewport and refreshes the marker when visibility, size or texture changes.</summary>
        private void LateUpdate()
        {
            bool next = rig != null && rig.CenteredCursorVisible;
            if (visible != next)
            {
                visible = next;
                SetVerticesDirty();
            }
            if (!visible)
                return;
            if (texture != rig.CenteredCursorTexture || sizeScale != rig.CenteredCursorScale)
            {
                texture = rig.CenteredCursorTexture;
                sizeScale = rig.CenteredCursorScale;
                SetMaterialDirty();
                SetVerticesDirty();
            }
            // Cancel Canvas scaling to keep the marker at its configured pixel size.
            rectTransform.anchorMin = rectTransform.anchorMax = rig.View.rect.center;
            rectTransform.anchoredPosition = Vector2.zero;
            rectTransform.localScale = Vector3.one / canvas.scaleFactor;
        }

        #endregion

        #region Geometry

        /// <summary>Draws the cursor texture or the default crosshair with a black border.</summary>
        /// <param name="vertices">Reused UI mesh builder.</param>
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (!visible)
                return;
            if (texture != null)
                DrawRect(vertices, new Vector2(texture.width, texture.height), Color.white);
            else
            {
                DrawRect(vertices, new Vector2(14f, 4f), Color.black);
                DrawRect(vertices, new Vector2(4f, 14f), Color.black);
                DrawRect(vertices, new Vector2(12f, 2f), Color.white);
                DrawRect(vertices, new Vector2(2f, 12f), Color.white);
            }
        }

        /// <summary>Adds one centered rectangle at the rig's cursor scale.</summary>
        /// <param name="vertices">Destination mesh builder.</param>
        /// <param name="size">Unscaled dimensions in pixels.</param>
        /// <param name="tint">Crosshair border, center or texture color.</param>
        private void DrawRect(VertexHelper vertices, Vector2 size, Color tint)
        {
            Vector2 half = size * (sizeScale * 0.5f);
            int start = vertices.currentVertCount;
            vertices.AddVert(new Vector2(-half.x, -half.y), tint, Vector2.zero);
            vertices.AddVert(new Vector2(-half.x, half.y), tint, Vector2.up);
            vertices.AddVert(half, tint, Vector2.one);
            vertices.AddVert(new Vector2(half.x, -half.y), tint, Vector2.right);
            vertices.AddTriangle(start, start + 1, start + 2);
            vertices.AddTriangle(start, start + 2, start + 3);
        }

        #endregion

        #endregion
    }
}
