using System.Net.Http;

partial class Hub
{
    GitHubUpdate? offered;
    bool checking, installing;

    async Task<object> CheckUpdate()
    {
        if (checking) throw new IOException("An update check is already running.");
        checking = true; offered = null;
        try
        {
            offered = await GitHubUpdate.Check();
            return offered.Status();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new IOException("Couldn’t reach GitHub. Check your connection and try again.", e);
        }
        finally { checking = false; }
    }

    void EnsureIdle()
    {
        if (sessions.Count != 0 || working || backupGate.CurrentCount == 0 || draft != null)
            throw new IOException("Finish running games, setup, scans and backups before updating.");
    }

    async Task<object> InstallUpdate(string version)
    {
        var release = offered;
        if (release == null || !release.Available || release.VersionName != version)
            throw new IOException("Check for updates again before installing.");
        EnsureIdle();
        installing = true;
        bool handedOff = false;
        string work = Path.Combine(Env.Root, ".vibe-update-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(work);
            string zip = Path.Combine(work, "release.zip");
            await release.Download(zip, new Progress<int>(percent => Send(new { updateProgress = percent })));
            await Task.Run(() => UpdateInstaller.Extract(zip, Path.Combine(work, "new"), version));
            File.Delete(zip);
            EnsureIdle();
            await UpdateInstaller.Start(work);
            handedOff = true;
            BeginInvoke(() => { trayExit = true; Close(); });
            return true;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new IOException("The download was interrupted. Check your connection and retry.", e);
        }
        catch (UnauthorizedAccessException e)
        {
            throw new IOException("VibeHub needs a writable application folder. Download the ZIP from GitHub to update manually.", e);
        }
        finally
        {
            if (!handedOff)
            {
                installing = false;
                try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch (Exception e) { Env.Log(e); }
            }
        }
    }
}
