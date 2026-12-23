# Licenses & Donations on Windows

22 December 2026 · Windows source review

Open **Settings → About → Licenses & Donations**. The initial focus is **Bundled components**. Press Up for The Vibe Code Dad’s website and donation page, or Down to choose a project. Select the other group with Right then Select, or use a bumper. A or Enter opens the selected item. B or Escape goes back one level. In **Read notices**, Up and Down scroll the text.

## 1. What ships with the apps?

The [catalog](../Hub/Credits.json) follows the Windows inventory in `THIRD_PARTY.md`, the [build inputs](../Directory.Build.props) and the actual notice files. It has six bundled entries and 35 optional integrations. The creator’s links are separate. “Bundled” describes the standard Windows build. The user can build without SDL, and a source snapshot can omit the Linear artwork. The page does not scan the machine or report which products are installed.

| Component | Source checked | What the page shows offline |
| --- | --- | --- |
| Lucide and Feather | [Lucide license](https://lucide.dev/license) and [Feather MIT license](https://github.com/feathericons/feather/blob/main/LICENSE) | The original Lucide notice credits the Feather portions. The separate [Feather text](../ui/Feather-LICENSE.txt) supplies the complete MIT terms. |
| Roboto | [Google Fonts OFL](https://github.com/google/fonts/blob/main/ofl/roboto/OFL.txt) | [Font notice and SIL OFL 1.1](../ui/Roboto-LICENSE.txt) |
| Linear for ES-DE | [Theme](https://gitlab.com/es-de/emulationstation-de/-/tree/master/themes/linear-es-de) and [license](https://gitlab.com/es-de/emulationstation-de/-/blob/master/themes/linear-es-de/LICENSE) | The [MIT notice](../ui/platforms/Linear-LICENSE.txt) and [credits](../ui/platforms/Linear-CREDITS.md) for the supplied artwork, including ESonline and the adapted carousel icons |
| Microsoft Edge WebView2 | [SDK 1.0.3650.58](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3650.58/License) | [SDK license](../ui/WebView2-LICENSE.txt) and [third-party notices](../ui/WebView2-NOTICE.txt). The separately installed browser runtime has its own terms. |
| SDL2 | [SDL 2.32.10 zlib terms](https://github.com/libsdl-org/SDL/blob/release-2.32.10/LICENSE.txt) | The distribution’s `README-SDL.txt` beside the executables |

## 2. What stays separate?

[Grayjay Desktop](https://grayjay.app/desktop/) runs separately. Its upstream [Source First License 1.1](https://github.com/futo-org/Grayjay.Desktop/blob/master/LICENSE.md) does not establish a blanket license for plugins. The [plugin directory](https://plugins.grayjay.app/) supplied 21 public configurations including [YouTube](https://plugins.grayjay.app/Youtube/YoutubeConfig.json). The official [Crunchyroll](https://plugins.grayjay.app/Crunchyroll/CrunchyrollConfig.json) and [Niconico](https://plugins.grayjay.app/Niconico/NiconicoConfig.json) configurations supplied the other two. All 20 IDs in [GrayjayCatalog.cs](../Hub/GrayjayCatalog.cs) matched. Along with the three named sources in [Grayjay.cs](../Hub/Grayjay.cs), all [23 source plugins](../ui/Grayjay-plugins.txt) credit FUTO. None of the configurations specified a license or donation link. The upstream GitLab check presented a browser challenge, so individual revision terms remain unverified. No Grayjay software, account details or plugins are included.

ES-DE Frontend is separate from its theme. The optional group also covers connected services, media tools, selectable browsers, save backup and emulator integrations. Generic URLs, arbitrary user-installed games and media detected by title are outside this inventory. Provider terms and artwork rights can differ. See [SponsorBlock data](https://sponsor.ajay.app/database), [ScreenScraper’s source credits](https://www.screenscraper.fr/webapi2.php) and [Libretro Thumbnails credits](https://github.com/libretro-thumbnails/libretro-thumbnails#credits).

The [catalog](../ui/emulators.json) recognizes separately installed programs. Project links are informational. See [Recommended installs](recommended-installs.md) for the available downloads. [Core credits](../ui/Libretro-cores.txt) summarize the 25 Windows recommendations using [Libretro’s core information](https://github.com/libretro/libretro-core-info) and [license table](https://docs.libretro.com/development/licenses/). Check exact versions, especially [DuckStation](https://github.com/stenzek/duckstation/blob/v0.1-13173/LICENSE), PicoDrive, Genesis Plus GX and Snes9x. Optional downloads, rolling releases and the contents of any core archive still require separate rights review.

## 3. Which Donate buttons have first-party evidence?

The 19 buttons below open 18 distinct destinations. The [catalog](../Hub/Credits.json) holds the exact website, terms and support URLs. The official pages or repository funding records supplied the links. The review followed the links without initiating a payment. Some hosts refused automated HTTP requests, so their named destination pages were checked through the web reader. RPCS3 uses its verified repository because the project homepage blocked the check.

| Project and evidence | Destination |
| --- | --- |
| [The Vibe Code Dad](https://thevibecodedad.com/) links to `donate.html` | [Creator donation page](https://thevibecodedad.com/donate) after redirect. Support is for the creator’s work generally. |
| [Lucide](https://lucide.dev/) | [Sponsorship](https://lucide.dev/sponsor) |
| [Jellyfin FAQ](https://jellyfin.org/docs/general/faq/) | [Infrastructure fund](https://opencollective.com/jellyfin) |
| [SponsorBlock](https://sponsor.ajay.app/) | [Project donations](https://sponsor.ajay.app/donate/) |
| [SteamGridDB](https://www.steamgriddb.com/), [ScreenScraper](https://www.screenscraper.fr/) and [RetroAchievements](https://retroachievements.org/community/patreon-supporters) | [SteamGridDB](https://www.patreon.com/steamgriddb), [ScreenScraper](https://www.patreon.com/screenscraper) and [RetroAchievements](https://www.patreon.com/retroachievements) on Patreon |
| [Ludusavi maintainer](https://github.com/mtkennerly) | [GitHub Sponsors](https://github.com/sponsors/mtkennerly) identifies Ludusavi |
| [Mozilla](https://www.mozilla.org/en-US/) and [Vivaldi](https://vivaldi.com/) | [Mozilla Foundation](https://www.mozillafoundation.org/en/donate/) and [Vivaldi](https://vivaldi.com/donate/). Vivaldi may require sign-in. |
| [RetroArch](https://www.retroarch.com/) and [Libretro](https://www.libretro.com/) | [Shared Libretro fund](https://www.retroarch.com/donate.html) |
| [Flycast funding record](https://github.com/flyinghead/flycast/blob/v2.7/.github/FUNDING.yml) | [FlycastEmu](https://www.paypal.com/paypalme/FlycastEmu) |
| [mGBA](https://mgba.io/) and [PCSX2](https://pcsx2.net/) | [mGBA donations](https://mgba.io/donate.html) and [PCSX2 sponsorship](https://github.com/sponsors/PCSX2) |
| [RPCS3 funding record](https://github.com/RPCS3/rpcs3/blob/291ceaf049480e54ccd23936c05811ef90934062/.github/FUNDING.yml) | [Nekotekina](https://www.patreon.com/Nekotekina) |
| [shadPS4](https://shadps4.net/) and [Vita3K](https://vita3k.org/) | [shadPS4](https://ko-fi.com/shadps4) and [Vita3K](https://ko-fi.com/vita3k) on Ko-fi |
| [xemu](https://xemu.app/) | [Matt Borgerson](https://www.patreon.com/mborgerson) |

Paid editions, app purchases and unconfirmed sponsorships have no Donate button. The page only opens web pages. It handles no payment data.

## 4. How do navigation and external links work?

[The page](../ui/credits.js) uses the existing Settings dialog, buttons, focus styling and Back callbacks. Focus returns to the exact notice control, project, About entry and Settings opener. A late response cannot reopen a dismissed page. [The Windows host](../Hub/Credits.cs) accepts a project identifier and one of three actions. It resolves HTTPS URLs and notice paths exclusively from the embedded catalog. Notices render as plain text. The WebView keeps its origin checks and navigation restrictions. No additional profile state or settings are saved.

The review used [Grill with Docs](https://github.com/mattpocock/skills/blob/main/skills/engineering/grill-with-docs/SKILL.md), [Google engineering review](https://google.github.io/eng-practices/review/reviewer/looking-for.html), [TV navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv), [TV focus](https://developer.android.com/design/ui/tv/guides/styles/focus-system), [buttons](https://developer.android.com/design/ui/tv/guides/components/buttons), [keyboard focus](https://web.dev/learn/accessibility/focus) and [Microsoft’s WebView2 security guidance](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/security). Linux has a separate host and navigation module. Its dependency list and browser behavior need their own review before porting.

## 5. What was tested?

- [Edge and Playwright](../Tests/credits.test.cjs) passed at 1280 × 720 and 640 × 480. The tests cover both groups, every project, wrapped Settings tabs, simulated controller presses, bumpers, keyboard navigation, visible focus, scrolling, Select, Back and restoration. They also exercise failed catalog, notice and browser requests, delayed replies after cancellation and escaped notice text. The bridge is simulated and page requests stay local.
- [Native checks](../Tests/CreditChecks.cs) passed for 101 target mappings, 11 notice references and seven rejected requests. Feather appears on two entries. An additional clean-checkout run without SDL passed with ten references. The integrated .NET 10 build passed without compiler warnings. The built app reads the original texts. No live browser handoff, signed-in payment session or physical controller was exercised.

From Windows with the project SDK, Edge, Node and Playwright, use a fresh PowerShell session and a separate output folder.

```powershell
$env:VIBE_LAB = '1'
$out = Join-Path $env:TEMP ('vibe-credits-' + [guid]::NewGuid())
$env:VIBE_TEST_DATA = Join-Path $out 'profile'
dotnet build Tests/Tests.csproj -c Release -o $out
if ($LASTEXITCODE) { throw 'Build failed' }
dotnet "$out/VibeTests.dll" --credit-checks
if ($LASTEXITCODE) { throw 'Native checks failed' }
node Tests/credits.test.cjs
```

## 6. When should this change?

On any dependency, artwork, plugin, provider or installer change, compare the actual distribution with `THIRD_PARTY.md`, the catalog and the original notice files. Verify versions and licenses against first-party sources. Follow support links from those sources and check the final recipient. Remove unconfirmed targets and update the evidence here. Rebuild the host and UI together and rerun both tests. No publishing, staging, installation or release clearance is part of this review.
