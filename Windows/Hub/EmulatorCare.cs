using System.Text.RegularExpressions;

record PreviousEmulator(Player player, bool automatic);
partial class Setup
{
    public Dictionary<string, bool> controllerPresets { get; set; } = new();
    public Dictionary<string, PreviousEmulator> previousEmulators { get; set; } = new();
}

record SetupItem(string system, string component, string title, string version, string source,
                 long size, bool core, bool rolling, Player? reuse, string note);
record CarePlan(string system, List<SetupItem> items, string[] manual, long bytes, Player? current,
                Player? defaults, bool available, bool matches, bool sameProgram, bool supported, bool automatic, PreviousEmulator? previous)
{
    public CarePlan Excluding(JsonArray? skipped)
    {
        if (skipped == null || skipped.Count == 0) return this;
        if (skipped.Count > items.Count || system != "") throw new IOException("Check the selected systems.");
        var names = skipped.Select(s => s?.GetValue<string>()).ToHashSet();
        var included = items.Where(i => !names.Contains(i.system)).ToList();
        if (included.Count == 0 || included.Count + skipped.Count != items.Count)
            throw new IOException("Select at least one available system.");
        return this with { items = included };
    }

    public string Key(string owner, bool wizard) => Library.Id(JsonSerializer.Serialize(new { owner, wizard, plan = this }));
}

partial class Library
{
    static string? SelectedCore(Player player)
    {
        var match = Regex.Match(player.args, "(?:^|\\s)(?:-L|--libretro)\\s+(?:\"([^\"]+)\"|(\\S+))");
        if (!match.Success) return null;
        string file = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
        try { return Path.GetFullPath(file, Path.GetDirectoryName(player.exe)!); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException) { return null; }
    }

    internal static Player? DefaultPlayer(string system, Player player)
    {
        if (!rules.Value.TryGetValue(Path.GetFileName(player.exe), out var rule)) return null;
        if (rule.name != "RetroArch")
            return rule.systems.Contains(system) ? new(player.exe, rule.args) : null;
        string? core = SelectedCore(player);
        if (core == null || !catalog.Value.cores.TryGetValue(system, out var cores) ||
            !cores.Any(c => Locations.Same.Equals(c + "_libretro.dll", Path.GetFileName(core)))) return null;
        return new(player.exe, "-L \"" + core + "\" \"{rom}\"");
    }

    internal static Player UpdatedPlayer(Player current, Player replacement)
    {
        if (!Path.GetFileName(current.exe).Equals("retroarch.exe", StringComparison.OrdinalIgnoreCase))
            return replacement with { args = current.args };
        // Keep custom switches, replacing only the original core argument.
        var core = SelectedCore(replacement) ?? throw new IOException("Missing replacement core.");
        var argument = new Regex("(?<prefix>^|\\s)(?:-L|--libretro)\\s+(?:\"[^\"]+\"|\\S+)");
        if (argument.Matches(current.args).Count != 1) throw new IOException("Review the custom core arguments before updating.");
        string args = argument.Replace(current.args, m => m.Groups["prefix"].Value + "-L \"" + core + "\"", 1);
        return replacement with { args = args };
    }

