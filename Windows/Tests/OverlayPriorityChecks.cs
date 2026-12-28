partial class Hub
{
    // Run on the existing private desktop with synthetic foreground changes.
    async Task CheckOverlayPriority()
    {
        using var other = new Form { Text = "Desktop fixture" };
        other.Show();
        using var pad = new EventWaitHandle(true, EventResetMode.ManualReset, Env.Name("PadAlive"));
        nint foreground = other.Handle;
        Native.FixtureForeground = () => foreground;
        try
        {
            ToggleGuide();
            await WaitUntil(() => drawer is { Visible: true, Initialized: true }, 12000);
            var panel = drawer!;
            foreground = panel.Handle; GuideInput();
            async Task Change(string target)
            {
                await GuideAction("guideAction", new JsonObject { ["action"] = "overlayPriority", ["key"] = target });
            }
            await Change("on");
            Expect(OverlayPriority.Enabled && overlayPriority && ControllerNavigation.Read() == "default",
                   "Guide persists priority without modifying Windows navigation");
            using (var alert = new Form
            {
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                FormBorderStyle = FormBorderStyle.None,
                TopMost = true
            })
            {
                alert.Bounds = new Rectangle(panel.Left + 10, panel.Top + 10, 70, 50);
                alert.Show();
                using var covered = new EventWaitHandle(false, EventResetMode.AutoReset, Env.Name(OverlayPriority.Covered));
                nextLayerCheck = 0; GuideInput();
                Expect(covered.WaitOne(0) && !GuideWindow.RaiseIfCovered(panel, true),
                       "partial coverage restores the Guide and tells Pad to discard any held Select");
                alert.TopMost = false; alert.TopMost = true;
                Expect(GuideWindow.RaiseIfCovered(panel, true) && !GuideWindow.RaiseIfCovered(panel, true),
                       "the drawer recovers from repeated topmost coverage");
                alert.Hide();
            }
            foreground = other.Handle; guideFocusDeadline = 0; GuideInput();
            Expect(panel.Visible && panel.TopMost && guideOpen.WaitOne(0), "priority keeps a previously focused Guide visible");
            bool refused = false;
            try { await Change("off"); } catch (IOException) { refused = true; }
            Expect(refused && overlayPriority, "background Guide cannot modify priority");
            guideButtons["a"].Set(); GuideInput();
            Expect(panel.Visible && !guideButtons["a"].WaitOne(0), "unfocused Select is consumed without activating a row");
            guideButtons["b"].Set(); GuideInput();
            Expect(!panel.Visible && !guideOpen.WaitOne(0), "Back dismisses an unfocused priority Guide");
            ToggleGuide(); guideFocusDeadline = 0; GuideInput();
            Expect(!panel.Visible, "priority preserves recovery when initial activation fails");
            ToggleGuide(); foreground = panel.Handle; GuideInput();
            await Change("off");
            foreground = other.Handle; guideFocusDeadline = 0; GuideInput();
            Expect(!panel.Visible && !OverlayPriority.Enabled, "disabling priority restores automatic dismissal");
        }
        finally { Native.FixtureForeground = null; }
    }
}
