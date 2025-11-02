# Changelog

All notable changes to the Football Manager 26 Custom Camera Mod will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2025-01-XX

### Added
- **F5 - Manager POV Camera**: View from manager's perspective on the touchline
  - Free look with right mouse button hold
  - Lock/unlock mouse look with L key
  - Automatic ball tracking
  - Cycle between managers with F3/F4
- **F6 - Free Walk Camera**: First-person camera with WASD movement
  - Walk around the stadium freely
  - Sprint with Left Shift
  - Mouse look always active
  - Spawns 1 meter from manager position
- **F7 - Drone Camera**: Flying camera with 3D movement
  - WASD for horizontal movement
  - E/Q for vertical movement (up/down)
  - Sprint with Left Shift
  - Free altitude control with min/max limits
- **Full Crowd Rendering**: All cameras now render crowds on all stands
  - Dual-camera system for proper crowd visibility
  - Same crowd quality as default camera
  - Works across all custom camera modes
- **Mouse Sensitivity Control**: Adjust sensitivity with +/= and - keys
  - Range: 0.1 to 10.0
  - Works for F5, F6, and F7 cameras
- **Unity New Input System Support**: Full reflection-based input handling
  - Compatible with FM26's new Input System
  - Supports both key press and held key detection
  - Fallback to legacy input if available
- **Camera Settings Inheritance**: Custom cameras copy settings from main camera
  - Field of view
  - HDR and MSAA settings
  - Clear flags and background color
  - Far clip plane set to 5000 for stadium visibility
- **Auto-Restore on View Changes**: Cameras restore when switching to/from 2D view

### Technical
- Built with .NET 6.0 and BepInEx 6.x IL2CPP
- Uses IL2CPP interop for Unity engine integration
- Reflection-based Unity Input System API access
- Camera depth ordering for proper rendering
- Frame-by-frame camera synchronization

### Credits
- Original concept: GerKo & Brululul
- Framework: BepInEx by BepInEx contributors

## [Unreleased]

### Planned Features
- Additional camera presets
- Customizable keybindings
- Camera position saving/loading
- Replay camera path recording
- Photo mode features

---

[1.0.0]: https://github.com/[your-username]/FM26-Camera-Mod/releases/tag/v1.0.0
