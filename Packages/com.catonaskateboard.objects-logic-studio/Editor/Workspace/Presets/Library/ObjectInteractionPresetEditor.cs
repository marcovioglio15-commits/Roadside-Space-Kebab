using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Uses the shared preset Inspector for complete interaction assets.</summary>
    [CustomEditor(typeof(ObjectInteractionPreset))]
    internal sealed class ObjectInteractionPresetEditor : ObjectPresetInspector { }
}
