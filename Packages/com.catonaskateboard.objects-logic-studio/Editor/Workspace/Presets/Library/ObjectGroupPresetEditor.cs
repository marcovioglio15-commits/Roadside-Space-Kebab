using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Uses the shared preset Inspector to open settings-group presets.</summary>
    [CustomEditor(typeof(ObjectGroupPreset))]
    internal sealed class ObjectGroupPresetEditor : ObjectPresetInspector { }
}
