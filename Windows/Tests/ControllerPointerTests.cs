// No clicks, pointer movement, or changes to the user's mouse configuration.
static class ControllerPointerTests
{
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern nint GetWindow(nint window,uint command);
    sealed class Banner:Form { protected override bool ShowWithoutActivation=>true; }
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
        using (var banner = new Banner { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false,
               StartPosition = FormStartPosition.Manual, Bounds = Rectangle.Inflate(arrow.Bounds, 10, 10), TopMost = true })
        {
            bool Above()
            {
                var h = banner.Handle;
                for (int i = 0; i < 96 && (h = GetWindow(h, 3)) != 0; i++)
                    if (h == arrow.Handle) return true;
                return false;
            }
            banner.Show();
            Check(!Above(), "the test window covers the pointer");
            arrow.FollowStick(at, false, false, 10500);
            Check(Above() && WindowFromPoint(at) == banner.Handle && Native.GetForegroundWindow() == focus,
                "stationary pointer recovers without taking clicks or focus");
            banner.TopMost = false; banner.TopMost = true;
            arrow.FollowStick(next, true, false, 10510);
            Check(Above(), "moving pointer immediately recovers from repeated coverage");
            arrow.FollowStick(at, true, false, 10520);
        }
        arrow.FollowStick(at, false, false, 18520);
        Check(!arrow.Visible, "the controller ring times out");
        arrow.FollowStick(at, true, false, 18521);
        arrow.FollowStick(next, false, false, 18522);
        Check(!arrow.Visible, "physical mouse movement dismisses the ring");
        arrow.FollowStick(at, true, false, 19000, desktop: true);
        arrow.FollowStick(at, false, false, 39000, desktop: true);
        Check(arrow.Visible && arrow.Bounds.Contains(at), "desktop ring stays at the click point during a long pause");
        arrow.FollowStick(next, false, false, 39001, desktop: true);
        Check(!arrow.Visible, "a real mouse still dismisses a persistent desktop ring");
        foreach (var width in new[] { 1080, 1920, 3840, 5760 })
            Check(Enumerable.Range(0, width).All(i =>
                (long)ControllerPointer.Absolute(i - 1920, -1920, width) * width / 65536 == i),
                $"shell movement preserves every pixel across {width} pixels with a negative origin");
        return 0;
    }
}
