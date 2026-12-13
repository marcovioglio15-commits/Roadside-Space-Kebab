using UnityEngine;
using UnityEngine.EventSystems;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Lets a menu loaded alongside gameplay share the EventSystem already active in another scene.</summary>
    [RequireComponent(typeof(EventSystem))]
    public sealed class MenuEventSystemScope : MonoBehaviour
    {
        #region Methods
        #region Lifecycle

        /// <summary>Disables this menu's EventSystem and input modules if another scene already has an active one.</summary>
        private void Awake()
        {
            EventSystem own = GetComponent<EventSystem>();
            foreach (EventSystem system in FindObjectsByType<EventSystem>())
                if (system != own && system.isActiveAndEnabled && system.gameObject.scene != gameObject.scene)
                {
                    foreach (BaseInputModule module in GetComponents<BaseInputModule>())
                        module.enabled = false;
                    own.enabled = false;
                    return;
                }
        }

        #endregion
        #endregion
    }
}
