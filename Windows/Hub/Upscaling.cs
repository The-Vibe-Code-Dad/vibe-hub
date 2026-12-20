using System.Text.RegularExpressions;

partial class Library
{
    // Only supply launch-time overrides. Keep stored arguments (and checkpoint fingerprints) stable.
    public static string ScaleArguments(string app, string args)
    {
        string extra = "";
        void Set(string name, string value)
        {
            if (!args.Contains(name + "=", StringComparison.OrdinalIgnoreCase)) extra += " -C " + name + "=" + value;
        }
        if (app == "dolphin")
        {
            // Auto adjusts the internal render scale to the actual output, including window resizes.
            Set("Graphics.Settings.InternalResolution", "0");
            Set("Graphics.Settings.BorderlessFullscreen", "True");
            Set("Dolphin.Display.Fullscreen", "True");
            Set("Dolphin.Display.FullscreenDisplayRes", "Auto");
        }
        else if (app == "mgba")
        {
            if (!Regex.IsMatch(args, @"(?:^|\s)(?:-f|--fullscreen|-[1-8])(?:\s|$)") && !args.Contains("fullscreen=")) extra += " -f";
            Set("lockAspectRatio", "1");
            Set("lockIntegerScaling", "0");
        }
        return extra;
    }

    public static string ScaleRetro(Player player, string slot, Size display, List<string> video)
    {
        // Zero selects the current desktop mode. The core supplies the pixel aspect ratio.
        video.AddRange(["video_fullscreen_x = \"0\"",
            "video_fullscreen_y = \"0\"",
            "video_force_aspect = \"true\"",
            "aspect_ratio_index = \"22\"",
            "video_scale_integer = \"false\"",
            "video_smooth = \"false\""]);
        if (Regex.IsMatch(player.args, @"(?:^|\s)(?:-c|--config)(?:\s|=)")) return "";
        var root = Path.GetDirectoryName(player.exe)!;
        var settings = Fields(Path.Combine(root, "retroarch.cfg"));
        if (Regex.IsMatch(player.args, @"(?:^|\s)(?:-L|--libretro)(?:\s+|=)""?(?:[^""]*[\\/])?mupen64plus_next_libretro\.dll""?(?:\s|$)", RegexOptions.IgnoreCase))
        {
            try { ScaleMupen(root, settings, slot, display, video); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { Env.Log(e); }
            return "";
        }
        // Use the player's installed sharp-bilinear preset only with a matching graphics driver.
        if (player.args.Contains("--set-shader") || settings.GetValueOrDefault("video_shader_enable") != "false") return "";
        var format = settings.GetValueOrDefault("video_driver") switch
        {
            "gl" => "glsl",
            "vulkan" or "glcore" or "d3d11" or "d3d12" => "slang",
            _ => ""
        };
        if (format == "") return "";
        string shaders = RetroPath(settings, "video_shader_dir", root, "shaders");
        foreach (string category in new[] { "pixel-art-scaling", "interpolation" })
        {
            string folder = Path.Combine(shaders, "shaders_" + format, category);
            string preset = Path.Combine(folder, "sharp-bilinear." + format + "p");
            if (!File.Exists(preset) || !File.Exists(Path.Combine(folder, "shaders", "sharp-bilinear." + format))) continue;
            video.Add("video_shader_enable = \"true\"");
            return " --set-shader=\"" + preset + "\"";
        }
        return "";
    }

    static void ScaleMupen(string root, Dictionary<string, string> settings, string slot, Size display, List<string> video)
    {
        if (display.Width < 960 || display.Height < 720 || !string.IsNullOrEmpty(settings.GetValueOrDefault("core_options_path"))) return;
        // Leave game/folder overrides in charge. Seed a private copy of the core defaults,
        // so a resolution change never writes into RetroArch's own options.
        string config = RetroPath(settings, "rgui_config_directory", root, "config");
        string source = Path.Combine(config, "Mupen64Plus-Next", "Mupen64Plus-Next.opt");
        if (settings.GetValueOrDefault("global_core_options") == "true" || !File.Exists(source))
            source = Path.Combine(root, "retroarch-core-options.cfg");
        var options = Fields(source);
        if (options.GetValueOrDefault("mupen64plus-rdp-plugin", "gliden64") != "gliden64" ||
           options.GetValueOrDefault("mupen64plus-EnableNativeResFactor", "0") != "0") return;
        string dest = Path.Combine(slot, "upscale.opt");
        string Resolution(int[] heights, int w, int h)
        {
            int y = heights.Last(v => v <= display.Height && v * w / h <= display.Width);
            return $"{y * w / h}x{y}";
        }
        options["mupen64plus-43screensize"] = Resolution([720, 960, 1080, 1200, 1440, 1680, 1920, 2160], 4, 3);
        options["mupen64plus-169screensize"] = Resolution([540, 720, 1080, 1440, 2160], 16, 9);
        var lines = options.Where(p => p.Key.StartsWith("mupen64plus-", StringComparison.Ordinal))
          .Select(p => $"{p.Key} = \"{p.Value}\"");
        File.WriteAllLines(dest + ".tmp", lines);
        File.Move(dest + ".tmp", dest, true);
        video.Add("global_core_options = \"true\"");
        video.Add("core_options_path = \"" + dest.Replace('\\', '/') + "\"");
    }
}
