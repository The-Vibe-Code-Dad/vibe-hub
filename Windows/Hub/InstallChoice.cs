partial class Hub
{
    CancellationTokenSource? emulatorJob;
    async Task InstallChoice(Library source, Setup settings, JsonNode request, bool wizard)
    {
        string system = request.S("system"), id = request.S("game"), owner = currentPlayer;
        bool only = request.B("overrideOnly");
        if (working || checking || emulatorJob != null || owner == "") throw new IOException("Wait for the current operation to finish.");
        void Check()
        {
            if (owner != currentPlayer || sessions.Any(s => Owns(s) && s.game.platform == system))
                throw new IOException("Close games for this system before changing its emulator.");
            if (id != "" && (wizard || !source.games.TryGetValue(id, out var game) || game.platform != system || game.kind != "rom" ||
               !game.online || !File.Exists(game.path) || only != settings.overrides.ContainsKey(id)) || only && id == "")
                throw new IOException("The game or its settings changed. Try again.");
        }
        Check();
        using var stop = new CancellationTokenSource();
        emulatorJob = stop; working = true;
        try
        {
            string key = request.S("key");
            var picked = await Task.Run(() => source.Install(system, key, stop.Token, message =>
            {
                if (!IsDisposed) BeginInvoke(() => { if (emulatorJob == stop) Send(new { emulatorProgress = message }); });
            }));
            Check();
            if (!Library.Available(picked)) throw new IOException("Emulator or core unavailable. Scan again.");
            var next = Options(settings) with { players = new(settings.players), overrides = new(settings.overrides), controllerPresets = new(settings.controllerPresets) };
            if (only) next.overrides[id] = picked;
            else
            {
                next.players[system] = picked;
                if (EmulatorControls.Supports(system, picked)) next.controllerPresets!.TryAdd(system, true);
            }
            var snapshot = new Setup();
            Apply(snapshot, next);
            var choices = new Library { detected = new(source.detected) };
            await Task.Run(() => choices.RefreshEmulators(snapshot));
            stop.Token.ThrowIfCancellationRequested();
            Check();
            if (!wizard) { Env.Save(Preferences, next); checkpointChecks.Clear(); }
            Apply(settings, next);
            source.detected = choices.detected; source.suggestions = choices.suggestions;
            source.offers.Clear();
            foreach (var item in choices.offers) source.offers.Add(item.Key, item.Value);
        }
        finally { emulatorJob = null; working = false; }
    }
}
