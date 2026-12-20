# CS2 Preview Map Converter

Create a local preview map for the Counter-Strike 2 Workshop Item Editor. The converter reads an existing VPK and reuses its baked lighting, reflections and collision data. It runs on the CPU without starting Hammer or rebuilding lighting.

![CS2 Preview Map Converter with an example Train map](screenshot.png)

## Run on Windows

Use Windows x64 with .NET Framework 4.8. Download **CS2PreviewMapConverter.exe** from the release or build it from source. The app runs as a standalone executable.

1. Click **Browse**, drop a VPK into the window, or paste a map path. For a split Workshop package, select its `_dir.vpk` file or one of its numbered parts. Keep all parts together.
2. Select the main map if several scenes appear. The largest nested VPK is selected initially.
3. Leave **Map name** empty to keep the internal name, or enter a new name using letters, numbers and underscores. The app adds `workshop_preview_` and `.vpk` and uses lowercase names.
4. Check **Output folder**. For in-game discovery use `Counter-Strike Global Offensive\game\csgo\maps` under your Steam library.
5. Click **Create preview**. Restart CS2 Workshop Tools and select the new map in **Scenery**.

The converter opens source files read-only, writes a temporary file, verifies the output entries and their CRCs, then moves the result into place. It refuses to overwrite an existing map. To remove a preview, delete only the generated VPK.

## Compatibility

The conversion method has been tested with Office, Train, Outback Day, CS:GO Office Night and Genshin PropHunt. It supports the VPK v2 layouts and world manifests found in those maps. Workshop archives can include custom materials, models, sounds, scripts and nested skyboxes. Only use maps you trust.

Some maps require external assets. The app does not download missing dependencies. Unrecognized manifest layouts, inline preload data and single output data sections of 4 GiB or larger are unsupported. Always verify the result in CS2. Game updates can change resource formats.

## Build

From the repository folder in Windows PowerShell, run `.\Build.ps1`. The script uses the .NET Framework C# compiler, WPF and the included logo to create `CS2PreviewMapConverter.exe`. No game installation is required to build the app.

This is an unofficial community utility. No game maps or Workshop packages are distributed with it.
