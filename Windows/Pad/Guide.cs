partial class PadWindow
{
    [DllImport("user32")] static extern bool RegisterHotKey(nint h, int id, uint modifiers, uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(nint h, int id);
    static readonly InputSignal guideVisible = new("GuideVisible"), guideMouse = new(PadReport.MouseEvent);
    bool guideKey, guideActive, guideNeutral, guideDevice, guideConsumed;
    string? pendingGuideButton;
    long guideHold, guideCheck, testingGuide, waitGuide;
    void BindGuide() { guideKey = !Env.Test && RegisterHotKey(Handle, 0x5647, 0x4003, 71); }
    void UnbindGuide() { if (guideKey) UnregisterHotKey(Handle, 0x5647); }
    void ToggleGuide()
    {
        Release(); board.Hide(); pending = null; menuKey = viewKey = false; navHeld = 0; rearm = true; guideNeutral = false;
        waitGuide = Environment.TickCount64 + 450;
        if (Env.Active("HubAlive")) MediaRequest("ToggleGuide");
        else
        {
            var h = Native.GetForegroundWindow();
            Env.Start(Path.Combine(Env.Root, "VibeHub.exe"), "--guide", "--from-window", h.ToInt64().ToString());
        }
    }
    bool GuideStep(bool connected, PadState p, int rising, long now)
    {
        if (now >= guideCheck || !guideActive && guideVisible.Active)
        {
            if (priorityChanged.WaitOne(0))
            {
                overlayPriority = OverlayPriority.Enabled;
                ResetInput(); checkAt = report = 0;
            }
            if (logoChanged.WaitOne(0)) settings["guideLogo"] = GuideButtonSetting.Logo;
            guideCheck = now + (guideActive || now < waitGuide ? 16 : 55);
            bool shown = guideVisible.Active;
            if (guideActive != shown)
            {
                guideActive = shown; pad.LockDevice = shown; guideDevice = shown && connected;
                pendingGuideButton = null; guideNeutral = false; navHeld = 0; menuKey = viewKey = false; rearm = true; block = 0;
                guideHold = 0; waitGuide = 0; Release(); pending = null;
            }
        }
        // A cover can disappear while Select is still held. Drop the entire press.
        if (guideActive && guideCovered.WaitOne(0))
        {
            if (pendingGuideButton == "a") pendingGuideButton = null;
            guideNeutral = false;
        }
        if (guideActive && guideDevice && (!connected || pad.Changed))
        {
            pendingGuideButton = null; guideDevice = false; Env.Signal("Guide.backAll"); return true;
        }
        int keys = p.Keys;
        bool logo = (keys & Controller.Guide) != 0;
        bool testing = testingGuide > now && Visible && Native.GetForegroundWindow() == Handle;
        int combo = settings.S("guideCombo") switch { "off" => 0, "lb" => 288, "y" => 32800, _ => 544 };
        bool together = combo != 0 && (keys & combo) == combo && (keys & 16) == 0;
        // A selection can close Guide and return foreground to an emulator. Do not
        // return while the physical button, trigger or stick can still reach it.
        if (guideActive && pendingGuideButton is { } action)
        {
            if (!connected || pad.Neutral(p))
            {
                pendingGuideButton = null; navHeld = 0; guideHold = 0; guideConsumed = false;
                if (action == "toggle") ToggleGuide(); else Env.Signal("Guide." + action);
            }
            return true;
        }
        if (!together) guideHold = 0;
        if (guideConsumed)
        {
            if (!logo && (combo == 0 || (keys & combo) == 0)) { guideConsumed = false; guideHold = 0; }
            Release(); return true;
        }
        if (logo && (testing || settings.B("guideLogo", true)) || together)
        {
            menuKey = viewKey = false; Release(); chord = 0;
            if (guideHold == 0) guideHold = now;
            if ((logo && (rising & Controller.Guide) != 0) || together && now - guideHold >= 600)
            {
                guideConsumed = true;
                if (testing) { testingGuide = 0; Send(new { guideTest = logo ? "Guide button detected" : "Fallback shortcut detected" }); }
                else if (guideActive) pendingGuideButton = "toggle";
                else ToggleGuide();
            }
            return true;
        }
        if (guideActive)
        {
            if (connected)
            {
                guideDevice = true;
                if (!guideNeutral) { guideNeutral = pad.Neutral(p); return true; }
                int edges = lastEdges(p.Nav);
                if ((edges & 12288) != 0)
                {
                    pendingGuideButton = (edges & 8192) != 0 ? "b" : "a";
                    return true;
                }
                foreach (var b in PadState.Labels) if ((edges & b.Key) != 0) Env.Signal("Guide." + b.Value);
            }
            return true;
        }
        return now < waitGuide;
    }
}
