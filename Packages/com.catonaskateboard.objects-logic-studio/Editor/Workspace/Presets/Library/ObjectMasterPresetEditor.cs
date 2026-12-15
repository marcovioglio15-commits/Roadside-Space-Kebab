using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Uses the shared preset Inspector for object masters.</summary>
    [CustomEditor(typeof(ObjectMasterPreset))]
    internal sealed class ObjectMasterPresetEditor : ObjectPresetInspector { }
}
