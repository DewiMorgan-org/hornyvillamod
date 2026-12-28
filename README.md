# Villa Tools for Horny Villa

A Windows x64 BepInEx plugin for faster collections, shorter reward reveals and a searchable record of your progress.

The panel follows the game language when opened. Reopen it after switching languages. English, French, German, Italian, Spanish (both regions), Brazilian Portuguese, Polish, Russian, Turkish and both Chinese scripts are supported. Missing text and some diagnostic messages stay in English. CSV headers and saved settings use stable identifiers.

## Install

1. In Steam, open **Library**, right-click **Horny Villa** and choose **Manage → Browse local files**. Look for `HornyVilla.exe`. Close the game.
2. Download [BepInEx 5.4.23.5 for Windows x64](https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip) from the [official release](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5). Extract its contents beside `HornyVilla.exe`. Run the game once through Steam, wait for the main screen and exit.
3. Get `HornyVillaPatches.dll` from the [latest release](https://github.com/DewiMorgan/hornyvillamod/releases/latest) under **Assets**, or build it below. Create `BepInEx\plugins\HornyVillaPatches` in the game folder and copy just that file into it. Keep only one copy anywhere under `plugins`.
4. Start the game. **Overview** opens the first time the game is ready. Use **F8** or the backtick key to toggle the panel. **Toggles** controls automatic opening and both reward display options.

## What to try

- Open the game's character collection. The grid fills without staggered delays and retains the scroll position. The Events badge also checks whether the action is still available.
- Try **Buy 10**. Quick chest summary combines multiple chests or ten drops in a scrollable list. Click **Continue** once. Fast reward reveals shortens individual animations separately.
- A spare generator or mixer that cannot merge further can otherwise get stuck. If the game permits selling but leaves out the button, Villa Tools offers a **one-coin** sale. Check the item carefully before selling.
- Search owned characters, outfits and decorations. Click a column to sort. Hover over a character to see the map or event. **Show** takes you to a character, decoration or room on the current map, including offscreen characters. The panel refreshes character visibility as the camera moves.
- **Items** includes the pieces you have discovered in merge chains. **Copies** counts available pieces on your current board. **Sell** shows the base value in that board’s currency, or the conditional one-unit fallback for eligible generators and mixers.
- Review rooms you have started and read completed stories. **Gallery** shows collected photos, owned cards, Villa animations and side-by-side outfit comparisons. Scenery belongs to the map. Use **Prev** and **Next** or the arrow keys to browse pictures or animations in the filtered order. Press **F** for fullscreen. Click away from the controls or press Escape to leave fullscreen.
- Choose **Play** to replay an unlocked **Video Date** with the game’s usual dialogue and playback controls.
- Use **Balances** to see positive balances, gift quantities, love per gift and the number of eligible Battle Pass rewards. **Reset comparison** resets the displayed balance changes. **Claim all** asks for confirmation before collecting eligible rewards.
- **Export CSV** saves the filtered, sorted table in `BepInEx\config\VillaToolsPublic-*.csv`. The Girls export includes earned milestones and map coordinates when available. Overview totals may include undiscovered entries. Totals depend on what the game has loaded.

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
