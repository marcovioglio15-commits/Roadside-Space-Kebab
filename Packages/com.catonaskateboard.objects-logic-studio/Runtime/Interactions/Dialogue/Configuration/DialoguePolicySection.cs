using System;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Selects the dialogue settings inherited from the interaction or replaced by a branch.</summary>
    [Flags]
    public enum DialoguePolicySection
    {
        None = 0,
        Range = 1,
        Cursor = 2,
        Replay = 4,
        Box = 8,
        Audio = 16,
        All = Range | Cursor | Replay | Box | Audio
    }
}
