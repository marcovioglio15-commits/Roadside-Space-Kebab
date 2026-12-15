using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Marks a renderer for the glow pass and sets its colour and width.</summary>
    internal sealed class OutlineRendererState
    {
        #region State

        internal const uint RenderingLayer = 1u << 31;
        private static readonly int colorId = Shader.PropertyToID("_ObjectGlowColor");
        private static readonly int widthId = Shader.PropertyToID("_ObjectGlowWidth");
        private static int session;
        private readonly Renderer source;
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private readonly bool originalLayer;
        private bool visible;
        private int activeSession;

        #endregion

        #region Properties

        /// <summary>Number of marked renderers. URP skips glow when this is zero.</summary>
        internal static int ActiveCount { get; private set; }

        #endregion

        #region Methods

        #region Lifetime

        /// <summary>Saves the renderer and whether it already uses the outline layer.</summary>
        /// <param name="renderer">Mesh renderer from the item or an attached ingredient.</param>
        internal OutlineRendererState(Renderer renderer)
        {
            source = renderer;
            originalLayer = source != null && (source.renderingLayerMask & RenderingLayer) != 0;
            activeSession = session;
        }

        /// <summary>Clears the shared count when Play starts, including without domain reload.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            session++;
            ActiveCount = 0;
        }

        /// <summary>Adds or removes the renderer from the outline pass and updates the active count.</summary>
        /// <param name="enabled">True to show glow on this renderer.</param>
        internal void SetVisible(bool enabled)
        {
            // A new session starts with this renderer uncounted even if the state object survived.
            if (activeSession != session)
            {
                activeSession = session;
                visible = false;
            }
            // A renderer destroyed during play must still drop out of the count.
            enabled &= source != null;
            if (visible != enabled)
                ActiveCount += enabled ? 1 : -1;
            visible = enabled;
            if (source != null)
                source.renderingLayerMask = enabled || originalLayer ? source.renderingLayerMask | RenderingLayer
                    : source.renderingLayerMask & ~RenderingLayer;
        }

        #endregion

        #region Settings

        /// <summary>Writes the glow settings into the renderer and its material slot blocks.</summary>
        /// <param name="settings">Glow colour, strength and width for this renderer.</param>
        internal void Apply(OutlineSettings settings)
        {
            if (source == null)
                return;
            source.GetPropertyBlock(properties);
            Write(settings);
            source.SetPropertyBlock(properties);
            // A slot block overrides the renderer block, so include glow in each slot.
            int count = source.sharedMaterials.Length;
            for (int index = 0; index < count; index++)
            {
                source.GetPropertyBlock(properties, index);
                if (properties.isEmpty)
                    source.GetPropertyBlock(properties);
                Write(settings);
                source.SetPropertyBlock(properties, index);
            }
        }

        /// <summary>Sets the two shader properties used by the outline mask.</summary>
        /// <param name="settings">Glow width, colour and strength.</param>
        private void Write(OutlineSettings settings)
        {
            // Use alpha to dim the glow. The source material still controls transparency.
            properties.SetColor(colorId, settings.Color * (settings.Intensity * settings.Color.a));
            properties.SetFloat(widthId, settings.Thickness);
        }

        #endregion

        #endregion
    }
}