    // A filename or a detected shortcut is insufficient to make an unattended choice.
    internal CarePlan PlanEmulators(Setup settings, string system, CancellationToken stop)
    {
        var cat = catalog.Value;
        var b = cat.packages;
        var verified = new Dictionary<(string, string), bool>();
        bool Exact(string file, string expected)
        {
            if (!verified.TryGetValue((file, expected), out bool ok))
                verified[(file, expected)] = ok = expected.Length == 64 && EmulatorInstall.Matches(file, expected);
            return ok;
        }
        bool bulk = system == "";
        if (!bulk && !Platforms.Contains(system)) throw new IOException("Choose a system.");
        string[] targets = bulk ? games.Values.Where(g => g.kind == "rom" && g.online &&
            !settings.players.ContainsKey(g.platform) && !settings.overrides.ContainsKey(g.id))
            .Select(g => g.platform).Distinct().Order().ToArray() : [system];
        var current = settings.players.GetValueOrDefault(system);
        bool available = current != null && Available(current);
        bool matches = false, sameProgram = false;
        List<SetupItem> items = [];
        List<string> manual = [];
        foreach (string target in targets)
        {
            stop.ThrowIfCancellationRequested();
            if (!cat.recommended.TryGetValue(target, out var component)) { manual.Add(target); continue; }
            var portable = b.portable.GetValueOrDefault(component);
            var core = b.cores.GetValueOrDefault(component);
            bool dolphin = component == "Dolphin";
            if (core == null && !dolphin && portable == null) throw new IOException("Check the emulator catalog.");
            string version = portable?.tag ?? (dolphin ? "2609b" : "1.22.2");
            string source = portable?.repo ?? (dolphin ? "dolphin-emu.org" : "buildbot.libretro.com");
            string title = core != null ? "RetroArch · " + core.name : component;
            string hash = portable?.exe ?? (dolphin ? b.dolphin : b.retroarch).exe;
            bool Verified(Player p) => Exact(p.exe, hash) && (core == null ||
                SelectedCore(p) is string file && Exact(file, core.sha256));
            if (current != null)
            {
                sameProgram = rules.Value.GetValueOrDefault(Path.GetFileName(current.exe))?.name ==
                    (core != null ? "RetroArch" : component);
                if (core != null && sameProgram)
                    sameProgram = Locations.Same.Equals(Path.GetFileName(SelectedCore(current)), component + "_libretro.dll");
                matches = sameProgram && available && Verified(current);
            }
            Player? reuse = null;
            if (bulk)
            {
                foreach (var choice in suggestions.GetValueOrDefault(target) ?? [])
                    if (choice is { recommended: true, installed: true, player: { } p } && Verified(p) && Available(p))
                    { reuse = p; break; }
            }
            string note = portable?.note ?? (dolphin ? "Requires VC++ x64" :
                core?.loadTested == false ? "File verification only" : "Core load checked");
            items.Add(new(target, component, title, version, source, portable?.size ?? (dolphin ? b.dolphin.size : 0),
                          core != null, portable?.rolling == true, reuse, note));
        }
        var downloads = items.Where(i => i.reuse == null).DistinctBy(i => i.component).ToArray();
        long bytes = downloads.Sum(i => i.size);
        if (downloads.Any(i => i.core)) bytes += b.retroarch.size + b.bundle.size;
        return new(system, items, manual.ToArray(), bytes, current,
            available ? DefaultPlayer(system, current!) : null, available, matches, sameProgram,
            current != null && EmulatorControls.Supports(system, current),
            settings.controllerPresets.GetValueOrDefault(system), settings.previousEmulators.GetValueOrDefault(system));
    }

    // A repair never overwrites a shared binary, portable save or a previous player's configuration.
    internal static async Task<Dictionary<string, Player>> PrepareEmulators(CarePlan plan, CancellationToken stop,
        Action<string> progress, Func<InstallPlan, Guid?, Task<Player>>? installer = null)
    {
        var packages = catalog.Value.packages;
        var builds = new Dictionary<string, Player>(StringComparer.Ordinal);
        var selected = new Dictionary<string, Player>();
        Guid? copy = plan.system == "" ? null : Guid.NewGuid();
        if (copy == null)
        {
            // Keep a damaged or unrecognized existing installation intact.
            foreach (var item in plan.items.Where(i => i.reuse == null).DistinctBy(i => i.component))
            {
                stop.ThrowIfCancellationRequested();
                var portable = packages.portable.GetValueOrDefault(item.component);
                string exe = portable?.ProgramPath(item.component) ?? EmulatorInstall.App(!item.core);
                if ((Directory.Exists(Path.GetDirectoryName(exe)) &&
                     (portable != null || !EmulatorInstall.Matches(exe, (item.core ? packages.retroarch : packages.dolphin).exe))) ||
                    (item.core && File.Exists(EmulatorInstall.Core(item.component)) &&
                     !EmulatorInstall.Matches(EmulatorInstall.Core(item.component), packages.cores[item.component].sha256)))
                { copy = Guid.NewGuid(); break; }
            }
        }
        foreach (var item in plan.items)
        {
            stop.ThrowIfCancellationRequested();
            var player = item.reuse;
            if (player == null && !builds.TryGetValue(item.component, out player))
            {
                var app = packages.portable.GetValueOrDefault(item.component);
                var offer = new InstallPlan(item.system, item.component, null, false, false, app?.sha256 ?? "");
                void Report(string label) => progress($"{selected.Count + 1} of {plan.items.Count} · {item.title} · {label}");
                Report("Checking files…");
                player = installer == null ? await EmulatorInstall.Install(offer, packages, stop, Report, copy: copy)
                                           : await installer(offer, copy);
                builds[item.component] = player;
            }
            stop.ThrowIfCancellationRequested();
            if (!Available(player)) throw new IOException("Program or core unavailable for " + item.system + ". Try again.");
            selected.Add(item.system, player);
        }
        return selected;
    }
}

