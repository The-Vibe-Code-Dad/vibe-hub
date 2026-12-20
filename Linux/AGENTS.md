# VibeHub and Vibe Pad publishing rules

**Never upload emulators, ROMs or games to GitHub, even with a license.** This project rule applies to public and private repositories, forks, Git LFS, issues, pull requests, attachments, CI logs and artifacts, draft releases and published downloads.

Start every review on **HOLD**. Apply these rules before staging files, pushing commits or tags, or uploading anything. They apply to Windows, Linux, source and packaged builds. Never upload the whole workspace, an installed app folder or a private build.

## What stays local

- Exclude emulator source, binaries, cores and installers, ROMs, disc images, games, game assets, DLC, BIOS, firmware, decryption keys and patches containing game data. Do not embed these in tests, archives or installers, or add download links to unauthorized copies.
- Exclude personal libraries, saves, accounts, profile mappings, credentials, tokens, private launch helpers and PC-only integrations. Check screenshots, logs, paths and configuration files for private data.
- VibeHub may recognize and launch software the player supplies locally. Names, file extensions and launch commands for detection are allowed. Review any downloader separately, including its sources and what it installs.

## Grayjay Desktop is allowed under its license

VibeHub may connect to a separately installed Grayjay Desktop. Before forking, copying, modifying or distributing Grayjay, record the exact upstream revision and confirm that its license covers the intended use. [GitHub's fork feature](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/licensing-a-repository) alone does not grant redistribution rights.

If that revision uses FUTO's [Source First License 1.1](https://github.com/futo-org/Grayjay.Desktop/blob/master/LICENSE.md), check the full terms. In particular, use and modification must be noncommercial with no anticipated commercial application. Distribution must be free and noncommercial. Include the full license with every copy or portion, preserve all FUTO notices and payment functionality, and prominently disclose modifications. Review plugins, dependencies, branding and media rights separately. If the planned use falls outside the terms, obtain separate written permission or leave Grayjay code out.

## Checklist for people and agents

1. Inspect the proposed files, staged changes and every commit being sent, including older versions of deleted files, branches, tags, LFS objects and submodules. Ignore rules and file extensions alone are insufficient.
2. Inspect every outgoing asset, including generated source archives, embedded resources, installers and nested archives. Check the contents of ZIP, tar and Debian packages. If anything cannot be inspected, keep the upload on **HOLD**.
3. For each third-party component or asset, including tools, fonts, icons, artwork and music, record the source, exact version, license or written permission and intended use. Verify distribution rights and satisfy all applicable attribution, notice, modification and source-sharing obligations.
4. Record the reviewed commit, package hashes, rights evidence and any blocked paths locally. Report **HOLD** if anything is prohibited, unverified or missing. Exclude it from the outgoing files, rebuild affected packages and repeat the checks. Preserve the user's local originals. If material was already uploaded, alert the owner before changing shared history.
5. Report **PASS** only when every check is complete for the exact files being sent. Recheck after changes. A pass records this review only. Publishing still requires the owner's authorization.

Keep these rules in the root `AGENTS.md` of each source tree copied forward. This checklist reduces risk and cannot guarantee legal clearance.
