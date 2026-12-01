
using System;
using Z2Randomizer.RandomizerCore.Sidescroll.Palace;

namespace Z2Randomizer.RandomizerCore.Sidescroll.Room;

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

public static class BossExtensions
{
    /// <summary>The boss's enemy group, or null when no specific boss is declared.</summary>
    /// <remarks>Room eligibility can be stricter: Barba is restricted to palace 6.</remarks>
    public static PalaceGrouping? GetPalaceGroup(this Boss boss) => boss switch
    {
        Boss.NONE or Boss.PALACE_DEFAULT => null,
        Boss.HORSEHEAD or Boss.HELMETHEAD or Boss.GOOMA => PalaceGrouping.Palace125,
        Boss.REBONACK or Boss.CAROCK or Boss.BARBA => PalaceGrouping.Palace346,
        Boss.THUNDERBIRD or Boss.DARK_LINK => PalaceGrouping.PalaceGp,
        _ => throw new ArgumentOutOfRangeException(nameof(boss), boss, "Unknown boss."),
    };
}
