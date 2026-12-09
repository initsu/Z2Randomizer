namespace Z2Randomizer.RandomizerCore.Sidescroll.Palace;

/// <summary>The boss contained in a room, independently of its final-boss role.</summary>
public enum Boss
{
    NONE = 0,
    HORSEHEAD = 1,
    HELMETHEAD = 2,
    REBONACK = 3,
    CAROCK = 4,
    GOOMA = 5,
    BARBA = 6,
    THUNDERBIRD = 7,
    DARK_LINK = 8,
    /// <summary>Use the destination palace's final boss and enemy setup.</summary>
    PALACE_DEFAULT,
}
