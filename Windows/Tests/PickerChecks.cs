// Run with --picker-checks, VIBE_LAB=1 and an empty VIBE_TEST_DATA folder.
// No desktop input is injected and no real files are selected.
partial class Hub
{
    public static int CheckPickers()
    {
        if (!Env.Test || Directory.EnumerateFileSystemEntries(Env.Data).Any()) return 2;
        void Check(bool pass, string name)
        {
            if (!pass) throw new Exception(name);
            Console.WriteLine("PASS " + name);
        }
        using var hub = new Hub();
        int pid = Environment.ProcessId;
        bool Active() => PickerControls.Active(true, true, false, pid);
        Check(!Active(), "no pointer mode at startup");
        Check(!hub.WithPicker(() =>
        {
            Check(Active() && hub.picking, "native shell dialog");
            Check(PickerControls.Active(true, false, true, pid), "owned modal with a different window class");
            Check(!PickerControls.Active(false, true, true, pid) && !PickerControls.Active(true, false, false, pid)
                && !PickerControls.Active(true, true, true, pid + 1), "ignore Hub content and unrelated windows");
            return false;
        }) && !Active() && !hub.picking && hub.waitForPickerRelease, "cancel releases mode and gates held buttons");
        try { hub.WithPicker<bool>(() => throw new InvalidDataException()); } catch (InvalidDataException) { }
        Check(!Active() && !hub.picking, "exception releases mode");
        using var wall = MediaPicker("art", true);
        using var cover = MediaPicker("art", false);
        using var shots = MediaPicker("shots", false);
        using var track = MediaPicker("music", false);
        Check(wall.InitialDirectory == Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) &&
              wall.ClientGuid != cover.ClientGuid && wall.ClientGuid != null && wall.Filter.Contains("*.jpg"), "wallpaper location and private folder history");
        Check(!wall.Multiselect && !cover.Multiselect && shots.Multiselect && shots.Filter == wall.Filter &&
              !track.Multiselect && track.Filter.Contains("*.mp3") && track.InitialDirectory == Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "media filters and multi-select");
        var settings = new JsonObject();
        var motion = new PointerMotion();
        (int x, int y, int wheel) Move(PadState p) => motion.Read(p, .02, settings, false);
        Check(Move(new() { lx = 3500, ly = -3200, ry = 2000 }) == default, "resting sticks");
        var stick = new PadState { lx = 32767, ly = 32767 };
        var upRight = Move(stick);
        Check(upRight.x > 0 && upRight.y < 0 && upRight.wheel == 0 && PickerControls.Binding(stick.Keys) == default, "up and right without arrows");
        var downLeft = Move(new() { lx = -32768, ly = -32768 });
        Check(downLeft.x < 0 && downLeft.y > 0 && downLeft.wheel == 0, "down and left");
        var slow = Move(new() { lx = 32767, lt = 255 });
        Check(slow.x > 0 && slow.x < upRight.x && slow.y == 0, "left trigger precision");
        int steps = 0;
        for (int i = 0; i < 50; i++)
        {
            var delta = Move(new() { ry = -32768 });
            if (delta.x != 0 || delta.y != 0) throw new Exception("Scroll moved the pointer");
            steps += delta.wheel;
        }
        Check(steps is -13 or -14, "right stick scroll");
        var area = new Rectangle(-1000, 50, 900, 500);
        Check(PickerControls.Move(area, new(950, 550), 10, -20) == new Point(-540, 280), "recover pointer from another display");
        Check(PickerControls.Move(area, new(-990, 100), -50, -80) == new Point(-1000, 50) &&
              PickerControls.Move(area, new(-110, 510), 50, 90) == new Point(-101, 549), "bounds on both axes");
        Check((new PadState { buttons = 4096 }.Keys & PickerControls.Click) != 0 &&
              (new PadState { rt = 255 }.Keys & PickerControls.Click) != 0, "A and right trigger click");
        Check(PickerControls.Binding(8192 | 16) == (27, 0) && PickerControls.Binding(16) == (13, 0) &&
              PickerControls.Binding(32768) == (38, 18), "cancel priority, open and parent folder");
        Check(PickerControls.Binding(256) == (9, 16) && PickerControls.Binding(512) == (9, 0) &&
              PickerControls.Binding(4) == (37, 0) && PickerControls.Binding(8) == (39, 0) &&
              PickerControls.Binding(1) == (38, 0) && PickerControls.Binding(2) == (40, 0), "focus and D-pad navigation");
        using var pad = new Controller();
        Check(pad.Edges(8192) == 8192 && pad.Edges(8192) == 0 && pad.Edges(0) == 0 && pad.Edges(8192) == 8192, "one cancel per press");
        return 0;
    }
}
