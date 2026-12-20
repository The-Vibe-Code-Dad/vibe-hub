partial class Hub
{
    // Use the test host's empty window on a private desktop. No installed applications or accounts.
    async Task CheckJellyfin(string player)
    {
        currentPlayer = player;
        var request = JsonSerializer.SerializeToNode(new { profile = player, owner = player, mode = "Jellyfin", url = "https://example.invalid/", exe = Environment.ProcessPath })!;
        var missing = JsonSerializer.SerializeToNode(await Request("openMedia", request));
        Expect(missing.B("missing") && !HasMedia, "Missing player does not use a URL or executable from the profile");
        Expect(!IsJellyfinClient(Environment.ProcessPath!) && !IsJellyfinClient("jellyfin.exe"), "Decline unrelated executables and server");
        var app = Path.Combine(Env.Root, "JellyfinMediaPlayer.exe");
        File.Copy(Environment.ProcessPath!, app);
        try
        {
            Env.Save(JellyfinFile, new { client = app });
            var reply = JsonSerializer.SerializeToNode(await Request("openMedia", request));
            DiscoverVideo();
            Expect(reply.S("engine") == "Jellyfin Media Player" && HasMedia && stream == null && features == null &&
             browser is { HasExited: false } && guideVideo?.Pid == browser.Id && mediaHwnd == guideVideo.H && guideVideo.Title == "Fixture window" &&
             MediaKeys.Scheme(mediaHwnd) == "Standard", "Full-screen flag, native media window, Guide identity and pad controls");
            using var again = RunningJellyfin(app);
            Expect(again != null && again.Id == browser!.Id, "Reopen targets the existing player");
            WatchMedia();
            await Request("mediaCommand", JsonSerializer.SerializeToNode(new { profile = player, command = "stop" })!);
            for (int i = 0; i < 80 && HasMedia; i++) { await Task.Delay(60); WatchMedia(); }
            Expect(!HasMedia && mediaHwnd == 0 && mediaMarker == null && jellyfinWindow == null, "Player close releases media controls");
        }
        finally
        {
            if (browser is { HasExited: false }) browser.CloseMainWindow();
            for (int i = 0; i < 65; i++) try { File.Delete(app); break; } catch (UnauthorizedAccessException) { await Task.Delay(500); }
        }
    }
}
