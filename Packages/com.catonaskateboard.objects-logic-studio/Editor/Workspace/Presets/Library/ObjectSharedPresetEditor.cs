using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Uses the shared preset Inspector for Object Item and Object Identity presets.</summary>
    [CustomEditor(typeof(ObjectSharedPreset))]
    internal sealed class ObjectSharedPresetEditor : ObjectPresetInspector { }
}
