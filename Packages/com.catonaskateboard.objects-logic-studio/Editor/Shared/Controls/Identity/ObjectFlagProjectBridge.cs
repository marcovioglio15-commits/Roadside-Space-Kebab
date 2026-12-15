using CatOnASkateboard.StudioIdentity;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lets Studio Identity find flag arrays in presets and open the tools that edit them.</summary>
    [InitializeOnLoad]
    internal static class ObjectFlagProjectBridge
    {
        #region Methods
        #region Registration

        /// <summary>Registers the preset helpers and editor shortcuts after each assembly reload.</summary>
        static ObjectFlagProjectBridge()
        {
            ObjectFlagProject.PortableValueFactory = CreateValue;
            ObjectFlagProject.PortableArrayPredicate = ObjectFlagPortableArrays.IsFlagArray;
            ObjectFlagProject.OpenEditor += Open;
        }

        /// <summary>Builds the preset value used when a flag is added to a list.</summary>
        /// <param name="flag">Flag asset picked in Studio Identity.</param>
        /// <param name="index">Zero-based position inside the flag array.</param>
        /// <returns>Preset array entry with a link to the flag asset.</returns>
        private static object CreateValue(ObjectFlag flag, int index)
        {
            return new ObjectPresetValue
            {
                Name = "data[" + index + "]",
                Kind = SerializedPropertyType.ObjectReference,
                TypeName = "PPtr<$ObjectFlag>",
                Link = ObjectPresetLink.Capture(flag, null)
            };
        }

        #endregion
        #region Navigation

        /// <summary>Opens the editor for an item or preset and reveals the flag field when supported.</summary>
        /// <param name="owner">Asset or component behind a flag selection.</param>
        /// <param name="path">Path of the flag field found by Studio Identity.</param>
        /// <returns>True when an object-specific editor handled the owner.</returns>
        private static bool Open(UnityEngine.Object owner, string path)
        {
            switch (owner)
            {
                case OrderCatalog catalog:
                    OrderCatalogWindow.Open(catalog);
                    break;
                case ContactModificationDefinition modification:
                    ContactModificationWindow.Open(modification);
                    break;
                case DialogueTriggerPreset trigger:
                    DialogueTriggerWindow.Open(trigger);
                    break;
                case DialogueEntry entry:
                    DialogueEntryWindow.Open(entry);
                    break;
                case DialogueTree tree:
                    DialogueTreeWindow.Open(tree);
                    break;
                case ObjectIdentity identity:
                    ObjectIdentityWindow.Open(identity);
                    break;
                case ObjectHover hover:
                    ObjectsLogicStudioWindow.Open(hover);
                    break;
                case ObjectSingleInteraction single:
                    ObjectsLogicStudioWindow.Open(single);
                    break;
                case ObjectExtendedInteraction extended:
                    ObjectsLogicStudioWindow.Open(extended);
                    break;
                case ObjectSharedPreset shared:
                    ObjectSharedPresetWindow.Open(shared);
                    break;
                case ObjectGroupPreset group:
                    ObjectGroupWindow.OpenPreset(group);
                    break;
                default:
                    return false;
            }
            // Asset windows can focus the nested field after opening its draft.
            if (owner is UnityEngine.ScriptableObject asset && !string.IsNullOrEmpty(path))
                StudioAssetWindow.FocusSetting(asset, path, ObjectNames.NicifyVariableName(path.Substring(path.LastIndexOf('.') + 1)));
            return true;
        }

        #endregion
        #endregion
    }
}
