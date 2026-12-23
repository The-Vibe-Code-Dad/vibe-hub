// No clicks, pointer movement, or changes to the user's mouse configuration.
static class ControllerPointerTests
{
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point point);
    public static int Run()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
            Console.WriteLine("PASS " + name);
        }
        using var arrow = new ControllerPointer();
        var at = Cursor.Position;
        var target = WindowFromPoint(at);
        var focus = Native.GetForegroundWindow();
        var spot = Cursors.Arrow.HotSpot;
        Point Tip() => arrow.Location + new Size(spot.X, spot.Y);
        arrow.Track(at, false, false, 0);
        Application.DoEvents();
        Check(arrow.Visible && Tip() == at, "desktop arrow aligns with the click point");
        Check(WindowFromPoint(at) == target && Native.GetForegroundWindow() == focus, "click and keyboard focus stay with the original window");
        var next = new Point(at.X + 7, at.Y - 3);
        arrow.Track(next, false, false, 200);
        Check(Tip() == next, "arrow follows motion");
        arrow.Track(next, false, false, 8200);
        Check(!arrow.Visible, "idle arrow disappears");
        arrow.Track(next, false, true, 9000);
        Check(arrow.Visible, "stationary drag stays visible");
        arrow.Follow(false, false, true);
        Check(!arrow.Visible, "leaving pointer control ends the drag indicator");
        arrow.Track(at, true, false, 9100);
        Check(!arrow.Visible, "entering video keeps the arrow hidden");
        arrow.Track(next, true, false, 9200);
        Check(arrow.Visible, "motion over video reveals the arrow");
        arrow.Follow(false, false, false);
        arrow.Follow(true, false, false);
        Console.WriteLine($"Mouse present = {SystemInformation.MousePresent}, live fallback visible = {arrow.Visible}");
        Check(!SystemInformation.MousePresent || !arrow.Visible, "no duplicate pointer with a mouse");
        arrow.Follow(false, false, false);
        Check(!arrow.Visible && Native.GetForegroundWindow() == focus, "focus stays in place after dismissal");
        arrow.FollowStick(at, true, false, 10000);
        Check(arrow.Visible && arrow.Bounds.Contains(at), "ring covers the controller click point");
        arrow.FollowStick(at, false, false, 18000);
        Check(!arrow.Visible, "the controller ring times out");
        arrow.FollowStick(at, true, false, 18001);
        arrow.FollowStick(next, false, false, 18002);
        Check(!arrow.Visible, "physical mouse movement dismisses the ring");
        return 0;
    }
}
