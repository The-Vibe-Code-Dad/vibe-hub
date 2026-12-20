// A caller must own the managed child and keep its session locked across this call.
static class RetroHandoff
{
    static (long size, long modified) Snapshot(string path)
    {
        var f = new FileInfo(path);
        return f.Exists && !f.Attributes.HasFlag(FileAttributes.ReparsePoint) ? (f.Length, f.LastWriteTimeUtc.Ticks) : (0, 0);
    }
    // A damaged slot or interrupted copy must never replace a good recovery file.
    public static void KeepPrevious(string slot)
    {
        var original = Snapshot(slot);
        if (original.size == 0 || !StateCheck.Valid(slot)) return;
        string temp = slot + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var input = new FileStream(slot, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output); output.Flush(true);
            }
            if (Snapshot(temp).size != original.size || Snapshot(slot) != original || !StateCheck.Valid(temp))
                throw new IOException("Checkpoint changed during backup. The previous copy is safe.");
            File.Move(temp, slot + ".previous", true);
        }
        finally { File.Delete(temp); }
    }
    static async Task<bool> WaitForState(string file, (long size, long modified) old, int attempts)
    {
        for (int i = 0; i < attempts; i++)
        {
            await Task.Delay(150);
            var now = Snapshot(file);
            if (now.size <= 0 || now == old) continue;
            await Task.Delay(400);
            if (now != Snapshot(file)) continue;
            string temp = file + ".handoff.tmp";
            try
            {
                using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    await input.CopyToAsync(output); output.Flush(true);
                }
                if (Snapshot(temp).size != now.size || Snapshot(file) != now || !StateCheck.Valid(temp)) continue;
                File.Move(temp, file + ".handoff", true);
                return true;
            }
            catch (IOException) { }
            finally { File.Delete(temp); }
        }
        return false;
    }
    public static async Task<bool> SaveAndExit(Process process, string slot, Func<bool> stillCurrent, Action? onSaved = null)
    {
        if (!stillCurrent() || process.HasExited) throw new IOException("The active player or game changed.");
        var before = Snapshot(slot);
        KeepPrevious(slot);
        for (int i = 0; i < 45 && !process.HasExited && RetroMenu.Window(process) == 0; i++) await Task.Delay(100);
        if (!stillCurrent() || !RetroMenu.Save(process))
            throw new IOException("RetroArch’s save menu is unavailable. Leave the game open and save in game.");
        bool ready = await WaitForState(slot, before, 34);
        if (!ready || !stillCurrent()) throw new IOException("No verified checkpoint. The game was not asked to close.");
        onSaved?.Invoke();
        if (!process.HasExited)
        {
            if (!RetroMenu.Close(process)) throw new IOException("Checkpoint saved. Quit in the game to finish switching.");
            using var timeout = new CancellationTokenSource(8500);
            try { await process.WaitForExitAsync(timeout.Token); } catch (OperationCanceledException) { throw new IOException("Checkpoint saved. The game is still open."); }
        }
        if (process.ExitCode != 0) throw new IOException("Game did not exit normally. A recovery checkpoint was retained.");
        if (!StateCheck.Valid(slot))
        {
            // A core may write the auto slot again while exiting. Keep the verified handoff usable.
            string temp = slot + ".repair";
            try
            {
                File.Copy(slot + ".handoff", temp, true);
                if (!StateCheck.Valid(temp)) throw new IOException("Recover the last checkpoint before continuing.");
                File.Move(temp, slot, true);
            }
            finally { File.Delete(temp); }
        }
        return true;
    }
}
