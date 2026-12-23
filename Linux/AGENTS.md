# VibeHub and Vibe Pad agent instructions

## How to work on every task

Always use [Grill with Docs](https://github.com/mattpocock/skills/blob/main/skills/engineering/grill-with-docs/SKILL.md) and Google's current guidance for the work at hand. **Ask and answer the review questions yourself.** Apply this workflow even when the skill is unavailable. If you read these rules in several directories, do the review once per task.

1. **Understand the change.** Read the relevant code, tests, platform README, `GLOSSARY.md` and decisions in `docs/adr/`. Identify the user goal and what must keep working. Check both Windows and Linux for shared behavior.
2. **Work in rounds.** Start with the decisions that other answers depend on. For each question, give a recommended answer and check it against the code, documentation or a test. Follow up on contradictions and failure cases. Continue until the important questions are resolved or explicitly marked open.
3. **Check the source.** Consult Google's latest relevant official pages and link the ones that informed the decision. Use [engineering review guidance](https://google.github.io/eng-practices/review/reviewer/looking-for.html) for design, complexity and tests. Use [Material Design](https://m3.material.io/), [TV navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv), [focus](https://developer.android.com/design/ui/tv/guides/styles/focus-system), [buttons](https://developer.android.com/design/ui/tv/guides/components/buttons) and [web accessibility](https://web.dev/learn/accessibility/focus) as applicable. Respect desktop conventions and documented VibeHub behavior. Use the platform's own documentation for platform-specific APIs. If a source is unavailable, state what remains unverified.
4. **Verify the answer.** Test the affected path and a realistic failure or cancellation. For interface work, check controller and keyboard reachability, visible focus, Select, Back and focus restoration. For player data, check ownership, switching players and recovery after an interrupted save.
5. **Record the result.** Keep small answers brief. For substantial reviews, put numbered questions, answers, supporting evidence, test results and open issues in the affected platform's `docs/` and link the review in your response. Update the glossary when terminology changes. Record an architectural decision in `docs/adr/` when a consequential trade-off would be difficult to reverse and hard to understand later.

Resolve routine choices using evidence and state material assumptions. Ask the owner only when a decision genuinely needs their preference, missing information or authorization. Never treat a self-answer as permission to publish, delete data or accept licensing risk.

## Publishing rules

**Never upload emulators, ROMs or games to GitHub, even with a license.** This project rule applies to public and private repositories, forks, Git LFS, issues, pull requests, attachments, CI logs and artifacts, draft releases and published downloads.

Start every review on **HOLD**. Apply these rules before staging files, pushing commits or tags, or uploading anything. They apply to Windows, Linux, source and packaged builds. Never upload the whole workspace, an installed app folder or a private build.

### What stays local

- Exclude emulator source, binaries, cores and installers, ROMs, disc images, games, game assets, DLC, BIOS, firmware, decryption keys and patches containing game data. Do not embed these in tests, archives or installers, or add download links to unauthorized copies.
- Exclude personal libraries, saves, accounts, profile mappings, credentials, tokens, private launch helpers and PC-only integrations. Check screenshots, logs, paths and configuration files for private data.
- VibeHub may recognize and launch software the player supplies locally. Names, file extensions and launch commands for detection are allowed. Review any downloader separately, including its sources and what it installs.

### Grayjay Desktop is allowed under its license

VibeHub may connect to a separately installed Grayjay Desktop. Before forking, copying, modifying or distributing Grayjay, record the exact upstream revision and confirm that its license covers the intended use. [GitHub's fork feature](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/licensing-a-repository) alone does not grant redistribution rights.

If that revision uses FUTO's [Source First License 1.1](https://github.com/futo-org/Grayjay.Desktop/blob/master/LICENSE.md), check the full terms. In particular, use and modification must be noncommercial with no anticipated commercial application. Distribution must be free and noncommercial. Include the full license with every copy or portion, preserve all FUTO notices and payment functionality, and prominently disclose modifications. Review plugins, dependencies, branding and media rights separately. If the planned use falls outside the terms, obtain separate written permission or leave Grayjay code out.

### Checklist for people and agents

1. Inspect the proposed files, staged changes and every commit being sent, including older versions of deleted files, branches, tags, LFS objects and submodules. Ignore rules and file extensions alone are insufficient.
2. Inspect every outgoing asset, including generated source archives, embedded resources, installers and nested archives. Check the contents of ZIP, tar and Debian packages. If anything cannot be inspected, keep the upload on **HOLD**.
3. For each third-party component or asset, including tools, fonts, icons, artwork and music, record the source, exact version, license or written permission and intended use. Verify distribution rights and satisfy all applicable attribution, notice, modification and source-sharing obligations.
4. Record the reviewed commit, package hashes, rights evidence and any blocked paths locally. Report **HOLD** if anything is prohibited, unverified or missing. Exclude it from the outgoing files, rebuild affected packages and repeat the checks. Preserve the user's local originals. If material was already uploaded, alert the owner before changing shared history.
5. Report **PASS** only when every check is complete for the exact files being sent. Recheck after changes. A pass records this review only. Publishing still requires the owner's authorization.

Keep these rules in the root `AGENTS.md` of each source tree copied forward. This checklist reduces risk and cannot guarantee legal clearance.
