using System.IO.Compression;
using System.Text.RegularExpressions;

// Only upgrade files owned by the application. A portable install may share
// its folder with unrelated items, local saves, tools or other applications.
static class UpdateInstaller
{
    static readonly string[] Required = [
     "VERSION",
        "VibeHub.exe",
        "VibeHub.dll",
        "VibeHub.runtimeconfig.json",
        "VibeHub.deps.json",
        "VibePad.exe",
        "VibePad.dll",
        "VibePad.runtimeconfig.json",
        "VibePad.deps.json",
        "ui/hub.html",
        "ui/pad.html",
        "ui/hub.js",
        "ui/pad.js",
        "ui/system.js",
        "ui/emulators.json",
        "Microsoft.Web.WebView2.Core.dll",
        "Microsoft.Web.WebView2.WinForms.dll",
        "WebView2Loader.dll"
    ];
    static bool Owned(string name) =>
     Required.Contains(name) || name is "README.md" or "Quick start.md" or "CHANGELOG.md" or "GLOSSARY.md" or
      "REVISION" or "Microsoft.Windows.SDK.NET.dll" or "WinRT.Runtime.dll" or "linux/README.md" or
      "SDL2.dll" or "README-SDL.txt" or
      "runtimes/win-x64/native/WebView2Loader.dll" or "Tools/Ludusavi/ludusavi.exe" or "Tools/Ludusavi/LICENSE.txt" ||
     Regex.IsMatch(name, @"\A(Microsoft\.Web\.WebView2\.(Core|WinForms|Wpf)\.(dll|xml)|docs/(adr/)?[\w.-]+\.md|ui/(platforms/)?[\w.-]+\.(css|js|json|html|png|webp|ico|woff2|txt|md|svg))\z");

    static string Target(string root, string name)
    {
        if (!Owned(name)) throw new InvalidDataException("Unexpected file in update package.");
        string file = root;
        foreach (var part in name.Split('/'))
        {
            file = Path.Combine(file, part);
            if ((File.Exists(file) || Directory.Exists(file)) && File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("A linked file or folder prevents this update.");
        }
        return file;
    }
    public static void Extract(string zip, string staging, string version)
    {
        using var archive = ZipFile.OpenRead(zip);
        if (archive.Entries.Count > 2000) throw new InvalidDataException("Too many files in update.");
        long total = 0;
        foreach (var entry in archive.Entries)
        {
            if (entry.FullName.EndsWith('/') && entry.Length == 0) continue;
            if (entry.Length > 128 * 1024 * 1024 || (total += entry.Length) > 512 * 1024 * 1024) throw new InvalidDataException("Update package is too large.");
            string dest = Target(staging, entry.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            entry.ExtractToFile(dest);
        }
        if (Required.Any(n => !File.Exists(Path.Combine(staging, n))) || File.ReadAllText(Path.Combine(staging, "VERSION")).Trim() != version ||
           new[] { "VibeHub.exe", "VibeHub.dll", "VibePad.exe", "VibePad.dll" }.Any(n => FileVersionInfo.GetVersionInfo(Path.Combine(staging, n)).ProductVersion?.Split('+')[0] != version))
            throw new InvalidDataException("The package is incomplete or has the wrong version.");
    }

    // Keep originals on the same volume and reverse the completed operations if
    // any replacement (or the initial launch of the new executable) fails.
    public static void ReplaceFiles(string root, string staging, string backup, Action launch)
    {
        var changes = new Stack<(string file, string? previous)>();
        try
        {
            foreach (string item in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories).ToArray())
            {
                string name = Path.GetRelativePath(staging, item).Replace('\\', '/');
                string dest = Target(root, name);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                string? previous = null;
                if (File.Exists(dest))
                {
                    previous = Path.Combine(backup, name);
                    Directory.CreateDirectory(Path.GetDirectoryName(previous)!);
                    File.Replace(item, dest, previous);
                }
                else File.Move(item, dest);
                changes.Push((dest, previous));
            }
            launch();
        }
        catch
        {
            var failures = new List<Exception>();
            foreach (var (file, previous) in changes)
            {
                try
                {
                    if (previous != null) File.Move(previous, file, true);
                    else File.Delete(file);
                }
                catch (Exception ex) { failures.Add(ex); }
            }
            if (failures.Count > 0) throw new AggregateException("Recovery needed. Previous files are in " + backup, failures);
            throw;
        }
    }

    // A copy of the running version finishes the swap after Hub and Pad have
    // stopped. The bridge never supplies a destination, executable or URL.
    public static async Task Start(string workspace)
    {
        foreach (string name in new[]{"VibeHub.exe","VibeHub.dll","VibeHub.deps.json","VibeHub.runtimeconfig.json",
    "Microsoft.Web.WebView2.Core.dll","Microsoft.Web.WebView2.WinForms.dll"})
            File.Copy(Path.Combine(Env.Root, name), Path.Combine(workspace, name));
        using var ready = new EventWaitHandle(false, EventResetMode.AutoReset, Env.Name(Path.GetFileName(workspace)));
        var start = new ProcessStartInfo(Path.Combine(workspace, "VibeHub.exe"))
        {
            WorkingDirectory = workspace,
            UseShellExecute = false,
            ArgumentList = { "--apply-update", Environment.ProcessId.ToString() }
        };
        using var worker = Process.Start(start) ?? throw new IOException("Could not start the updater.");
        if (!await Task.Run(() => ready.WaitOne(10000))) throw new IOException("The updater could not start. Please try again.");
    }

    public static void Run(int pid)
    {
        var work = new DirectoryInfo(Env.Root);
        if (!Regex.IsMatch(work.Name, @"\A\.vibe-update-[0-9a-f]{32}\z") || work.Parent == null) return;
        string root = work.Parent.FullName, exe = Path.Combine(root, "VibeHub.exe");
        try
        {
            using var hub = Process.GetProcessById(pid);
            if (!string.Equals(hub.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase) || !Env.Signal(work.Name)) return;
            if (!hub.WaitForExit(30000)) throw new IOException("Exit VibeHub and retry.");
        }
        catch (Exception ex) { Env.Log(ex); return; }
        void Launch()
        {
            using var launched = Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = root, UseShellExecute = false }) ?? throw new IOException("Restart VibeHub manually.");
        }
        try
        {
            foreach (var pad in Process.GetProcessesByName("VibePad")) using (pad)
                {
                    if (pad.SessionId != Process.GetCurrentProcess().SessionId || pad.HasExited ||
                       !string.Equals(pad.MainModule?.FileName, Path.Combine(root, "VibePad.exe"), StringComparison.OrdinalIgnoreCase)) continue;
                    Env.Signal("UpdatePad" + pad.Id);
                    if (!pad.WaitForExit(12000)) throw new IOException("Exit Vibe Pad from the tray and retry.");
                }
            ReplaceFiles(root, Path.Combine(work.FullName, "new"), Path.Combine(work.FullName, "previous"), Launch);
        }
        catch (Exception ex)
        {
            Env.Log(ex);
            MessageBox.Show(ex.Message, "VibeHub update failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (ex is not AggregateException) try { Launch(); } catch (Exception error) { Env.Log(error); }
        }
    }
}
