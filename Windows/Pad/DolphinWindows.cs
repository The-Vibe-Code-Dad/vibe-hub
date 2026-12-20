using System.Text.RegularExpressions;

// A Qt window may change from the manager to a render surface without changing PID.
static class DolphinWindows
{
    static readonly Regex Manager = new(@"^Dolphin [0-9]+(?:\.[0-9]+)*[a-z]?(?:-[0-9]+)?(?:-g[0-9a-f]+)?$",
     RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public static bool IsDolphin(string process) => process is "dolphin" or "dolphinqt2" or "dolphin-emu" or "dolphin-emu-qt2";
    public static bool Desktop(string title, bool modal, bool tracked, bool fullscreen)
    {
        if (fullscreen) return false;
        if (modal || title.Equals("Update available", StringComparison.OrdinalIgnoreCase)) return true;
        return !tracked && Manager.IsMatch(title);
    }
}
