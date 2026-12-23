partial class PadWindow
{
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] static extern int GetWindowLongW(nint window, int index);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);
    static bool Cloaked(nint window) => DwmGetWindowAttribute(window, 14, out int flags, sizeof(int)) == 0 && flags != 0;
    nint fullWindow;
    int fullPid;
    bool knownFullGame;
    enum PopupRoute { None, Protected, Pointer }
    PopupRoute popupRoute;
    bool popupMoved;

    static bool FillsMonitor(nint window)
    {
        if (window == 0 || Native.IsIconic(window) || !IsWindowVisible(window) || Cloaked(window) || !GetWindowRect(window, out var r)) return false;
        var area = Screen.FromHandle(window).Bounds;
        return r.l == area.Left && r.r == area.Right && r.t == area.Top && r.b == area.Bottom;
    }

    // Fullscreen geometry alone is not evidence that a different window is
    // playing a game. Only a visible, interactive pop-up can take the pointer.
    static bool InteractivePopup(nint window)
    {
        const int noActivate = 0x08000000, transparent = 0x20;
        return IsWindowVisible(window) && IsWindowEnabled(window) && !Native.IsIconic(window) && !Cloaked(window)
         && (GetWindowLongW(window, -20) & (noActivate | transparent)) == 0;
    }
    bool FullGameActive() => knownFullGame || Env.Active("Playing" + fullPid) || MediaKeys.GameOwnsPad(fullWindow);
    PopupRoute PopupOverFullscreen(nint window, PadRoute? guard)
    {
        if (!settings.B("guard", true) || !settings.B("fullscreen", true))
        {
            fullWindow = 0; return PopupRoute.None;
        }
        if (guard != null && FillsMonitor(window))
        {
            fullWindow = window; fullPid = Native.Pid(window);
            // Cache process recognition only. The Hub can release its reservation
            // without moving foreground away from the pop-up.
            knownFullGame = guard == PadRoute.Game && (DolphinWindows.IsDolphin(current) || ListedGame());
            return PopupRoute.None;
        }
        if (fullWindow == 0 || window == 0 || Env.Active("GuideVisible")) return PopupRoute.None;
        if (fullWindow == window || Native.Pid(fullWindow) != fullPid || !FillsMonitor(fullWindow))
        {
            fullWindow = 0; return PopupRoute.None;
        }
        // An explicit player selection is controlled by the Hub's per-window
        // reservation. File pickers and the library keep their own navigation.
        if (mediaScheme != null || picker || hub) return PopupRoute.None;
        var name = new StringBuilder(128); GetClassName(window, name, name.Capacity);
        bool owned = GetWindow(window, 4) == fullWindow || GetAncestor(window, 3) == fullWindow; // GW_OWNER, GA_ROOTOWNER
        bool popup = owned || name.ToString() == "#32770" || (GetWindowLongW(window, -20) & 8) != 0;
        if (popup && Screen.FromHandle(window).DeviceName == Screen.FromHandle(fullWindow).DeviceName)
        {
            if (guard != null || FullGameActive() || !InteractivePopup(window) || FillsMonitor(window))
                return PopupRoute.Protected;
            return PopupRoute.Pointer;
        }
        // An ordinary task switch ends the reservation. Do not lock the desktop.
        fullWindow = 0; return PopupRoute.None;
    }
}
