partial class Hub
{
    // Player paths come only from a local picker or the installed Windows clients.
    // No launch arguments or executable paths are accepted from a media tile.
    const string JellyfinFile = "jellyfin-player.json";
    GuideWindow? jellyfinWindow;
    static readonly string[] JellyfinNames = ["Jellyfin Desktop.exe", "JellyfinDesktop.exe", "JellyfinMediaPlayer.exe"];
    static bool IsJellyfinClient(string path) =>
     Path.IsPathFullyQualified(path) && !path.StartsWith(@"\\") &&
     JellyfinNames.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase) && File.Exists(path);
    static string? FindJellyfin()
    {
        var selected = Env.Load(JellyfinFile).S("client");
        if (IsJellyfinClient(selected)) return selected;
        if (Env.Test) return null;
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Jellyfin\Jellyfin Media Player");
        if (key?.GetValue("InstallFolder") is string folder)
        {
            var path = Path.Combine(folder, "JellyfinMediaPlayer.exe");
            if (IsJellyfinClient(path)) return path;
        }
        foreach (var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Path.Combine(Env.Local,"Programs")})
            foreach (var sub in new[] { @"Jellyfin\Jellyfin Media Player", "Jellyfin Desktop", "Jellyfin Media Player" })
                foreach (var name in JellyfinNames)
                {
                    var path = Path.Combine(root, sub, name);
                    if (IsJellyfinClient(path)) return path;
                }
        return null;
    }
    bool ChooseJellyfin()
    {
        using var file = new OpenFileDialog { Title = "Choose a trusted Jellyfin desktop player", Filter = "Jellyfin player|" + string.Join(";", JellyfinNames) };
        if (file.ShowDialog(this) != DialogResult.OK) return false;
        if (!IsJellyfinClient(file.FileName)) throw new IOException("Choose Jellyfin Media Player or Jellyfin Desktop on this PC.");
        Env.Save(JellyfinFile, new { client = file.FileName });
        return true;
    }
    static Process? RunningJellyfin(string exe)
    {
        Process? found = null;
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
        {
            try
            {
                if (found == null && string.Equals(p.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase) &&
                   GuideWindow.List().Any(w => w.Pid == p.Id)) found = p;
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            finally { if (p != found) p.Dispose(); }
        }
        return found;
    }
    async Task<object> OpenJellyfin()
    {
        if (HasMedia) { ShowMediaMenu(); throw new IOException("Close the active service before opening another."); }
        if (FindJellyfin() is not { } exe) return new { missing = true };
        bool pair = HasGuideGame();
        mediaOwner = currentPlayer;
        mediaLoading = true;
        try
        {
            if (pair) PrepareMediaPause();
            Env.Signal("HideBoard");
            if (!Env.Test) Env.Companion("Pad", true);
            var start = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe)! };
            start.ArgumentList.Add("--fullscreen");
            browser = RunningJellyfin(exe) ?? Process.Start(start) ?? throw new IOException("Couldn’t start Jellyfin.");
            scheme = "Standard"; mediaHost = ""; guideService = "Jellyfin";
            compactBrowser = closingMedia = false;
            for (int i = 0; i < 150; i++)
            {
                if (browser == null || browser.HasExited) throw new IOException("Jellyfin closed before the player opened.");
                // Qt and Windows can report a temporary helper as the main window.
                // Bind the visible player once and use that same handle for Guide and Close.
                foreach (var win in GuideWindow.List().Where(w => w.Pid == browser.Id))
                {
                    if (Native.IsIconic(win.H)) Native.Restore(win.H);
                    if (win.ReadyForPlay)
                    {
                        jellyfinWindow = win;
                        RegisterMedia(win.H); Native.Restore(win.H);
                        return new { engine = Path.GetFileName(exe).Equals("JellyfinMediaPlayer.exe", StringComparison.OrdinalIgnoreCase) ? "Jellyfin Media Player" : "Jellyfin Desktop" };
                    }
                }
                await Task.Delay(100);
            }
            throw new IOException("Jellyfin is still starting. Try the tile again when its window is ready.");
        }
        catch
        {
            jellyfinWindow = null; browser?.Dispose(); browser = null; mediaOwner = ""; throw;
        }
        finally
        {
            mediaLoading = false;
            if (!HasMedia && mediaTransfer != null) ReleaseOfflinePause();
        }
    }
}
