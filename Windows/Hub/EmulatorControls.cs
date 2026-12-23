using System.Text.RegularExpressions;

// Session options are independent of saved command templates and checkpoint fingerprints.
static class EmulatorControls
{
    internal static bool Supports(string system, Player player) =>
        Path.GetFileNameWithoutExtension(player.exe).ToLowerInvariant() switch
        {
            "retroarch" => true,
            "dolphin" => system is "GameCube" or "Wii",
            "ppsspp" or "ppssppwindows" or "ppssppwindows64" => system == "PSP",
            _ => false
        };

    internal static bool Enabled(Setup settings, Title game) =>
        settings.controllerPresets.GetValueOrDefault(game.platform) && !settings.overrides.ContainsKey(game.id) &&
        settings.players.TryGetValue(game.platform, out var player) && Supports(game.platform, player);

    internal static string[] Retro(Player player, int slot)
    {
        if (slot is < 0 or > 3 || Regex.IsMatch(player.args, @"(?:^|\s)(-c|--config)(?:\s|=)")) return [];
        var file = Path.Combine(Path.GetDirectoryName(player.exe)!, "retroarch.cfg");
        if (File.Exists(file))
        {
            if (new FileInfo(file).Length > 4 * 1024 * 1024) return [];
            foreach (var line in File.ReadLines(file))
            {
                if (line.TrimStart().StartsWith("#include", StringComparison.OrdinalIgnoreCase)) return [];
                var pair = line.Split('=', 2);
                if (pair.Length != 2) continue;
                string name = pair[0].Trim().ToLowerInvariant(), value = pair[1].Trim().Trim('"').ToLowerInvariant();
                if (name == "input_joypad_driver" && value != "xinput" ||
                    name == "input_player1_joypad_index" && value != "0" ||
                    name.StartsWith("input_player1_") && (name.EndsWith("_btn") || name.EndsWith("_axis")) &&
                    value is not ("nul" or "")) return [];
            }
        }
        List<string> binds = [];
        void Bind(string key, string value) => binds.Add($"input_player1_{key} = \"{value}\"");
        Bind("joypad_index", slot.ToString());
        string[] names = ["b", "a", "y", "x", "l", "r", "start", "select", "l3", "r3"];
        for (int i = 0; i < names.Length; i++) Bind(names[i] + "_btn", i.ToString());
        foreach (string d in new[] { "up", "down", "left", "right" }) Bind(d + "_btn", "h0" + d);
        Bind("l2_axis", "+4"); Bind("r2_axis", "+5");
        foreach (var (stick, axis) in new[] { ("l", 0), ("r", 2) })
        {
            Bind(stick + "_x_plus_axis", "+" + axis); Bind(stick + "_x_minus_axis", "-" + axis);
            Bind(stick + "_y_plus_axis", "-" + (axis + 1)); Bind(stick + "_y_minus_axis", "+" + (axis + 1));
        }
        return binds.ToArray();
    }

    // Dolphin owns this file once created. Never replace an existing binding, including an edited preset.
    internal static void SeedDolphin(string home, string system, int slot)
    {
        if (slot is < 0 or > 3 || system is not ("GameCube" or "Wii")) return;
        bool wii = system == "Wii";
        string folder = Directory.CreateDirectory(Path.Combine(home, "Config")).FullName;
        string file = Path.Combine(folder, wii ? "WiimoteNew.ini" : "GCPadNew.ini");
        if (File.Exists(file) || File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint)) return;
        var lines = new List<string> { wii ? "[Wiimote1]" : "[GCPad1]", $"Device = XInput/{slot}/Gamepad" };
        void Map(string key, string input) => lines.Add(key + " = `" + input + "`");
        void Directions(string group, string stem)
        {
            bool pad = group == "D-Pad";
            Map(group + "/Up", stem + (pad ? " N" : " Y+"));
            Map(group + "/Down", stem + (pad ? " S" : " Y-"));
            Map(group + "/Left", stem + (pad ? " W" : " X-"));
            Map(group + "/Right", stem + (pad ? " E" : " X+"));
        }
        Directions("D-Pad", "Pad");
        Map("Buttons/A", "Button A");
        Map("Buttons/B", wii ? "Trigger R" : "Button B");
        if (wii)
        {
            lines.Add("Source = 1");
            lines.Add("Extension = Nunchuk");
            Map("Buttons/1", "Button X"); Map("Buttons/2", "Button Y");
            Map("Buttons/+", "Start"); Map("Buttons/-", "Back"); Map("Buttons/Home", "Thumb R");
            Map("Nunchuk/Buttons/C", "Shoulder L"); Map("Nunchuk/Buttons/Z", "Trigger L");
            Directions("Nunchuk/Stick", "Left"); Directions("IR", "Right");
            foreach (string axis in new[] { "X", "Y", "Z" }) Map("Shake/" + axis, "Shoulder R");
        }
        else
        {
            Map("Buttons/X", "Button X"); Map("Buttons/Y", "Button Y");
            Map("Buttons/Z", "Shoulder R"); Map("Buttons/Start", "Start");
            Directions("Main Stick", "Left"); Directions("C-Stick", "Right");
            foreach (string side in new[] { "L", "R" })
            {
                Map("Triggers/" + side, "Trigger " + side);
                Map("Triggers/" + side + "-Analog", "Trigger " + side);
            }
        }
        string temp = file + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllLines(temp, lines);
            File.Move(temp, file);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    internal static string Psp(string root, string owner, string args)
    {
        if (args.Contains("--controlconfig", StringComparison.OrdinalIgnoreCase)) return "";
        var folder = Directory.CreateDirectory(Path.Combine(root, "PPSSPP", Library.Id(owner))).FullName;
        return " --controlconfig=\"" + Path.Combine(folder, "controls.ini") + "\"";
    }
}
