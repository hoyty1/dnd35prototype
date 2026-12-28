using System;

/// <summary>The player's answers between fights: the screen <see cref="CampUI"/>, whose fixed button goes on.</summary>
public sealed class UiDayDecider : IDayDecider
{
    public static readonly UiDayDecider Instance = new UiDayDecider();

    private UiDayDecider() { }

    public void Morning(GameManager gm, CampContext c, Action goOn) => gm.OpenCamp(c, goOn);
    public void Break(GameManager gm, CampContext c, Action goOn) => gm.OpenCamp(c, goOn);
    public void DayOff(GameManager gm, CampContext c, Action goOn) => gm.OpenCamp(c, goOn);
}
