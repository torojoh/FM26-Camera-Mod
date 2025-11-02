# Football Manager 26 - Custom Camera Mod

A BepInEx mod for Football Manager 26 that adds custom camera views including Manager POV, Free Walk, and Drone cameras with full crowd rendering support.

## Features

- **F5 - Manager POV**: View from the manager's perspective with free look (hold right mouse or press L to lock)
- **F6 - Free Walk Camera**: Walk around the stadium freely with WASD controls
- **F7 - Drone Camera**: Fly around the stadium with full 3D movement
- **Full Crowd Rendering**: All custom cameras render crowds on all stands just like the default camera
- **Mouse Sensitivity Control**: Adjust mouse sensitivity with +/- keys
- **Smooth Movement**: Sprint with Left Shift for faster movement

## Controls

### All Modes
- **F1**: Return to normal game camera
- **F2**: Ball carrier POV (auto-follow)
- **F3/F4**: Cycle through players/managers
- **D**: Dump camera debug info to log
- **+/=**: Increase mouse sensitivity
- **-**: Decrease mouse sensitivity

### F5 - Manager POV
- **Mouse**: Look around (hold right mouse button, or press L to lock/unlock)
- **F3/F4**: Cycle between managers

### F6 - Free Walk Camera
- **WASD**: Move around
- **Mouse**: Look around (always active)
- **Left Shift**: Sprint (faster movement)

### F7 - Drone Camera
- **WASD**: Move horizontally
- **E**: Fly up
- **Q**: Fly down
- **Mouse**: Look around (always active)
- **Left Shift**: Sprint (faster movement)

## Installation

### Prerequisites
Football Manager 26 with BepInEx installed. If you don't have BepInEx:

1. Download BepInEx 6.x IL2CPP from [BepInEx Releases](https://github.com/BepInEx/BepInEx/releases)
2. Extract to your FM26 game directory
3. Run the game once to generate BepInEx folders

### Easy Installation (Recommended)

1. Download the latest `ArthurRayPovMod.dll` from [Releases](../../releases)
2. Copy `ArthurRayPovMod.dll` to: `<FM26 Directory>/BepInEx/plugins/`
3. Launch Football Manager 26

### Manual Build (Advanced)

If you want to build from source:

1. Clone this repository
2. Make sure you have .NET 6.0 SDK installed
3. Copy the required Unity/IL2CPP assemblies to a `lib` folder (see Build Requirements)
4. Run: `dotnet build`
5. Copy `bin/Debug/net6.0/ArthurRayPovMod.dll` to `<FM26 Directory>/BepInEx/plugins/`

## Build Requirements

The following assemblies are required from your FM26 installation (usually in `<FM26 Directory>/Football Manager 2026_Data/Managed/`):

- `Il2Cppmscorlib.dll`
- `Il2CppInterop.Runtime.dll`
- `UnityEngine.CoreModule.dll`
- `UnityEngine.InputModule.dll`
- `Unity.InputSystem.dll`
- `BepInEx.Core.dll`
- `BepInEx.Unity.IL2CPP.dll`

**Note**: These files are not included in the repository due to licensing. You must obtain them from your own FM26 installation.

## Troubleshooting

### Mod not loading
- Check `<FM26 Directory>/BepInEx/LogOutput.log` for errors
- Ensure BepInEx is properly installed
- Make sure the DLL is in the correct `plugins` folder

### Cameras not working
- Make sure you're in a 3D match view (not 2D tactical view)
- Check the log file for any error messages
- Press F1 to return to normal camera and try again

### Input not responding
- The mod uses Unity's new Input System via reflection
- If keys don't work, check the log for input system errors

### Crowds not appearing
- Ensure you're using the latest version of the mod
- Crowd rendering depends on the game's crowd system being active
- Lower graphics settings may disable crowds entirely

## Credits

- **Original Concept**: GerKo & Brululul
- **Development**: Enhanced with crowd rendering support and new camera modes
- **Framework**: [BepInEx](https://github.com/BepInEx/BepInEx) - Unity modding framework

## Technical Details

### How Crowd Rendering Works

The mod uses a dual-camera system:
1. The original main camera remains active with full culling mask (depth: -1000)
2. The custom camera renders on top with the same culling mask (depth: 1)
3. Both cameras sync position/rotation every frame
4. The crowd system uses the main camera's frustum and culling mask for visibility checks

### Camera Sync

All custom cameras (F5/F6/F7) synchronize with the main camera to ensure:
- Proper crowd rendering
- Correct lighting and post-processing effects
- Consistent visual quality with the default camera

## License

This mod is provided as-is for personal use. See [LICENSE](LICENSE) for details.

## Contributing

Contributions are welcome! Feel free to:
- Report bugs via GitHub Issues
- Submit pull requests with improvements
- Share feedback and suggestions

## Disclaimer

This is an unofficial mod and is not affiliated with or endorsed by Sports Interactive or SEGA. Use at your own risk.

---

**Version**: 1.0.0
**Last Updated**: January 2025
**Compatible With**: Football Manager 26
