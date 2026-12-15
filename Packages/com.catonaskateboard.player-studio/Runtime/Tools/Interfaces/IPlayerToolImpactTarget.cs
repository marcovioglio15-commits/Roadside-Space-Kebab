using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Lets tool impact settings filter a hit by the target's active interactions.</summary>
    public interface IPlayerToolImpactTarget
    {
        /// <summary>Category checked by the tool, or None when this interaction is disabled.</summary>
        PlayerToolImpactInteraction ImpactInteraction { get; }
    }
}
