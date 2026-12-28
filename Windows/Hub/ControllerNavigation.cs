using Microsoft.Win32;

// Windows converts gamepad input into navigation keys independently of Pad.
// Only the confirmed, fixed system operation needs administrator approval.
static class ControllerNavigation
{
    const string Key = @"SOFTWARE\Microsoft\Input\Settings\ControllerProcessor\ControllerToVKMapping";
    public static string Read()
    {
        if (Env.Test) return Env.Load("test-controller-nav.json").S("value") switch
        {
            "off" => "off",
            "on" => "on",
            "" => "default",
            _ => "unknown"
        };
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return "unknown";
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(Key);
            return key?.GetValue("Enabled") switch
            {
                null => "default",
                0 => "off",
                1 => "on",
                _ => "unknown"
            };
        }
        catch { return "unknown"; }
    }

    internal static ProcessStartInfo Command(JsonNode request, bool foreground, bool busy, string current)
    {
        if (!foreground || busy) throw new IOException("Return to the Guide after the current task finishes.");
        if (request["confirmed"] is not JsonValue flag || !flag.TryGetValue<bool>(out var confirmed) || !confirmed)
            throw new IOException("Confirm the change for all Windows users.");
        if (current is not ("on" or "off" or "default") || request.S("previous") != current)
            throw new IOException("Windows settings changed. Reopen the Guide and try again.");
        var target = request.S("key");
        if (target == current || target is not ("on" or "off" or "default"))
            throw new IOException("Choose a different navigation setting.");
        // Never elevate the WebView, Hub or Pad. No command text, paths or data
        // supplied by the page are passed to the system tool.
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "reg.exe"))
        {
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = Environment.SystemDirectory,
            WindowStyle = ProcessWindowStyle.Hidden,
            ArgumentList = { target == "default" ? "delete" : "add", @"HKLM\" + Key, "/v", "Enabled" }
        };
        if (target != "default")
        {
            foreach (var arg in new[] { "/t", "REG_DWORD", "/d", target == "off" ? "0" : "1" }) start.ArgumentList.Add(arg);
        }
        start.ArgumentList.Add("/f");
        return start;
    }

    public static async Task Apply(JsonNode request, bool foreground, bool busy)
    {
        var start = Command(request, foreground, busy, Read());
        var target = request.S("key");
        if (Env.Test)
        {
            Env.Save("test-controller-nav.json", new { value = target == "default" ? "" : target });
        }
        else
        {
            try
            {
                using var process = Process.Start(start) ?? throw new IOException("Windows could not open the approval prompt.");
                await process.WaitForExitAsync();
                if (process.ExitCode != 0) throw new IOException("Windows declined the change. Check administrator access.");
            }
            catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223)
            {
                throw new IOException("Canceled. Windows navigation is unchanged.");
            }
        }
        if (Read() != target) throw new IOException("Could not verify the Windows setting. Reopen the Guide to check.");
    }
}
