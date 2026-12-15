using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Lets tool impacts check whether the hit body is being carried.</summary>
    public interface IPlayerToolShotOwner
    {
        /// <summary>Whether Grab holds the item, including while it moves into the carry pose.</summary>
        bool IsCarried { get; }
    }
}
