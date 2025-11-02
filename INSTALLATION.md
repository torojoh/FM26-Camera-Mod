# Installation Guide

This guide will walk you through installing the Football Manager 26 Custom Camera Mod step by step.

## Table of Contents
1. [Quick Install (For Most Users)](#quick-install)
2. [First-Time BepInEx Setup](#first-time-bepinex-setup)
3. [Installing the Mod](#installing-the-mod)
4. [Verifying Installation](#verifying-installation)
5. [Troubleshooting](#troubleshooting)

---

## Quick Install

**If you already have BepInEx installed:**

1. Download `ArthurRayPovMod.dll` from the [latest release](../../releases)
2. Navigate to your FM26 installation folder:
   - **Steam**: `C:\Program Files (x86)\Steam\steamapps\common\Football Manager 26\`
   - **Epic**: `C:\Program Files\Epic Games\FootballManager2026\`
3. Copy `ArthurRayPovMod.dll` to the `BepInEx\plugins\` folder
4. Launch the game!

---

## First-Time BepInEx Setup

If you don't have BepInEx installed, follow these steps:

### Step 1: Locate Your FM26 Installation

Find where Football Manager 26 is installed on your computer:

**Steam Users:**
1. Open Steam
2. Right-click "Football Manager 2026" in your library
3. Select "Manage" → "Browse local files"
4. This opens your FM26 folder (note this location!)

**Epic Games Users:**
1. Open Epic Games Launcher
2. Click on "Library"
3. Find Football Manager 2026
4. Click the three dots (⋯) → "Manage"
5. Note the installation folder location

### Step 2: Download BepInEx

1. Go to [BepInEx Releases](https://github.com/BepInEx/BepInEx/releases)
2. Download the **latest** `BepInEx_UnityIL2CPP_x64_[version].zip`
   - Make sure it says "IL2CPP" - this is important!
   - As of January 2025, look for version 6.x or newer

### Step 3: Extract BepInEx

1. Right-click the downloaded ZIP file
2. Select "Extract All..."
3. Extract to a temporary location (e.g., your Desktop)
4. You should see a folder structure like:
   ```
   BepInEx/
   dotnet/
   winhttp.dll
   doorstop_config.ini
   changelog.txt
   ```

### Step 4: Install BepInEx to FM26

1. Copy **ALL** extracted files and folders
2. Paste them into your FM26 installation folder
3. When asked to merge folders, click "Yes"
4. Your FM26 folder should now contain:
   ```
   Football Manager 26/
   ├── BepInEx/
   ├── dotnet/
   ├── Football Manager 2026_Data/
   ├── MonoBleedingEdge/
   ├── Football Manager 2026.exe
   ├── winhttp.dll (NEW!)
   ├── doorstop_config.ini (NEW!)
   └── ... other files
   ```

### Step 5: Run the Game Once

1. Launch Football Manager 2026
2. Wait for the game to fully load to the main menu
3. Exit the game
4. This generates BepInEx configuration files

### Step 6: Verify BepInEx Installation

Check that BepInEx created its folders:
```
Football Manager 26/
├── BepInEx/
│   ├── config/
│   ├── core/
│   ├── plugins/ (This is where mods go!)
│   └── LogOutput.log (Created after first run)
```

If you see these folders, BepInEx is installed correctly! ✅

---

## Installing the Mod

Now that BepInEx is set up, install the camera mod:

### Option A: Pre-built DLL (Easiest)

1. Download `ArthurRayPovMod.dll` from [Releases](../../releases)
2. Navigate to your FM26 folder
3. Go to `BepInEx\plugins\`
4. Copy `ArthurRayPovMod.dll` into this folder
5. Your plugins folder should look like:
   ```
   BepInEx/
   └── plugins/
       └── ArthurRayPovMod.dll
   ```

### Option B: Build from Source (Advanced)

Only do this if you want to modify the code or build it yourself:

1. Install [.NET 6.0 SDK](https://dotnet.microsoft.com/download/dotnet/6.0)
2. Clone or download this repository
3. Copy the source files to your FM26 directory:
   - `ArthurRayPovMod.cs`
   - `ArthurRayPovMod.csproj`
   - `MyPluginInfo.cs` (if present)
4. Open Command Prompt in the FM26 directory
5. Run: `dotnet build`
6. The built DLL will be in `bin\Debug\net6.0\ArthurRayPovMod.dll`
7. Copy it to `BepInEx\plugins\`

---

## Verifying Installation

### Check the Log File

1. Launch Football Manager 2026
2. Wait for the main menu to load
3. Exit the game
4. Navigate to your FM26 folder
5. Open `BepInEx\LogOutput.log` with Notepad
6. Search for "ArthurRayPovMod" (Ctrl+F)
7. You should see:
   ```
   [Info   : ArthurRayPovMod] Plugin ArthurRayPovMod is loaded!
   [Info   : ArthurRayPovMod] Credits: GerKo & Brululul
   ```

If you see this, the mod is working! ✅

### Test in Game

1. Start a new match or load a save
2. Enter the 3D match view
3. Press **F5** - you should see the manager POV camera
4. Press **F6** - you should be able to walk around with WASD
5. Press **F7** - you should be able to fly around
6. Press **F1** - returns to normal camera

---

## Troubleshooting

### "The mod doesn't load"

**Check BepInEx is working:**
- Look for `BepInEx\LogOutput.log` after running the game
- If this file doesn't exist, BepInEx isn't loading
- Make sure you downloaded the **IL2CPP x64** version of BepInEx
- Verify `winhttp.dll` is in your FM26 folder

**Check the mod DLL is in the right place:**
- It should be in `BepInEx\plugins\ArthurRayPovMod.dll`
- Not in `BepInEx\core\` or any other folder

### "Nothing happens when I press F5/F6/F7"

**Make sure you're in 3D match view:**
- The cameras only work during 3D match playback
- They don't work in the 2D tactical view or on menus

**Check the log file:**
- Open `BepInEx\LogOutput.log`
- Look for any error messages related to ArthurRayPovMod
- Common errors will have "Error" or "Exception" next to them

### "I get errors about Input System"

The mod uses Unity's new Input System. If you see errors:
- Make sure you have the latest version of the mod
- Check that FM26 is fully updated
- Try restarting the game

### "The camera moves but I don't see crowds"

- Make sure your graphics settings aren't set too low
- Crowd rendering may be disabled in your FM26 settings
- Try the F5 camera first - if crowds work there, they should work on F6/F7

### "The game crashes when I use the cameras"

- Check `BepInEx\LogOutput.log` for crash details
- Try removing other mods to see if there's a conflict
- Make sure BepInEx is up to date
- Report the issue on GitHub with the log file

---

## Uninstallation

To remove the mod:

1. Navigate to `BepInEx\plugins\`
2. Delete `ArthurRayPovMod.dll`
3. Restart the game

To completely remove BepInEx (this will remove ALL mods):

1. Delete the following from your FM26 folder:
   - `BepInEx\` folder
   - `dotnet\` folder (if it was added by BepInEx)
   - `winhttp.dll`
   - `doorstop_config.ini`
2. Restart the game

---

## Getting Help

If you're still having issues:

1. Check the [README](README.md) for more information
2. Open an issue on [GitHub Issues](../../issues)
3. Include:
   - Your FM26 version
   - Your BepInEx version
   - The relevant part of `BepInEx\LogOutput.log`
   - What you tried and what happened

---

**Happy managing with custom cameras! 📹⚽**