partial class Hub
{
    async Task<object?> EmulatorCare(JsonNode request)
    {
        bool wizard = request.B("wizard");
        string system = request.S("system"), cmd = request.S("cmd"), owner = currentPlayer;
        var settings = wizard ? draft : cfg;
        var source = wizard ? preview : lib;
        if (settings == null || source == null || source.fromCatalog || wizard != (draft != null) ||
            source.suggestions.Count == 0 || working || checking || emulatorJob != null || owner == "" ||
            wizard && system != "") throw new IOException("Finish scanning and open emulator setup again.");
        void Check()
        {
            if (owner != currentPlayer || settings != (wizard ? draft : cfg) || source != (wizard ? preview : lib) ||
                switching || installing || IsDisposed || Disposing) throw new IOException("The library changed. Review setup again.");
            if (cmd != "review" && sessions.Any(s => s.game.kind == "rom" && (system == "" || s.game.platform == system)))
                throw new IOException("Close the affected games before changing their emulator.");
        }
        Check();
        using var job = new CancellationTokenSource();
        emulatorJob = job;
        working = true;
        var token = job.Token;
        try
        {
            var plan = await Task.Run(() => source.PlanEmulators(settings, system, token));
            token.ThrowIfCancellationRequested();
            Check();
            string key = plan.Key(owner, wizard);
            if (cmd == "review") return new { plan, key };
            if (key != request.S("key")) throw new IOException("The setup changed. Review it again.");
            if (cmd == "setup")
            {
                if (request["skip"] is not JsonArray skip) throw new IOException("Review the selected systems.");
                plan = plan.Excluding(skip);
            }
            var next = Options(settings) with
            {
                players = new(settings.players),
                controllerPresets = new(settings.controllerPresets),
                previousEmulators = new(settings.previousEmulators)
            };
            var controls = next.controllerPresets!;
            if (plan.current != null && cmd is not ("controls" or "undo"))
                next.previousEmulators![system] = new(plan.current, plan.automatic);
            switch (cmd)
            {
                case "setup" when system == "" && plan.items.Count > 0:
                case "update" when system != "" && plan.items.Count == 1 && (!plan.matches || plan.items[0].rolling):
                case "repair" when plan.sameProgram && plan.items.Count == 1:
                    var choices = await Task.Run(() => Library.PrepareEmulators(plan, token, message =>
                    {
                        if (!IsDisposed) BeginInvoke(() => { if (emulatorJob == job) Send(new { emulatorProgress = message }); });
                    }));
                    foreach (var (name, player) in choices)
                    {
                        next.players[name] = cmd == "update" && plan.sameProgram && plan.current != null
                            ? Library.UpdatedPlayer(plan.current, player) : player;
                        if (EmulatorControls.Supports(name, player)) controls.TryAdd(name, true);
                    }
                    break;
                case "controls" when plan.supported:
                    controls[system] = !plan.automatic;
                    break;
                case "reset" when plan.defaults != null:
                    next.players[system] = plan.defaults;
                    controls[system] = plan.supported;
                    break;
                case "undo" when plan.previous != null:
                    next.players[system] = plan.previous.player;
                    controls[system] = plan.previous.automatic;
                    next.previousEmulators!.Remove(system);
                    break;
                default: throw new IOException("Review this system's available actions again.");
            }
            var snapshot = new Setup();
            Apply(snapshot, next);
            var updated = new Library { detected = new(source.detected), cancellation = token };
            await Task.Run(() =>
            {
                foreach (var player in next.players.Values)
                    if (!updated.detected.Any(d => Locations.Same.Equals(d.path, player.exe)) && Library.Available(player))
                        updated.detected.Add(new(Path.GetFileNameWithoutExtension(player.exe), player.exe, true));
                updated.RefreshEmulators(snapshot);
            });
            token.ThrowIfCancellationRequested();
            Check();
            if (cmd is "setup" or "update" or "repair" &&
                plan.items.Any(i => !Library.Available(next.players[i.system])))
                throw new IOException("An emulator or core changed before setup finished. Review it again.");
            if (!wizard) Env.Save(Preferences, next);
            Apply(settings, next);
            checkpointChecks.Clear();
            source.detected = updated.detected;
            source.suggestions = updated.suggestions;
            source.offers.Clear();
            foreach (var pair in updated.offers) source.offers.Add(pair.Key, pair.Value);
            return wizard ? new { cfg = settings.ForDisplay(), source.suggestions, apps = source.detected } : LibraryView(lib);
        }
        catch (OperationCanceledException) when (job.IsCancellationRequested) { return null; }
        finally { emulatorJob = null; working = false; }
    }
}
