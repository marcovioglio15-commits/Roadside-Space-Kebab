using System;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Selects which settings a block can override on the Dialogue card.</summary>
    [Flags]
    public enum DialoguePolicySection
    {
        None = 0,
        Range = 1,
        Cursor = 2,
        Replay = 4,
        Box = 8,
        Audio = 16,
        InterruptionBlock = 32,
        All = Range | Cursor | Replay | Box | Audio | InterruptionBlock
    }
}
