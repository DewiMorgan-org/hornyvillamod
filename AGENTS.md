# Working on Villa Tools

Keep the canonical checkout on main. Do development, builds, staging, and clean-archive verification in a separate session worktree on its own branch. Paths such as `bin/staged` below are relative to that worktree. Supply `GameDir` explicitly or use a worktree-local `Game.local.props`; keep settings and generated output out of the canonical checkout. Preserve any other session's work and coordinate linked worktree branches before switching them.

- Check Git status and fetch the latest main before editing and before committing when a remote exists. Preserve other contributors’ changes.
- Keep the game and reference sources read-only. Build against the installed assemblies using GameDir.
- Restrict rows, search, tooltips, media and exports to player-visible content. Show aggregate counts for undiscovered entries.
- Build Debug and Release, run every PowerShell test in a fresh process, review the staged diff, and verify the installed DLL hash after deployment.
- Keep game libraries, generated files, logs, local settings and personal data out of Git. Back up the installed DLL outside the plugins directory before replacing it.

## Licensing and assets

Keep original contributions under CC0-1.0. Check provenance before committing. Do not bundle third-party assets, even with permission. Keep game art, audio, fonts, decompiled source and libraries out of Git and releases. Load assets from the local installation. Review embedded resources and release files as well as the source diff.

## Stage it

### Sync before staging

After fetching main and before feature work, review the changes since the last synchronization with any maintained downstream edition. Use the maintainer's separate sync log. Check the recorded base is an ancestor of the source tip and inspect first-parent changes, including merge resolutions. Review only released or explicitly approved source work. If a checkpoint is missing, audit from the last known common release.

Import relevant shared fixes as independent, public-safe edits with tests. Keep the public checkout isolated. Never fetch downstream history into it, merge a downstream branch, copy a whole tree, or publish internal identifiers, links or release settings. Check the entire proposed public history and tracked assets for accidental disclosure, and retest visibility, exports and installation. Record decisions, deferrals, source revision and destination revision in the separate log. Advance the checkpoint only after the destination has merged. Recheck both tips before committing and restage if relevant changes arrived.

### Build and review

1. Check status and fetch origin/main before editing. Start a topic branch from current main. Preserve existing work. Review the changes, bump the plugin and project version together, and build Debug and Release. Run all offline tests in fresh processes and the opt-in analyzer build. Resolve actionable findings.
2. Review the staged diff and run `.github/Check-Source.ps1`. Fetch main again before committing. Integrate any new work, repeat checks and never force-push. Commit and push only the topic branch. Keep main, tags and releases unchanged.
3. Rebuild from a clean archive of the exact commit and compare SHA-256. Store the verified DLL under `bin/staged/<full HEAD SHA>/HornyVillaPatches.dll` and its bare uppercase SHA-256 in the adjacent `.dll.sha256` file.
4. Open a same-repository PR to main with a summary and a test plan. For release candidates, include the uppercase **DLL SHA-256** on its own line following that bold label, separated by a space and enclosed in backticks. Documentation and tooling PRs need no DLL, installation, version bump or release. Wait for GitHub source and CodeQL checks. Use free local review tools when hosted quotas run out. Resolve findings and repeat staging for each revision.
   Use the assigned development account for commits, pushes and PRs. Verify the active login before writing. A different collaborator with write access must approve the current revision in GitHub after review and any applicable manual tests. A new push needs fresh approval. Never approve your own work through another account.
5. Before opening the PR in a browser, check the latest review summaries, inline comments and all pages of review threads, including outdated threads. For every open CodeRabbit finding, verify it against the current code. Fix and test valid issues, then resolve addressed threads. Resolve false positives with a reason. If a decision belongs to the owner, reply in that thread with the evidence, tradeoff and decision needed, leave it open and list it in the handoff. Recheck after the last push. Never leave an unexplained open review thread. An intentional skip or rate limit is distinct from a completed review.
6. With the game closed, run `pwsh -File tools/Install-Staged.ps1 -GameDir <game-folder>` to back up and replace only the DLL and verify the installed hash. Open the PR in Firefox or Chrome for testing. Stop. Leave the review decision to the independent reviewer under Files changed → Review changes → Approve.

### Installer checks

For release candidates, build `VillaToolsSetup.exe` using `pwsh -File Setup/Build.ps1` after the Release DLL. Compare the installer SHA-256 with the clean archive rebuild, store both it and its checksum beside the staged DLL, and run the isolated installer checks with `-TestDownloads online`. Verify the installer download URL and digest. Test Gallery with the minimum supported viewer and a newer one, and verify Setup keeps newer installs. Keep downloaded dependencies out of Git and release assets. Include the installer checksum and optional component test cases in the PR.

## Ship it

On an explicitly requested release, verify the staged installer's checksum and its embedded DLL against the accepted revision. Publish the installer and its checksum alongside the DLL and checksum in this repository and verify the downloads.

1. Ship only on an explicit release request. Fetch main and run `pwsh -File tools/Confirm-Release.ps1 -Number <PR>` on the staged branch. Stop if independent approval, the revision, the artifact or required checks cannot be verified. Recheck all PR checks, pending review feedback and any changes to main. Never bypass protection.
2. Merge the accepted PR with a merge commit pinned to the verified head SHA. Confirm the main tree matches the tested tree and main checks pass. Tag that merge, publish the tested DLL and a SHA-256 checksum in a GitHub release in this repository only. Verify the published tag and downloaded assets. Sync local main without overwriting work.
3. Open the merged PR in Firefox or Chrome as the final step and report the release link.
