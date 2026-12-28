# Working on Villa Tools

- Check Git status and fetch the latest main before editing and before committing when a remote exists. Preserve other contributors’ changes.
- Keep the game and reference sources read-only. Build against the installed assemblies using GameDir.
- Restrict rows, search, tooltips, media and exports to player-visible content. Show aggregate counts for undiscovered entries.
- Build Debug and Release, run every PowerShell test in a fresh process, review the staged diff, and verify the installed DLL hash after deployment.
- Keep game libraries, generated files, logs, local settings and personal data out of Git. Back up the installed DLL outside the plugins directory before replacing it.
