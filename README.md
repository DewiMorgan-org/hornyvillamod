# Villa Tools for Horny Villa

A Windows x64 BepInEx plugin offering Gallery, Summaries of unlocked stuff, Bugfixes, Speedups, and more. No cheats or spoilers! Sorry :)

## Optional Windows setup

Run `VillaToolsSetup.exe` to choose Villa Tools, [ScreenFamiliars](https://github.com/DewiMorgan-org/ScreenFamiliars), or both. Verify the detected Steam folder or browse to the folder with `HornyVilla.exe`. Close the game before changing the mod. The installer includes the mod DLL and downloads the official BepInEx 5 x64 archive only when needed. It checks SHA-256 before using downloads. The installer and viewer are unsigned.

The optional viewer needs the [x64 .NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). It uses your local game files and can display explicit artwork on your desktop. Ordinary launches show animations unlocked in your local save. Play and save first. Use the Start menu or choose **Gallery → Villa → Float on desktop**. A comparison has one button per model. The viewer keeps running after the game closes. Exit it from the tray before changing its installation.

Opening a Villa animation with the viewer installed stores localized Gallery labels and model IDs in `%LOCALAPPDATA%\ScreenFamiliars\villa-names.tsv`. Refresh the viewer to pick up the current game language. This cache supplies display names only.

Rerun setup to repair or remove selected components. The viewer is installed under `%LOCALAPPDATA%\Programs\ScreenFamiliars`. Shortcut choices replace earlier selections. Setup leaves BepInEx, other plugins, settings and game saves alone during removal. Removal checks the installed files against the matching installer. Replaced files are backed up under `%LOCALAPPDATA%\VillaTools\Backups`.

The teal house icon identifies this installer. Setup can upgrade ScreenFamiliars previews 1–4 to [preview 5](https://github.com/DewiMorgan-org/ScreenFamiliars/releases/tag/v1.0.0-preview.5). Gallery’s **Float on desktop** supports ScreenFamiliars 1.0.0-preview.4 or later. Setup keeps newer viewer installations. Use the matching installer to remove its viewer.

In **F8**, choose **Check for updates** to check this edition and the installed ScreenFamiliars viewer independently. An absent viewer is skipped. New releases download under `%LOCALAPPDATA%\VillaTools\Updates` in separate version folders. Each file is checked against GitHub’s SHA-256 digest before the folder opens. Close the game before running the downloaded installer or replacing the DLL. Exit ScreenFamiliars from the tray before replacing its EXE. Nothing installs automatically.

To build setup after compiling the Release DLL, run `pwsh -File Setup/Build.ps1` from the repository root with the .NET 10 SDK and Windows .NET Framework 4.8 installed. Find the installer in `bin\Release`. Run `pwsh -File Setup/Build.ps1 -TestDownloads online` to exercise it in temporary folders using the actual downloads.

## Install

1. Make sure the game is closed.
1. In Steam, open **Library**, right-click **Horny Villa** and choose **Manage → Browse local files**. Look for `HornyVilla.exe`.
2. Download [BepInEx 5.4.23.5 for Windows x64](https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip) from the [official release](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5). Extract its contents beside `HornyVilla.exe`. Run the game once through Steam, wait for the main screen, and exit.
3. Get `HornyVillaPatches.dll` from the [latest release](https://github.com/DewiMorgan-org/hornyvillamod/releases/latest) under **Assets**, or build it below. Create `BepInEx\plugins\HornyVillaPatches` in the game folder and copy the dll file into it.
4. Start the game. **Overview** opens the first time the game is ready. Use **F8** or the backtick key to toggle the panel. **Toggles** controls automatic opening and both reward display options.

## Features
- Feature: List and search unlocked characters, skins, rooms and villa decorations. Move the camera to characters, rooms and decorations on the current map.
- Feature: Gallery to view and compare animations and cards for characters and their skins.
- Feature: Gallery of unlocked images from text messages.
- Feature: Gallery of all your unlocked video-dates.
- Feature: Review rooms you have started and re-read all your completed stories.
- Feature: See nonzero currency balances, gift counts and available Battle Pass rewards in one place.
- Feature: Export the filtered, sorted rows of a list to CSV.
- Speedup: "Claim all" collects eligible rewards from season-pass events, rather than having to manually click each one.
- Speedup: character collection grid fills fast even if you have a hundred girls!
- Speedup: **Buy 10** gives a quick summary of everything you bought, rather than a very lengthy animation.
- Speedup: Individual chest-opening animations are snappier.
- Bugfix: Prevent the **Events** notification dot from appearing for completed or unavailable events.
- Bugfix: Extra spawners could fill the board and leave you stuck. You can now sell them to make room.

## Build from source

### With a coding assistant

> Review this plugin, check my Steam game path and BepInEx installation, build the project in Release mode using GameDir, run the offline tests and show me the SHA-256 of HornyVillaPatches.dll. Leave my game files unchanged.

### With PowerShell

Install the [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and BepInEx as above. Open PowerShell 7 in this source folder. Replace the example path with the folder Steam opened.

```powershell
$game = 'D:\SteamLibrary\steamapps\common\Horny Villa'
dotnet build -c Release "-p:GameDir=$game"
Get-ChildItem .\tests\Test-*.ps1 | ForEach-Object {
    pwsh -NoProfile -File $_.FullName -GameRoot $game
}
Get-FileHash .\bin\Release\netstandard2.1\HornyVillaPatches.dll
```

Copy **only** `bin\Release\netstandard2.1\HornyVillaPatches.dll` as described above. The build uses the game and BepInEx assemblies installed on your computer.

### Review checks

GitHub Actions checks C# and PowerShell syntax, translation keys, release metadata and tracked files. CodeQL scans C# without building the game. The full build and offline tests above still need a local installation.

For a deeper local review, run the following command from the source directory with the same PowerShell variable. This enables the .NET SDK and Sonar C# analyzers for one build. NuGet downloads the analyzer package. No Sonar account is required.

```powershell
dotnet build -c Debug -t:Rebuild -p:Review=true "-p:GameDir=$game"
```

## Troubleshooting and removal

Close the game before replacing or removing the plugin. Look for **Villa Tools** and compatibility warnings in `BepInEx\LogOutput.log`. A game update can disable individual features. To reset preferences, rename `BepInEx\config\VillaToolsPublic.ini` while the game is closed. To uninstall, move the plugin DLL outside the plugins folder. Other plugins may still require BepInEx.

This is an unofficial community project. The gallery uses the game's installed assets and Spine runtime.

## License

The authors dedicate the original Villa Tools code, documentation and translations to the public domain under [CC0 1.0 Universal](LICENSE). You can use, modify and share that work without attribution.

The game, its artwork and other assets, and third-party libraries retain their own rights. Install the game and BepInEx separately. Villa Tools loads game content from your installation at runtime.
