using System.Text.RegularExpressions;

partial class Library
{
    // Change only recognisable filename conventions. Unknown tags can identify
    // a different game, disc, translation, hack or release and stay intact.
    static readonly Dictionary<string, string> RomRegions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["USA"] = "USA",
        ["U"] = "USA",
        ["US"] = "USA",
        ["United States"] = "USA",
        ["Japan"] = "Japan",
        ["J"] = "Japan",
        ["JP"] = "Japan",
        ["JPN"] = "Japan",
        ["Europe"] = "Europe",
        ["E"] = "Europe",
        ["EU"] = "Europe",
        ["EUR"] = "Europe",
        ["World"] = "World",
        ["W"] = "World",
        ["Australia"] = "Australia",
        ["AUS"] = "Australia",
        ["Korea"] = "Korea",
        ["KOR"] = "Korea",
        ["Canada"] = "Canada",
        ["Brazil"] = "Brazil",
        ["Asia"] = "Asia",
        ["China"] = "China",
        ["France"] = "France",
        ["Germany"] = "Germany",
        ["Italy"] = "Italy",
        ["Spain"] = "Spain",
        ["UK"] = "UK",
        ["Taiwan"] = "Taiwan"
    };
    static readonly HashSet<string> RomLanguages = new(
        "En Ja Fr De Es It Nl Pt Sv No Da Fi Zh Ko Ru Pl Tr Cs Hu El Ar Th Id Hi He ZH-Hans ZH-Hant".Split(' '),
        StringComparer.OrdinalIgnoreCase);

    public static string RomFileName(string original, bool keepRegion)
    {
        const RegexOptions ignoreCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        string ext = Path.GetExtension(original);
        string stem = Path.GetFileNameWithoutExtension(original);
        if (string.IsNullOrWhiteSpace(stem) || original != Path.GetFileName(original)) return original;
        string name = Regex.Replace(stem, @"[_\s]+", " ").Trim();
        if (ext.ToLowerInvariant() is ".nsp" or ".xci" or ".nsz" or ".xcz")
        {
            // A numbered add-on can have the same title as its base game.
            // Keep non-base identifiers intact, including update packages.
            var package = Regex.Matches(name, @"[\[(](0100[0-9a-f]{12})[\])]", ignoreCase);
            if (package.Count != Regex.Matches(name, @"0100[0-9a-f]{12}", ignoreCase).Count ||
                package.Count > 1 || package.Count == 1 && !package[0].Groups[1].Value.EndsWith("000")) return original;
            if (package.Count == 1)
            {
                name = name.Replace(package[0].Value, " ");
            }
            name = Regex.Replace(name, @"\s*\+?\s*\[v0\]", " ", ignoreCase);
            name = Regex.Replace(name, @"\s*\+?\s*\[(v[\d.]+(?:\+\d+DLC)?)\]", " ($1) ", ignoreCase);
            name = Regex.Replace(name, @"\((?:\d+(?:\.\d+)?\s*[GM]i?B)\)", " ", ignoreCase);
            name = Regex.Replace(name, @"\s+patched$", " (Patched)", ignoreCase);
        }
        // A number after release tags is normally a browser copy suffix.
        // A number in the actual title (e.g. 1942 or 007) is significant.
        name = Regex.Replace(name, @"(?<=[\]\)])\s+\([1-9]\d?\)$", "");
        name = Regex.Replace(name, @"\s+ap[ -]?(?:fix|patched)$", " (AP Fix)", ignoreCase);
        name = Regex.Replace(name, @"\(([^()]*)\)|\[([^\[\]]*)\]", m =>
        {
            var tag = (m.Groups[1].Success ? m.Groups[1] : m.Groups[2]).Value.Trim();
            if (tag == "!" || Regex.IsMatch(tag, @"^(?:CRC(?:32)?[ :]+)?[A-F\d]{8}$", ignoreCase) && m.Groups[2].Success)
                return " ";
            var parts = tag.Split(new[] { ',', '/', '+' }, StringSplitOptions.TrimEntries);
            if (parts.All(RomRegions.ContainsKey))
                return keepRegion ? " (" + string.Join(", ", parts.Select(p => RomRegions[p]).Distinct()) + ") " : " ";
            if (parts.All(RomLanguages.Contains)) return " ";
            if (Regex.IsMatch(tag, @"^rev\.?\s*[a-z0-9]+$", ignoreCase))
                return " (Rev " + Regex.Replace(tag, @"^rev\.?\s*", "", ignoreCase) + ") ";
            return " " + m.Value + " ";
        });
        name = Regex.Replace(name, @"\s+", " ").Trim();
        name = Regex.Replace(name, @"^([^()\[\]]+?),\s*The(?= - | \(| \[|$)", "The $1", ignoreCase);
        name = Regex.Replace(name, @"\bPok[eé]mon\b", "Pokémon", ignoreCase);
        name = Regex.Replace(name, @"^Pokémon - (?=(?:Emerald|Yellow|Red|Blue|Green|Gold|Silver|Crystal|Ruby|Sapphire|Fire ?Red|Leaf ?Green|Platinum|Diamond|Pearl|Heart ?Gold|Soul ?Silver|Black|White|X|Y|Omega Ruby|Alpha Sapphire|Sun|Moon)\b)", "Pokémon ", ignoreCase);
        foreach (var version in new[] { "FireRed", "LeafGreen", "HeartGold", "SoulSilver" })
            name = Regex.Replace(name, @"^Pokémon " + Regex.Replace(version, @"(?<=[a-z])(?=[A-Z])", @"\s*") + @"\b", "Pokémon " + version, ignoreCase);
        name = Regex.Replace(name, @"\bGOTY Edition\b", "Game of the Year Edition", ignoreCase);
        name = name.Trim();
        if (name.Length == 0 || name.Length + ext.Length > 255 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            !Regex.IsMatch(Regex.Replace(name, @"\([^()]*\)|\[[^\]]*\]", ""), @"[\p{L}\d]") ||
            Regex.IsMatch(name, @"^(?:CON|AUX|PRN|NUL|COM[0-9¹²³]|LPT[0-9¹²³]|CONIN\$|CONOUT\$)\s*(?:\.|$)", ignoreCase))
            return original;
        // Windows case-only changes need a temporary second path. Avoid that extra operation.
        return Locations.Same.Equals(original, name + ext) ? original : name + ext;
    }
}
