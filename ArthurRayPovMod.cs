using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using UnityEngine;
using UnityEngine.SceneManagement;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime;
using System;
using System.Collections.Generic;
using Object = UnityEngine.Object;

namespace ArthurRayPovMod;

[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
public class ArthurRayPovMod : BasePlugin
{
    internal new static ManualLogSource Log;

    public override void Load()
    {
        // Plugin startup logic
        Log = base.Log;
        Log.LogInfo($"Plugin {MyPluginInfo.PLUGIN_GUID} is loaded!");
        Log.LogInfo("Credits: GerKo & Brululul");

        // IL2CPP: register our managed class before using AddComponent<T>()
        try
        {
            ClassInjector.RegisterTypeInIl2Cpp<ArthurRayPovBootstrap>();
        }
        catch (System.Exception)
        {
            return;
        }

        // Bootstrap a persistent script that will attach the main camera
        try
        {
            var go = new GameObject("ArthurRayPovBootstrap");
            Object.DontDestroyOnLoad(go);
            var component = go.AddComponent<ArthurRayPovBootstrap>();
            component.Init(Log);
        }
        catch (System.Exception ex)
        {
            Log.LogError($"Error creating ArthurRayPovBootstrap GameObject/component: {ex}");
        }
    }
}

public class ArthurRayPovBootstrap : MonoBehaviour
{
    private const string MatchBuilderRoot = "MatchPlaybackController/MatchComponents/Match3DBuilder";
    private static readonly string[] BallObjectPaths =
    {
        "MatchPlaybackController/MatchComponents/Match3DBuilder/BallPrefab(Clone)",
        "MatchPlaybackController/MatchComponents/Match3DBuilder/BallPrefab"
    };

    private static readonly string[] BallObjectNames =
    {
        "BallPrefab(Clone)",
        "BallPrefab"
    };
    private const string GameScene = "MatchPlayback";
    private const float PlayerPovForwardOffset = 4.6f;
    private const float PlayerPovVerticalOffset = 0.9f;
    private const float PlayerPovLookHeightOffset = 1.8f;
    private const float ManagerPovForwardOffset = -0.12f;
    private const float ManagerPovVerticalOffset = 0.05f;
    private const float ManagerSidelineOffset = 18f;
    private const float ManagerSidelineBackOffset = 4f;
    private const float ManagerLookHeightOffset = 0.15f;
    private const float ManagerSidelineHeight = 2.2f;
    private const float ManagerBallFollowSmoothTime = 0.35f;
    private const float MaxLookUpAngle = 89f;
    private const float MaxLookDownAngle = -89f;

    // Free Walk camera constants
    private const float FreeWalkHeight = 1.75f; // Human eye level
    private const float FreeWalkSpeed = 5.0f; // Units per second
    private const float FreeWalkSprintMultiplier = 2.5f; // Sprint speed multiplier
    private const float FreeWalkSmoothTime = 0.1f; // Movement smoothing

    // Drone camera constants
    private const float DroneSpeed = 10.0f; // Base flight speed
    private const float DroneSprintMultiplier = 3.0f; // Sprint speed multiplier
    private const float DroneVerticalSpeed = 8.0f; // Up/down speed
    private const float DroneSmoothTime = 0.15f; // Smoother flight
    private const float DroneMinHeight = 0.5f; // Minimum height above ground
    private const float DroneMaxHeight = 200f; // Maximum flight height

    // Mouse sensitivity - adjustable with +/- keys
    private float _mouseSensitivity = 2.0f;
    private const float MinMouseSensitivity = 0.1f;
    private const float MaxMouseSensitivity = 10.0f;
    private const float MouseSensitivityStep = 0.2f;

    public KeyCode normalCameraKey = KeyCode.F1;
    public KeyCode ballCarrierPovKey = KeyCode.F2;
    public KeyCode previousPlayerKey = KeyCode.F3;
    public KeyCode nextPlayerKey = KeyCode.F4;
    public KeyCode managerPovKey = KeyCode.F5;
    public KeyCode freeWalkKey = KeyCode.F6;
    public KeyCode droneKey = KeyCode.F7;
    public bool copySettingsFromMain = true;

    private ManualLogSource _logger;

    private Transform _ball;
    private Camera _lastMainCamera;
    private Camera _customCamera;
    private bool _customCameraActive;
    private bool _originalMainEnabled = true;
    private string _originalMainTag = "MainCamera";
    private float _originalMainDepth = 0f;
    private int _originalMainCullingMask = -1;
    private bool _loggedSyncIssue = false;
    private string _lastSceneName = string.Empty;
    private Transform _matchBuilder;
    private CameraMode _cameraMode = CameraMode.None;
    private bool _autoFollowBallCarrier;
    private readonly List<Avatar> _players = new();
    private readonly List<Avatar> _managers = new();
    private Avatar _currentPlayer;
    private Avatar _currentManager;
    private int _currentPlayerIndex = -1;
    private int _currentManagerIndex = -1;
    private float _nextPlayerScanTime;
    private float _nextManagerScanTime;
    private GUIStyle _hudStyle;
    private bool _loggedMissingPlayerOnce;
    private bool _loggedMissingManagerOnce;
    private bool _legacyInputUnavailable;
    private bool _lastMatch3DActive;
    private bool _hasSeenBall;
    private bool _hasSmoothedBall;
    private Vector3 _smoothedBallPosition;
    private float _ballLastActiveTime;
    private const float BallStateGraceSeconds = 0.5f;
    private bool _restoreOnNext3D;
    private CustomCameraState _pendingRestoreState;
    private float _managerFreeLookYaw;
    private float _managerFreeLookPitch;
    private bool _managerFreeLookEnabled;
    private bool _managerFreeLookLocked;

    // Free Walk camera state
    private Vector3 _freeWalkPosition;
    private float _freeWalkYaw;
    private float _freeWalkPitch;
    private bool _freeWalkEnabled;
    private bool _freeWalkMouseLocked;
    private Vector3 _freeWalkVelocity; // For smooth movement

    // Drone camera state
    private Vector3 _dronePosition;
    private float _droneYaw;
    private float _dronePitch;
    private bool _droneEnabled;
    private Vector3 _droneVelocity; // For smooth flight

    // Debug flags
    private bool _loggedWasdInput;
    private bool _loggedFreeWalkActive;
    private bool _loggedDroneActive;
    private bool _loggedSprintInput;

    // Reflection caches for Unity Input System (if present)
    private System.Type _tKeyboard;
    private System.Type _tKeyEnum;
    private System.Type _tKeyControl;
    private System.Reflection.PropertyInfo _currentInput;
    private System.Reflection.PropertyInfo _currentInputItem;
    private System.Reflection.PropertyInfo _currentInputWasPressed;
    private System.Reflection.PropertyInfo _currentInputIsPressed;
    private System.Type _tMouse;
    private System.Type _tVector2Control;
    private System.Type _tButtonControl;
    private System.Reflection.PropertyInfo _mouseCurrentProp;
    private System.Reflection.PropertyInfo _mouseDeltaProp;
    private System.Reflection.PropertyInfo _mouseRightButtonProp;
    private System.Reflection.PropertyInfo _buttonIsPressed;

    private enum CameraMode
    {
        None = 0,
        PlayerPov = 1,
        ManagerPov = 2,
        FreeWalk = 3,
        Drone = 4
    }

    private struct CustomCameraState
    {
        public CameraMode Mode;
        public bool AutoFollowBallCarrier;
        public int PlayerInstanceId;
        public int ManagerInstanceId;
        public bool HasState;
    }

    private class Avatar
    {
        public Transform Root;
        public Transform Head;
        public string DisplayName;
        public int InstanceId;

        public bool IsValid => Root != null;
    }

    public void Init(ManualLogSource logger)
    {
        _logger = logger;
    }
    
    private void Update()
    {
        var activeScene = SceneManager.GetActiveScene();

        // TODO: Temp fix: Detect scene changes without using SceneManager.activeSceneChanged (IL2CPP issues)
        if (activeScene.IsValid())
        {
            var sceneName = activeScene.name;
            if (_lastSceneName != sceneName)
            {
                if (_customCameraActive)
                {
                    ClearPendingRestore();
                    DisableCustomCamera(true);
                }

                _lastSceneName = sceneName;
                _ball = null;
                _lastMainCamera = null;
                _matchBuilder = null;
                _players.Clear();
                _currentPlayer = null;
                _currentPlayerIndex = -1;
                _cameraMode = CameraMode.None;
                _lastMatch3DActive = false;
                _hasSeenBall = false;
                _hasSmoothedBall = false;
                _smoothedBallPosition = Vector3.zero;
                _ballLastActiveTime = 0f;
                _managerFreeLookEnabled = false;
                _managerFreeLookLocked = false;
                _managerFreeLookYaw = 0f;
                _managerFreeLookPitch = 0f;
            }
        }

        // Only operate in the MatchPlayback scene.
        // TODO: Test removing this as the scene is destroyed the camera will be too (remove DontDestroyOnLoad)
        if (!activeScene.IsValid() || activeScene.name != GameScene)
        {
            if (_customCameraActive)
            {
                ClearPendingRestore();
                DisableCustomCamera(true);
            }
            _lastMatch3DActive = false;
            _hasSeenBall = false;
            _hasSmoothedBall = false;
            _smoothedBallPosition = Vector3.zero;
            _ballLastActiveTime = 0f;
            return;
        }

        var match3DActive = IsMatch3DViewActive();
        if (!match3DActive && _lastMatch3DActive && _customCameraActive)
        {
            RememberCurrentCustomState();
            _restoreOnNext3D = _pendingRestoreState.HasState;
            if (_restoreOnNext3D)
                ArthurRayPovMod.Log?.LogInfo("ArthurRayPovBootstrap: Match UI switched to 2D; saving POV for auto-restore.");
            else
                ArthurRayPovMod.Log?.LogInfo("ArthurRayPovBootstrap: Match UI switched to 2D; returning to default camera.");

            DisableCustomCamera(false);
        }
        else if (match3DActive && !_lastMatch3DActive)
        {
            if (_restoreOnNext3D && _pendingRestoreState.HasState)
            {
                RestorePendingCustomState();
            }
            else
            {
                _restoreOnNext3D = false;
                _pendingRestoreState = default;
                ArthurRayPovMod.Log?.LogInfo("ArthurRayPovBootstrap: Match UI switched back to 3D; staying on default camera.");
            }
        }
        _lastMatch3DActive = match3DActive;

        if (NewInputWasPressedThisFrame(normalCameraKey))
        {
            ClearPendingRestore();
            if (_customCameraActive) DisableCustomCamera(false);
        }

        if (NewInputWasPressedThisFrame(ballCarrierPovKey))
        {
            ActivatePlayerPov(autoFollowBallCarrier: true);
        }

        if (NewInputWasPressedThisFrame(managerPovKey))
        {
            ActivateManagerPov();
        }

        if (NewInputWasPressedThisFrame(freeWalkKey))
        {
            ActivateFreeWalk();
        }

        if (NewInputWasPressedThisFrame(droneKey))
        {
            ActivateDrone();
        }

        if (NewInputWasPressedThisFrame(previousPlayerKey))
        {
            if (_cameraMode == CameraMode.ManagerPov)
                CycleManager(-1);
            else
                CyclePlayer(-1);
        }

        if (NewInputWasPressedThisFrame(nextPlayerKey))
        {
            if (_cameraMode == CameraMode.ManagerPov)
                CycleManager(1);
            else
                CyclePlayer(1);
        }

        // Debug: Press D to dump current camera settings
        if (NewInputWasPressedThisFrame(KeyCode.D))
        {
            DumpCameraDebugInfo();
        }

        // Adjust mouse sensitivity with = and - keys (works for Manager POV, Free Walk, and Drone)
        if (_cameraMode == CameraMode.ManagerPov || _cameraMode == CameraMode.FreeWalk || _cameraMode == CameraMode.Drone)
        {
            // Check for = key (simpler than +, which requires Shift)
            // Also check keypad +
            if (NewInputWasPressedThisFrame(KeyCode.Equals) ||
                NewInputWasPressedThisFrame(KeyCode.KeypadPlus))
            {
                _mouseSensitivity = Mathf.Min(_mouseSensitivity + MouseSensitivityStep, MaxMouseSensitivity);
                ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Mouse sensitivity increased to {_mouseSensitivity:F1} (press = or Keypad+ again to increase more)");
            }

            // Check for - key (both regular and numpad)
            if (NewInputWasPressedThisFrame(KeyCode.Minus) ||
                NewInputWasPressedThisFrame(KeyCode.KeypadMinus))
            {
                _mouseSensitivity = Mathf.Max(_mouseSensitivity - MouseSensitivityStep, MinMouseSensitivity);
                ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Mouse sensitivity decreased to {_mouseSensitivity:F1} (press - or Keypad- again to decrease more)");
            }
        }

        // While active, keep aiming at the ball; if anything disappears, auto-deactivate
        if (_customCameraActive)
        {
            // Handle mouse look for manager POV
            if (_cameraMode == CameraMode.ManagerPov)
            {
                HandleManagerFreeLook();
            }

            // Handle input and movement for Free Walk mode
            if (_cameraMode == CameraMode.FreeWalk)
            {
                HandleFreeWalkInput();
            }

            // Handle input and movement for Drone mode
            if (_cameraMode == CameraMode.Drone)
            {
                HandleDroneInput();
            }

            switch (_cameraMode)
            {
                case CameraMode.PlayerPov:
                    UpdatePlayerPovCamera();
                    break;
                case CameraMode.ManagerPov:
                    UpdateManagerPovCamera();
                    break;
                case CameraMode.FreeWalk:
                    UpdateFreeWalkCamera();
                    break;
                case CameraMode.Drone:
                    UpdateDroneCamera();
                    break;
            }

            // Sync main camera to custom camera for crowd rendering
            if (_lastMainCamera != null && _customCamera != null)
            {
                try
                {
                    _lastMainCamera.transform.position = _customCamera.transform.position;
                    _lastMainCamera.transform.rotation = _customCamera.transform.rotation;
                }
                catch (Exception ex)
                {
                    ArthurRayPovMod.Log?.LogWarning($"ArthurRayPovBootstrap: Camera sync failed: {ex.Message}");
                }
            }
            else if (_customCameraActive)
            {
                // Log once per activation if sync is not working
                if (!_loggedSyncIssue)
                {
                    ArthurRayPovMod.Log?.LogWarning($"ArthurRayPovBootstrap: Camera sync skipped - lastMainCamera={(_lastMainCamera != null ? "exists" : "null")}, customCamera={(_customCamera != null ? "exists" : "null")}");
                    _loggedSyncIssue = true;
                }
            }
        }
    }
    

    // TODO: Ugly reflection, ideally i would use Unity's InputSystem API directly', not sure why that's not working
    private bool TryInitInputSystem()
    {
        if (_tKeyboard != null && _tKeyEnum != null && _tKeyControl != null && _currentInput != null && _currentInputItem != null && _currentInputWasPressed != null && _currentInputIsPressed != null)
            return true;

        try
        {
            _tKeyboard = System.Type.GetType("UnityEngine.InputSystem.Keyboard, Unity.InputSystem");
            _tKeyEnum = System.Type.GetType("UnityEngine.InputSystem.Key, Unity.InputSystem");
            _tKeyControl = System.Type.GetType("UnityEngine.InputSystem.Controls.KeyControl, Unity.InputSystem");
            if (_tKeyboard == null || _tKeyEnum == null || _tKeyControl == null)
                return false;

            _currentInput = _tKeyboard.GetProperty("current", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            _currentInputItem = _tKeyboard.GetProperty("Item", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            _currentInputWasPressed = _tKeyControl.GetProperty("wasPressedThisFrame", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            _currentInputIsPressed = _tKeyControl.GetProperty("isPressed", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

            return _currentInput != null && _currentInputItem != null && _currentInputWasPressed != null && _currentInputIsPressed != null;
        }
        catch
        {
            return false;
        }
    }

    private bool TryInitMouseInput()
    {
        if (_tMouse != null && _tVector2Control != null && _tButtonControl != null &&
            _mouseCurrentProp != null && _mouseDeltaProp != null && _mouseRightButtonProp != null &&
            _buttonIsPressed != null)
            return true;

        try
        {
            _tMouse = System.Type.GetType("UnityEngine.InputSystem.Mouse, Unity.InputSystem");
            _tVector2Control = System.Type.GetType("UnityEngine.InputSystem.Controls.Vector2Control, Unity.InputSystem");
            _tButtonControl = System.Type.GetType("UnityEngine.InputSystem.Controls.ButtonControl, Unity.InputSystem");

            if (_tMouse == null || _tVector2Control == null || _tButtonControl == null)
                return false;

            _mouseCurrentProp = _tMouse.GetProperty("current", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            _mouseDeltaProp = _tMouse.GetProperty("delta", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            _mouseRightButtonProp = _tMouse.GetProperty("rightButton", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            _buttonIsPressed = _tButtonControl.GetProperty("isPressed", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

            return _mouseCurrentProp != null && _mouseDeltaProp != null && _mouseRightButtonProp != null &&
                   _buttonIsPressed != null;
        }
        catch
        {
            return false;
        }
    }

    private bool NewInputWasPressedThisFrame(KeyCode keyCode)
    {
        if (TryGetInputSystemKeyDown(keyCode, out var pressed))
            return pressed;

        if (_legacyInputUnavailable)
            return false;

        try
        {
            return UnityEngine.Input.GetKeyDown(keyCode);
        }
        catch (Exception ex)
        {
            _legacyInputUnavailable = true;
            ArthurRayPovMod.Log?.LogWarning($"ArthurRayPovBootstrap: Legacy Input.GetKeyDown unavailable ({ex.Message}); relying on new Input System only.");
            return false;
        }
    }

    private bool TryGetInputSystemKeyDown(KeyCode keyCode, out bool pressed)
    {
        pressed = false;

        if (!TryInitInputSystem()) return false;

        var keyboard = _currentInput.GetValue(null, null);
        if (keyboard == null) return false;

        // Map KeyCode to InputSystem.Key
        object keyEnumValue = null;
        try
        {
            keyEnumValue = System.Enum.Parse(_tKeyEnum, keyCode.ToString(), ignoreCase: true);
        }
        catch
        {
            return false;
        }

        // Access indexer: Keyboard[key]
        var keyControl = _currentInputItem.GetValue(keyboard, new object[] { keyEnumValue });
        if (keyControl == null) return false;

        var value = _currentInputWasPressed.GetValue(keyControl, null);
        pressed = value is bool b && b;
        return true;
    }

    private bool TryGetInputSystemKey(KeyCode keyCode, out bool pressed)
    {
        pressed = false;

        if (!TryInitInputSystem()) return false;

        var keyboard = _currentInput.GetValue(null, null);
        if (keyboard == null) return false;

        // Map KeyCode to InputSystem.Key
        object keyEnumValue = null;
        try
        {
            keyEnumValue = System.Enum.Parse(_tKeyEnum, keyCode.ToString(), ignoreCase: true);
        }
        catch
        {
            return false;
        }

        // Access indexer: Keyboard[key]
        var keyControl = _currentInputItem.GetValue(keyboard, new object[] { keyEnumValue });
        if (keyControl == null) return false;

        var value = _currentInputIsPressed.GetValue(keyControl, null);
        pressed = value is bool b && b;
        return true;
    }

    private void HandleManagerFreeLook()
    {
        if (!_managerFreeLookEnabled)
        {
            // Initialize free look when entering manager POV
            _managerFreeLookEnabled = true;
            _managerFreeLookYaw = 0f;
            _managerFreeLookPitch = 0f;
            _managerFreeLookLocked = false;

            // Set initial rotation based on camera's current forward direction
            if (_customCamera != null)
            {
                var currentRotation = _customCamera.transform.rotation.eulerAngles;
                _managerFreeLookYaw = currentRotation.y;
                _managerFreeLookPitch = NormalizeAngle(currentRotation.x);
            }
        }

        // Check for L key press to toggle lock
        if (NewInputWasPressedThisFrame(KeyCode.L))
        {
            _managerFreeLookLocked = !_managerFreeLookLocked;
            var status = _managerFreeLookLocked ? "locked" : "unlocked";
            ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Manager free look {status}.");
        }

        // Determine if we should apply mouse movement
        bool shouldApplyMouseMovement = _managerFreeLookLocked;

        // If not locked, only apply mouse movement when right mouse button is held
        if (!_managerFreeLookLocked)
        {
            if (TryGetMouseRightButtonPressed(out var isPressed))
            {
                shouldApplyMouseMovement = isPressed;
            }
        }

        // Apply mouse movement
        if (shouldApplyMouseMovement && TryGetMouseDelta(out var mouseDelta))
        {
            // Update rotation based on mouse movement
            _managerFreeLookYaw += mouseDelta.x * _mouseSensitivity;
            _managerFreeLookPitch -= mouseDelta.y * _mouseSensitivity;

            // Clamp pitch to prevent over-rotation
            _managerFreeLookPitch = Mathf.Clamp(_managerFreeLookPitch, MaxLookDownAngle, MaxLookUpAngle);
        }
    }

    private void HandleFreeWalkInput()
    {
        // Log once to confirm this is being called
        if (!_loggedFreeWalkActive)
        {
            ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: HandleFreeWalkInput is running.");
            _loggedFreeWalkActive = true;
        }

        // Handle mouse look (always active in Free Walk mode)
        if (TryGetMouseDelta(out var mouseDelta))
        {
            _freeWalkYaw += mouseDelta.x * _mouseSensitivity;
            _freeWalkPitch -= mouseDelta.y * _mouseSensitivity;

            // Clamp pitch to prevent over-rotation
            _freeWalkPitch = Mathf.Clamp(_freeWalkPitch, MaxLookDownAngle, MaxLookUpAngle);
        }

        // Handle WASD movement using new Input System
        Vector3 moveDirection = Vector3.zero;
        bool anyKeyPressed = false;

        // Get forward/backward input
        bool wPressed = TryGetKey(KeyCode.W, out var wDown) && wDown;
        bool sPressed = TryGetKey(KeyCode.S, out var sDown) && sDown;
        bool aPressed = TryGetKey(KeyCode.A, out var aDown) && aDown;
        bool dPressed = TryGetKey(KeyCode.D, out var dDown) && dDown;

        if (wPressed)
        {
            moveDirection.z += 1f;
            anyKeyPressed = true;
        }
        if (sPressed)
        {
            moveDirection.z -= 1f;
            anyKeyPressed = true;
        }
        if (aPressed)
        {
            moveDirection.x -= 1f;
            anyKeyPressed = true;
        }
        if (dPressed)
        {
            moveDirection.x += 1f;
            anyKeyPressed = true;
        }

        // Debug log when keys are detected
        if (anyKeyPressed && !_loggedWasdInput)
        {
            ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Free Walk - WASD input detected - W:{wPressed} A:{aPressed} S:{sPressed} D:{dPressed}, moveDirection:{moveDirection}");
            _loggedWasdInput = true;
        }

        // Check for sprint (Left Shift)
        bool isSprinting = TryGetKey(KeyCode.LeftShift, out var shiftDown) && shiftDown;
        if (isSprinting && !_loggedSprintInput)
        {
            ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Free Walk - Sprint detected (Left Shift)");
            _loggedSprintInput = true;
        }

        // Calculate movement speed
        float currentSpeed = FreeWalkSpeed;
        if (isSprinting)
            currentSpeed *= FreeWalkSprintMultiplier;

        // Apply movement in the direction we're looking
        if (moveDirection != Vector3.zero)
        {
            // Normalize to prevent faster diagonal movement
            moveDirection = moveDirection.normalized;

            // Calculate forward and right vectors based on yaw (ignore pitch for movement)
            Vector3 forward = new Vector3(
                Mathf.Sin(_freeWalkYaw * Mathf.Deg2Rad),
                0,
                Mathf.Cos(_freeWalkYaw * Mathf.Deg2Rad)
            );
            Vector3 right = new Vector3(forward.z, 0, -forward.x);

            // Calculate movement velocity
            Vector3 moveVelocity = (forward * moveDirection.z + right * moveDirection.x) * currentSpeed;

            // Apply movement directly (smooth enough with normalized direction)
            _freeWalkPosition += moveVelocity * Time.deltaTime;
        }
    }

    private void HandleDroneInput()
    {
        // Log once to confirm this is being called
        if (!_loggedDroneActive)
        {
            ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: HandleDroneInput is running.");
            _loggedDroneActive = true;
        }

        // Handle mouse look (always active in Drone mode)
        if (TryGetMouseDelta(out var mouseDelta))
        {
            _droneYaw += mouseDelta.x * _mouseSensitivity;
            _dronePitch -= mouseDelta.y * _mouseSensitivity;

            // Clamp pitch to prevent over-rotation
            _dronePitch = Mathf.Clamp(_dronePitch, MaxLookDownAngle, MaxLookUpAngle);
        }

        // Handle WASD movement using new Input System
        Vector3 moveDirection = Vector3.zero;

        // Get forward/backward input
        bool wPressed = TryGetKey(KeyCode.W, out var wDown) && wDown;
        bool sPressed = TryGetKey(KeyCode.S, out var sDown) && sDown;
        bool aPressed = TryGetKey(KeyCode.A, out var aDown) && aDown;
        bool dPressed = TryGetKey(KeyCode.D, out var dDown) && dDown;

        if (wPressed)
            moveDirection.z += 1f;
        if (sPressed)
            moveDirection.z -= 1f;
        if (aPressed)
            moveDirection.x -= 1f;
        if (dPressed)
            moveDirection.x += 1f;

        // Get vertical input (E for up, Q for down)
        float verticalInput = 0f;
        bool ePressed = TryGetKey(KeyCode.E, out var eDown) && eDown;
        bool qPressed = TryGetKey(KeyCode.Q, out var qDown) && qDown;

        if (ePressed)
            verticalInput += 1f;
        if (qPressed)
            verticalInput -= 1f;

        // Check for sprint (Left Shift)
        bool isSprinting = TryGetKey(KeyCode.LeftShift, out var shiftDown) && shiftDown;

        // Calculate movement speed
        float currentSpeed = DroneSpeed;
        float currentVerticalSpeed = DroneVerticalSpeed;
        if (isSprinting)
        {
            currentSpeed *= DroneSprintMultiplier;
            currentVerticalSpeed *= DroneSprintMultiplier;
        }

        // Apply horizontal movement in the direction we're looking
        if (moveDirection != Vector3.zero)
        {
            // Normalize to prevent faster diagonal movement
            moveDirection = moveDirection.normalized;

            // Calculate forward and right vectors based on yaw (ignore pitch for horizontal movement)
            Vector3 forward = new Vector3(
                Mathf.Sin(_droneYaw * Mathf.Deg2Rad),
                0,
                Mathf.Cos(_droneYaw * Mathf.Deg2Rad)
            );
            Vector3 right = new Vector3(forward.z, 0, -forward.x);

            // Calculate horizontal movement velocity
            Vector3 moveVelocity = (forward * moveDirection.z + right * moveDirection.x) * currentSpeed;

            // Apply horizontal movement directly
            _dronePosition.x += moveVelocity.x * Time.deltaTime;
            _dronePosition.z += moveVelocity.z * Time.deltaTime;
        }

        // Apply vertical movement
        if (verticalInput != 0f)
        {
            float verticalVelocity = verticalInput * currentVerticalSpeed;
            _dronePosition.y += verticalVelocity * Time.deltaTime;

            // Clamp height
            _dronePosition.y = Mathf.Clamp(_dronePosition.y, DroneMinHeight, DroneMaxHeight);
        }
    }

    private bool TryGetKey(KeyCode keyCode, out bool isPressed)
    {
        isPressed = false;

        // Try new Input System first
        if (TryGetInputSystemKey(keyCode, out var pressed))
        {
            isPressed = pressed;
            return true;
        }

        // Fallback to legacy Input if new Input System not available
        if (_legacyInputUnavailable)
            return false;

        try
        {
            isPressed = UnityEngine.Input.GetKey(keyCode);
            return true;
        }
        catch (Exception ex)
        {
            _legacyInputUnavailable = true;
            ArthurRayPovMod.Log?.LogWarning($"ArthurRayPovBootstrap: Legacy Input.GetKey unavailable ({ex.Message}); using new Input System only.");
            return false;
        }
    }

    private bool TryGetMouseDelta(out Vector2 delta)
    {
        delta = Vector2.zero;

        if (!TryInitMouseInput())
            return false;

        try
        {
            var mouse = _mouseCurrentProp.GetValue(null, null);
            if (mouse == null)
                return false;

            var deltaControl = _mouseDeltaProp.GetValue(mouse, null);
            if (deltaControl == null)
                return false;

            // Get the ReadValue method instead of property
            var readValueMethod = _tVector2Control.GetMethod("ReadValue", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            if (readValueMethod == null)
                return false;

            var value = readValueMethod.Invoke(deltaControl, null);
            if (value is Vector2 v)
            {
                delta = v;
                return true;
            }
        }
        catch (Exception ex)
        {
            ArthurRayPovMod.Log?.LogWarning($"ArthurRayPovBootstrap: Failed to get mouse delta: {ex.Message}");
        }

        return false;
    }

    private bool TryGetMouseRightButtonPressed(out bool isPressed)
    {
        isPressed = false;

        if (!TryInitMouseInput())
            return false;

        try
        {
            var mouse = _mouseCurrentProp.GetValue(null, null);
            if (mouse == null)
                return false;

            var rightButton = _mouseRightButtonProp.GetValue(mouse, null);
            if (rightButton == null)
                return false;

            var pressed = _buttonIsPressed.GetValue(rightButton, null);
            if (pressed is bool b)
            {
                isPressed = b;
                return true;
            }
        }
        catch (Exception ex)
        {
            ArthurRayPovMod.Log?.LogWarning($"ArthurRayPovBootstrap: Failed to get right button state: {ex.Message}");
        }

        return false;
    }

    private float NormalizeAngle(float angle)
    {
        // Normalize angle to -180 to 180 range
        while (angle > 180f) angle -= 360f;
        while (angle < -180f) angle += 360f;
        return angle;
    }

    private void DumpCameraDebugInfo()
    {
        try
        {
            ArthurRayPovMod.Log?.LogInfo("========== CAMERA DEBUG INFO ==========");

            // Get current main camera
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                ArthurRayPovMod.Log?.LogInfo($"Main Camera: {mainCam.name}");
                ArthurRayPovMod.Log?.LogInfo($"  Tag: {mainCam.tag}");
                ArthurRayPovMod.Log?.LogInfo($"  Position: {mainCam.transform.position}");
                ArthurRayPovMod.Log?.LogInfo($"  Rotation: {mainCam.transform.rotation.eulerAngles}");
                ArthurRayPovMod.Log?.LogInfo($"  Field of View: {mainCam.fieldOfView}");
                ArthurRayPovMod.Log?.LogInfo($"  Near Clip: {mainCam.nearClipPlane}");
                ArthurRayPovMod.Log?.LogInfo($"  Far Clip: {mainCam.farClipPlane}");
                ArthurRayPovMod.Log?.LogInfo($"  Culling Mask: {mainCam.cullingMask}");
                ArthurRayPovMod.Log?.LogInfo($"  Depth: {mainCam.depth}");
                ArthurRayPovMod.Log?.LogInfo($"  Render Path: {mainCam.renderingPath}");
                ArthurRayPovMod.Log?.LogInfo($"  HDR: {mainCam.allowHDR}, MSAA: {mainCam.allowMSAA}");
                ArthurRayPovMod.Log?.LogInfo($"  Clear Flags: {mainCam.clearFlags}");

                // Log all components on the camera GameObject
                ArthurRayPovMod.Log?.LogInfo($"  Components on {mainCam.name}:");
                var components = mainCam.GetComponents<Component>();
                foreach (var comp in components)
                {
                    if (comp != null)
                    {
                        var typeName = comp.GetType().FullName ?? comp.GetType().Name;
                        ArthurRayPovMod.Log?.LogInfo($"    - {typeName}");
                    }
                }

                // Check parent hierarchy
                var parent = mainCam.transform.parent;
                if (parent != null)
                {
                    ArthurRayPovMod.Log?.LogInfo($"  Parent: {parent.name}");
                    var parentComps = parent.GetComponents<Component>();
                    ArthurRayPovMod.Log?.LogInfo($"  Parent Components:");
                    foreach (var comp in parentComps)
                    {
                        if (comp != null)
                        {
                            var typeName = comp.GetType().FullName ?? comp.GetType().Name;
                            ArthurRayPovMod.Log?.LogInfo($"    - {typeName}");
                        }
                    }
                }
                else
                {
                    ArthurRayPovMod.Log?.LogInfo($"  Parent: NONE");
                }
            }
            else
            {
                ArthurRayPovMod.Log?.LogWarning("No main camera found!");
            }

            // If custom camera is active, dump its info too
            if (_customCameraActive && _customCamera != null)
            {
                ArthurRayPovMod.Log?.LogInfo($"\nCustom Camera: {_customCamera.name}");
                ArthurRayPovMod.Log?.LogInfo($"  Tag: {_customCamera.tag}");
                ArthurRayPovMod.Log?.LogInfo($"  Position: {_customCamera.transform.position}");
                ArthurRayPovMod.Log?.LogInfo($"  Rotation: {_customCamera.transform.rotation.eulerAngles}");
                ArthurRayPovMod.Log?.LogInfo($"  Field of View: {_customCamera.fieldOfView}");
                ArthurRayPovMod.Log?.LogInfo($"  Near Clip: {_customCamera.nearClipPlane}");
                ArthurRayPovMod.Log?.LogInfo($"  Far Clip: {_customCamera.farClipPlane}");
                ArthurRayPovMod.Log?.LogInfo($"  Culling Mask: {_customCamera.cullingMask}");
                ArthurRayPovMod.Log?.LogInfo($"  Depth: {_customCamera.depth}");

                var customParent = _customCamera.transform.parent;
                if (customParent != null)
                {
                    ArthurRayPovMod.Log?.LogInfo($"  Parent: {customParent.name}");
                }
                else
                {
                    ArthurRayPovMod.Log?.LogInfo($"  Parent: NONE");
                }

                var customComps = _customCamera.GetComponents<Component>();
                ArthurRayPovMod.Log?.LogInfo($"  Components on {_customCamera.name}:");
                foreach (var comp in customComps)
                {
                    if (comp != null)
                    {
                        var typeName = comp.GetType().FullName ?? comp.GetType().Name;
                        ArthurRayPovMod.Log?.LogInfo($"    - {typeName}");
                    }
                }
            }

            ArthurRayPovMod.Log?.LogInfo("========== END DEBUG INFO ==========");
        }
        catch (Exception ex)
        {
            ArthurRayPovMod.Log?.LogError($"Failed to dump camera debug info: {ex}");
        }
    }

    private void ActivatePlayerPov(bool autoFollowBallCarrier)
    {
        if (!EnableCustomCamera())
            return;

        var stateChanged = _cameraMode != CameraMode.PlayerPov || !_customCameraActive || _autoFollowBallCarrier != autoFollowBallCarrier;

        _cameraMode = CameraMode.PlayerPov;
        _autoFollowBallCarrier = autoFollowBallCarrier;
        _currentManager = null;
        _currentManagerIndex = -1;
        _managerFreeLookEnabled = false;
        _managerFreeLookLocked = false;

        if (autoFollowBallCarrier)
        {
            _currentPlayer = null;
            _currentPlayerIndex = -1;
        }

        EnsurePlayerList(forceRefresh: autoFollowBallCarrier);

        if (!_autoFollowBallCarrier && _players.Count > 0)
        {
            if (_currentPlayerIndex < 0 || _currentPlayerIndex >= _players.Count)
                _currentPlayerIndex = 0;

            _currentPlayer = _players[_currentPlayerIndex];
        }

        if (stateChanged)
        {
            var modeLabel = autoFollowBallCarrier ? "ball-carrier auto follow" : "manual selection";
            ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Player POV camera active ({modeLabel}).");
        }
    }

    private void ActivateManagerPov()
    {
        if (!EnableCustomCamera())
            return;

        var stateChanged = _cameraMode != CameraMode.ManagerPov || !_customCameraActive;

        _cameraMode = CameraMode.ManagerPov;
        _autoFollowBallCarrier = false;
        _currentPlayer = null;
        _currentPlayerIndex = -1;
        _managerFreeLookEnabled = false;
        _managerFreeLookLocked = false;

        EnsureManagerList(forceRefresh: true);

        if (_managers.Count == 0)
        {
            ArthurRayPovMod.Log?.LogWarning("ArthurRayPovBootstrap: No managers found for POV camera.");
            _currentManager = null;
            _currentManagerIndex = -1;
            return;
        }

        if (_currentManagerIndex < 0 || _currentManagerIndex >= _managers.Count)
            _currentManagerIndex = 0;

        _currentManager = _managers[_currentManagerIndex];
        _loggedMissingManagerOnce = false;

        if (stateChanged && _currentManager != null)
        {
            var label = string.IsNullOrEmpty(_currentManager.DisplayName) ? "Manager" : _currentManager.DisplayName;
            ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Manager POV camera active ({label}).");
        }
    }

    private void ActivateFreeWalk()
    {
        if (!EnableCustomCamera())
            return;

        var stateChanged = _cameraMode != CameraMode.FreeWalk || !_customCameraActive;

        _cameraMode = CameraMode.FreeWalk;
        _autoFollowBallCarrier = false;
        _currentPlayer = null;
        _currentPlayerIndex = -1;
        _currentManager = null;
        _currentManagerIndex = -1;

        // Reset debug flags
        _loggedFreeWalkActive = false;
        _loggedWasdInput = false;
        _loggedSprintInput = false;

        // Initialize Free Walk camera
        if (!_freeWalkEnabled || stateChanged)
        {
            // Start 2 meters from the manager POV camera position
            EnsureManagerList(forceRefresh: true);
            Vector3 startPosition = Vector3.zero;
            float startYaw = 0f;

            if (_managers.Count > 0)
            {
                var manager = _managers[0];
                if (manager != null && manager.IsValid)
                {
                    var headPosition = GetAvatarHeadPosition(manager);
                    if (headPosition != Vector3.zero)
                    {
                        var forward = manager.Root != null ? manager.Root.forward : Vector3.forward;
                        forward.y = 0f;
                        if (forward.sqrMagnitude < 0.0001f)
                            forward = Vector3.forward;
                        else
                            forward.Normalize();

                        // Get manager camera position
                        var managerCamPos = headPosition - forward * ManagerPovForwardOffset + Vector3.up * ManagerPovVerticalOffset;

                        // Spawn 1 meter to the right of manager
                        var right = new Vector3(forward.z, 0, -forward.x);
                        startPosition = new Vector3(managerCamPos.x, FreeWalkHeight, managerCamPos.z) + right * 1f;

                        // Look in same direction as manager
                        startYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                    }
                }
            }

            // Fallback if no manager found
            if (startPosition == Vector3.zero)
            {
                EnsureBallReference();
                if (_ball != null)
                {
                    var ballPos = _ball.transform.position;
                    startPosition = new Vector3(
                        ballPos.x < 0 ? -ManagerSidelineOffset : ManagerSidelineOffset,
                        FreeWalkHeight,
                        ballPos.z
                    );
                    startYaw = ballPos.x < 0 ? 90f : -90f;
                }
                else
                {
                    startPosition = new Vector3(-ManagerSidelineOffset, FreeWalkHeight, 0);
                    startYaw = 90f;
                }
            }

            _freeWalkPosition = startPosition;
            _freeWalkYaw = startYaw;
            _freeWalkPitch = 0f;
            _freeWalkVelocity = Vector3.zero;
            _freeWalkMouseLocked = true;
            _freeWalkEnabled = true;
        }

        if (stateChanged)
        {
            ArthurRayPovMod.Log?.LogInfo("ArthurRayPovBootstrap: Free Walk camera active (WASD to move, L to lock mouse).");
        }
    }

    private void ActivateDrone()
    {
        if (!EnableCustomCamera())
            return;

        var stateChanged = _cameraMode != CameraMode.Drone || !_customCameraActive;

        _cameraMode = CameraMode.Drone;
        _autoFollowBallCarrier = false;
        _currentPlayer = null;
        _currentPlayerIndex = -1;
        _currentManager = null;
        _currentManagerIndex = -1;

        // Reset debug flags
        _loggedDroneActive = false;

        // Initialize Drone camera
        if (!_droneEnabled || stateChanged)
        {
            // Start on the ground near the ball
            EnsureBallReference();
            Vector3 startPosition = Vector3.zero;
            float startYaw = 0f;

            if (_ball != null)
            {
                var ballPos = _ball.transform.position;
                // Start 10 meters away from ball, on the ground
                startPosition = new Vector3(ballPos.x - 10f, DroneMinHeight, ballPos.z);
                // Look toward ball
                var toBall = ballPos - startPosition;
                startYaw = Mathf.Atan2(toBall.x, toBall.z) * Mathf.Rad2Deg;
            }
            else
            {
                // Default to sideline if no ball found
                startPosition = new Vector3(-ManagerSidelineOffset, DroneMinHeight, 0);
                startYaw = 90f;  // Look toward center
            }

            _dronePosition = startPosition;
            _droneYaw = startYaw;
            _dronePitch = 0f;
            _droneVelocity = Vector3.zero;
            _droneEnabled = true;
        }

        if (stateChanged)
        {
            ArthurRayPovMod.Log?.LogInfo("ArthurRayPovBootstrap: Drone camera active (WASD to fly, E/Q for up/down, Shift to sprint).");
        }
    }

    private void CycleManager(int direction)
    {
        if (direction == 0)
            return;

        EnsureManagerList(forceRefresh: _managers.Count == 0);

        if (_managers.Count == 0)
        {
            ArthurRayPovMod.Log?.LogWarning("ArthurRayPovBootstrap: No managers found to cycle POV camera.");
            return;
        }

        if (!_customCameraActive || _cameraMode != CameraMode.ManagerPov)
        {
            ActivateManagerPov();
        }

        if (_managers.Count == 0 || _currentManager == null)
            return;

        if (_currentManagerIndex < 0 || _currentManagerIndex >= _managers.Count)
        {
            _currentManagerIndex = direction > 0 ? 0 : _managers.Count - 1;
        }
        else
        {
            _currentManagerIndex = (_currentManagerIndex + direction) % _managers.Count;
            if (_currentManagerIndex < 0)
                _currentManagerIndex += _managers.Count;
        }

        _currentManager = _managers[_currentManagerIndex];
        _loggedMissingManagerOnce = false;

        var label = string.IsNullOrEmpty(_currentManager.DisplayName) ? "Manager" : _currentManager.DisplayName;
        ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Manager POV camera active ({label}).");
    }

    private void CyclePlayer(int direction)
    {
        if (direction == 0)
            return;

        EnsurePlayerList(forceRefresh: _players.Count == 0);

        if (_players.Count == 0)
        {
            ArthurRayPovMod.Log?.LogWarning("ArthurRayPovBootstrap: No players found to cycle POV camera.");
            return;
        }

        if (!_customCameraActive || _cameraMode != CameraMode.PlayerPov || _autoFollowBallCarrier)
        {
            ActivatePlayerPov(autoFollowBallCarrier: false);
        }

        if (_players.Count == 0)
            return;

        if (_currentPlayerIndex < 0 || _currentPlayerIndex >= _players.Count)
        {
            _currentPlayerIndex = direction > 0 ? 0 : _players.Count - 1;
        }
        else
        {
            _currentPlayerIndex = (_currentPlayerIndex + direction) % _players.Count;
            if (_currentPlayerIndex < 0)
                _currentPlayerIndex += _players.Count;
        }

        _currentPlayer = _players[_currentPlayerIndex];
        _autoFollowBallCarrier = false;
        ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: POV switched to {_currentPlayer.DisplayName}.");
    }

    private void UpdatePlayerPovCamera()
    {
        if (!_customCameraActive || _customCamera == null)
            return;

        EnsureBallReference();
        EnsurePlayerList();

        if (_autoFollowBallCarrier)
        {
            var carrier = FindClosestPlayerToBall();
            if (carrier != null)
            {
                SetCurrentPlayer(carrier);
            }
        }

        if (_currentPlayer == null || !_currentPlayer.IsValid)
        {
            if (!_loggedMissingPlayerOnce)
            {
                ArthurRayPovMod.Log?.LogWarning("ArthurRayPovBootstrap: POV target missing; awaiting next valid player.");
                _loggedMissingPlayerOnce = true;
            }

            if (_ball != null)
            {
                var fallbackPosition = _ball.position + Vector3.up * 1.6f;
                _customCamera.transform.position = fallbackPosition;
                _customCamera.transform.LookAt(_ball);
            }
            return;
        }

        _loggedMissingPlayerOnce = false;

        var headPosition = GetAvatarHeadPosition(_currentPlayer);
        var forward = _currentPlayer.Root != null ? _currentPlayer.Root.forward : Vector3.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;
        else
            forward.Normalize();

        var cameraPosition = headPosition - forward * PlayerPovForwardOffset + Vector3.up * PlayerPovVerticalOffset;

        _customCamera.transform.position = cameraPosition;

        Vector3 lookTarget;
        if (_ball != null)
        {
            lookTarget = _ball.position + Vector3.up * PlayerPovLookHeightOffset;
        }
        else
        {
            lookTarget = headPosition + forward * 7.5f + Vector3.up * (PlayerPovLookHeightOffset + 0.6f);
        }

        var lookDirection = lookTarget - headPosition;
        if (lookDirection.sqrMagnitude < 0.0001f)
        {
            lookDirection = forward + Vector3.up * PlayerPovLookHeightOffset;
        }

        _customCamera.transform.rotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
    }

    private void UpdateManagerPovCamera()
    {
        if (!_customCameraActive || _customCamera == null)
            return;

        EnsureBallReference();
        EnsureManagerList();

        var fallbackFocus = _customCamera.transform.position + _customCamera.transform.forward * 5f;
        var smoothedBallGround = GetStableBallGroundPosition(fallbackFocus);

        var hasAnchor = false;

        if (_managers.Count > 0)
        {
            if (_currentManager == null || !_currentManager.IsValid || _currentManagerIndex < 0 || _currentManagerIndex >= _managers.Count)
            {
                _currentManager = _managers[0];
                _currentManagerIndex = 0;
            }

            if (_currentManager != null && _currentManager.IsValid)
            {
                var headPosition = GetAvatarHeadPosition(_currentManager);
                if (headPosition != Vector3.zero)
                {
                    _loggedMissingManagerOnce = false;

                    var forward = _currentManager.Root != null ? _currentManager.Root.forward : Vector3.forward;
                    forward.y = 0f;
                    if (forward.sqrMagnitude < 0.0001f)
                        forward = Vector3.forward;
                    else
                        forward.Normalize();

                    var cameraPosition = headPosition - forward * ManagerPovForwardOffset + Vector3.up * ManagerPovVerticalOffset;
                    _customCamera.transform.position = cameraPosition;

                    // Apply free look rotation from mouse input
                    _customCamera.transform.rotation = Quaternion.Euler(_managerFreeLookPitch, _managerFreeLookYaw, 0f);
                    hasAnchor = true;
                }
                else if (!_loggedMissingManagerOnce)
                {
                    ArthurRayPovMod.Log?.LogWarning("ArthurRayPovBootstrap: Manager POV target missing head transform.");
                    _loggedMissingManagerOnce = true;
                }
            }
        }
        else
        {
            _currentManager = null;
            _currentManagerIndex = -1;
        }

        if (hasAnchor)
            return;

        _loggedMissingManagerOnce = false;

        var ballPosition = smoothedBallGround;

        Vector3 fieldForward = Vector3.forward;
        Vector3 fieldRight = Vector3.right;
        if (_matchBuilder != null)
        {
            fieldForward = _matchBuilder.forward;
            fieldRight = _matchBuilder.right;
        }

        fieldForward.y = 0f;
        fieldRight.y = 0f;

        if (fieldForward.sqrMagnitude < 0.0001f)
            fieldForward = Vector3.forward;
        else
            fieldForward.Normalize();

        if (fieldRight.sqrMagnitude < 0.0001f)
            fieldRight = Vector3.right;
        else
            fieldRight.Normalize();

        const float sidelineSign = -1f;
        var lateralOffset = fieldRight * ManagerSidelineOffset * sidelineSign;
        var backwardOffset = fieldForward * ManagerSidelineBackOffset;
        var cameraPos = ballPosition + lateralOffset - backwardOffset + Vector3.up * ManagerSidelineHeight;

        _customCamera.transform.position = cameraPos;

        // Apply free look rotation from mouse input (fallback case)
        _customCamera.transform.rotation = Quaternion.Euler(_managerFreeLookPitch, _managerFreeLookYaw, 0f);
    }

    private void UpdateFreeWalkCamera()
    {
        if (!_customCameraActive || _customCamera == null)
            return;

        // Simply apply the free walk position and rotation
        _customCamera.transform.position = _freeWalkPosition;
        _customCamera.transform.rotation = Quaternion.Euler(_freeWalkPitch, _freeWalkYaw, 0f);
    }

    private void UpdateDroneCamera()
    {
        if (!_customCameraActive || _customCamera == null)
            return;

        // Simply apply the drone position and rotation
        _customCamera.transform.position = _dronePosition;
        _customCamera.transform.rotation = Quaternion.Euler(_dronePitch, _droneYaw, 0f);
    }

    private bool IsMatch3DViewActive()
    {
        EnsureBallReference();
        var now = Time.unscaledTime;
        var hadBallReference = _ball != null;

        if (_ball != null)
        {
            var ballObject = _ball.gameObject;
            if (ballObject == null)
            {
                _ball = null;
            }
            else
            {
                var isActive = ballObject.activeSelf && ballObject.activeInHierarchy;
                if (isActive)
                {
                    _ballLastActiveTime = now;
                    return true;
                }

                if (_hasSeenBall)
                {
                    if (now - _ballLastActiveTime <= BallStateGraceSeconds)
                        return _lastMatch3DActive;
                    return false;
                }
            }
        }

        if (_ball == null && hadBallReference)
        {
            if (_hasSeenBall)
            {
                if (now - _ballLastActiveTime <= BallStateGraceSeconds)
                    return _lastMatch3DActive;
                return false;
            }
        }

        if (_hasSeenBall)
            return false;

        if (_matchBuilder == null)
        {
            var builderGo = GameObject.Find(MatchBuilderRoot);
            _matchBuilder = builderGo != null ? builderGo.transform : null;
        }

        if (_matchBuilder == null)
            return false;

        var builderObject = _matchBuilder.gameObject;
        if (builderObject == null)
        {
            _matchBuilder = null;
            return false;
        }

        return builderObject.activeInHierarchy;
    }

    private void RememberCurrentCustomState()
    {
        if (!_customCameraActive || _cameraMode == CameraMode.None)
        {
            _pendingRestoreState = default;
            return;
        }

        _pendingRestoreState = new CustomCameraState
        {
            HasState = true,
            Mode = _cameraMode,
            AutoFollowBallCarrier = _autoFollowBallCarrier,
            PlayerInstanceId = _currentPlayer?.InstanceId ?? -1,
            ManagerInstanceId = _currentManager?.InstanceId ?? -1
        };
    }

    private void RestorePendingCustomState()
    {
        var state = _pendingRestoreState;
        _pendingRestoreState = default;
        _restoreOnNext3D = false;

        if (!state.HasState)
            return;

        try
        {
            switch (state.Mode)
            {
                case CameraMode.PlayerPov:
                    if (!state.AutoFollowBallCarrier && state.PlayerInstanceId > 0)
                        TryRestorePlayerSelection(state.PlayerInstanceId, forceRefresh: true);

                    ActivatePlayerPov(state.AutoFollowBallCarrier);

                    if (!state.AutoFollowBallCarrier && state.PlayerInstanceId > 0)
                        TryRestorePlayerSelection(state.PlayerInstanceId, forceRefresh: false);
                    break;

                case CameraMode.ManagerPov:
                    if (state.ManagerInstanceId > 0)
                        TryRestoreManagerSelection(state.ManagerInstanceId, forceRefresh: true);

                    ActivateManagerPov();

                    if (state.ManagerInstanceId > 0)
                        TryRestoreManagerSelection(state.ManagerInstanceId, forceRefresh: false);
                    break;

                default:
                    break;
            }

            var restored = _customCameraActive && _cameraMode == state.Mode && state.Mode != CameraMode.None;
            if (restored)
                ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Restored {state.Mode} POV after 3D view returned.");
            else
                ArthurRayPovMod.Log?.LogInfo("ArthurRayPovBootstrap: 3D view returned; keeping default camera.");
        }
        catch (Exception ex)
        {
            ArthurRayPovMod.Log?.LogWarning($"ArthurRayPovBootstrap: Failed to restore POV after 3D return: {ex}");
        }
    }

    private void TryRestorePlayerSelection(int instanceId, bool forceRefresh)
    {
        if (instanceId <= 0)
            return;

        EnsurePlayerList(forceRefresh);

        if (_players.Count == 0)
            return;

        var index = _players.FindIndex(p => p.InstanceId == instanceId);
        if (index < 0)
            return;

        _currentPlayerIndex = index;
        _currentPlayer = _players[index];
        _autoFollowBallCarrier = false;
    }

    private void TryRestoreManagerSelection(int instanceId, bool forceRefresh)
    {
        if (instanceId <= 0)
            return;

        EnsureManagerList(forceRefresh);

        if (_managers.Count == 0)
            return;

        var index = _managers.FindIndex(m => m.InstanceId == instanceId);
        if (index < 0)
            return;

        _currentManagerIndex = index;
        _currentManager = _managers[index];
        _loggedMissingManagerOnce = false;
    }

    private Vector3 GetStableBallGroundPosition(Vector3 fallback)
    {
        var groundY = _matchBuilder != null ? _matchBuilder.position.y : 0f;
        var fallbackGround = new Vector3(fallback.x, groundY, fallback.z);
        var deltaTime = Time.unscaledDeltaTime;
        var lerpFactor = deltaTime <= 0f ? 1f : 1f - Mathf.Exp(-deltaTime / ManagerBallFollowSmoothTime);

        if (_ball != null)
        {
            var target = _ball.position;
            target.y = groundY;

            if (!_hasSmoothedBall)
            {
                _smoothedBallPosition = target;
                _hasSmoothedBall = true;
                return _smoothedBallPosition;
            }

            _smoothedBallPosition = Vector3.Lerp(_smoothedBallPosition, target, lerpFactor);
            return _smoothedBallPosition;
        }

        if (!_hasSmoothedBall)
        {
            _smoothedBallPosition = fallbackGround;
            _hasSmoothedBall = true;
            return _smoothedBallPosition;
        }

        _smoothedBallPosition = Vector3.Lerp(_smoothedBallPosition, fallbackGround, lerpFactor);
        return _smoothedBallPosition;
    }

    private void ClearPendingRestore()
    {
        _restoreOnNext3D = false;
        _pendingRestoreState = default;
    }

    private void EnsureBallReference()
    {
        if (_ball != null)
        {
            var ballObject = _ball.gameObject;
            if (ballObject == null)
            {
                _ball = null;
            }
            else if (!_hasSeenBall)
            {
                _hasSeenBall = true;
                if (ballObject.activeSelf && ballObject.activeInHierarchy)
                    _ballLastActiveTime = Time.unscaledTime;
            }
        }

        if (_ball == null)
        {
            GameObject ballGo = null;
            foreach (var path in BallObjectPaths)
            {
                ballGo = GameObject.Find(path);
                if (ballGo != null)
                    break;
            }

            if (ballGo == null)
                ballGo = FindBallInMatchBuilder();

            _ball = ballGo != null ? ballGo.transform : null;
            if (_ball != null)
            {
                _hasSeenBall = true;
                _ballLastActiveTime = Time.unscaledTime;
            }
        }
    }

    private GameObject FindBallInMatchBuilder()
    {
        if (_matchBuilder == null)
        {
            var builderGo = GameObject.Find(MatchBuilderRoot);
            _matchBuilder = builderGo != null ? builderGo.transform : null;
        }

        if (_matchBuilder == null)
            return null;

        foreach (var transform in EnumerateHierarchy(_matchBuilder, includeInactive: true))
        {
            if (transform == null)
                continue;

            var name = transform.name;
            if (string.IsNullOrEmpty(name))
                continue;

            foreach (var candidate in BallObjectNames)
            {
                if (string.Equals(name, candidate, StringComparison.Ordinal))
                    return transform.gameObject;
            }

            if (name.StartsWith("BallPrefab", StringComparison.Ordinal))
                return transform.gameObject;
        }

        return null;
    }

    private void EnsurePlayerList(bool forceRefresh = false)
    {
        var now = Time.time;
        if (forceRefresh || _players.Count == 0 || now >= _nextPlayerScanTime)
        {
            _nextPlayerScanTime = now + 1.5f;
            RefreshPlayerList();
        }
        else
        {
            _players.RemoveAll(p => !p.IsValid);
        }
    }

    private void EnsureManagerList(bool forceRefresh = false)
    {
        var now = Time.time;
        if (forceRefresh || _managers.Count == 0 || now >= _nextManagerScanTime)
        {
            _nextManagerScanTime = now + 2f;
            RefreshManagerList();
        }
        else
        {
            _managers.RemoveAll(m => !m.IsValid);
        }
    }

    private void RefreshPlayerList()
    {
        try
        {
            if (_matchBuilder == null)
            {
                var builderGo = GameObject.Find(MatchBuilderRoot);
                _matchBuilder = builderGo != null ? builderGo.transform : null;
            }

            if (_matchBuilder == null)
                return;

            var candidates = new List<Avatar>();
            var seen = new HashSet<int>();

            foreach (var transform in EnumerateHierarchy(_matchBuilder, includeInactive: true))
            {
                if (transform == _matchBuilder)
                    continue;

                var animator = SafeGetComponent<Animator>(transform);
                if (animator == null)
                    continue;

                var root = animator.transform;
                if (!root.gameObject.activeInHierarchy)
                    continue;

                if (!IsLikelyPlayer(root))
                    continue;

                var instanceId = root.gameObject.GetInstanceID();
                if (!seen.Add(instanceId))
                    continue;
                var head = TryGetHead(animator);
                if (head == null)
                    head = FindHeadTransform(root);

                var displayName = CleanDisplayName(root.gameObject.name);
                candidates.Add(new Avatar
                {
                    Root = root,
                    Head = head,
                    DisplayName = displayName,
                    InstanceId = instanceId
                });
            }

            if (candidates.Count > 0)
            {
                candidates.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
                _players.Clear();
                _players.AddRange(candidates);

                if (_currentPlayer != null)
                {
                    var index = _players.FindIndex(p => p.InstanceId == _currentPlayer.InstanceId);
                    if (index >= 0)
                    {
                        _currentPlayerIndex = index;
                        _currentPlayer = _players[index];
                    }
                    else if (_autoFollowBallCarrier)
                    {
                        _currentPlayer = null;
                        _currentPlayerIndex = -1;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            ArthurRayPovMod.Log?.LogError($"ArthurRayPovBootstrap: RefreshPlayerList failed: {ex}");
        }
    }

    private void RefreshManagerList()
    {
        try
        {
            if (_matchBuilder == null)
            {
                var builderGo = GameObject.Find(MatchBuilderRoot);
                _matchBuilder = builderGo != null ? builderGo.transform : null;
            }

            if (_matchBuilder == null)
                return;

            var candidates = new List<Avatar>();
            var seen = new HashSet<int>();

            foreach (var transform in EnumerateHierarchy(_matchBuilder, includeInactive: true))
            {
                if (transform == _matchBuilder)
                    continue;

                var animator = SafeGetComponent<Animator>(transform);
                if (animator == null)
                    continue;

                var root = animator.transform;
                if (!root.gameObject.activeInHierarchy)
                    continue;

                if (!IsLikelyManager(root))
                    continue;

                var instanceId = root.gameObject.GetInstanceID();
                if (!seen.Add(instanceId))
                    continue;
                var head = TryGetHead(animator);
                if (head == null)
                    head = FindHeadTransform(root);

                var displayName = CleanDisplayName(root.gameObject.name);
                candidates.Add(new Avatar
                {
                    Root = root,
                    Head = head,
                    DisplayName = displayName,
                    InstanceId = instanceId
                });
            }

            _managers.Clear();

            if (candidates.Count > 0)
            {
                candidates.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
                _managers.AddRange(candidates);

                if (_currentManager != null)
                {
                    var index = _managers.FindIndex(m => m.InstanceId == _currentManager.InstanceId);
                    if (index >= 0)
                    {
                        _currentManagerIndex = index;
                        _currentManager = _managers[index];
                    }
                    else
                    {
                        _currentManagerIndex = 0;
                        _currentManager = _managers[0];
                    }
                }
                else if (_managers.Count > 0)
                {
                    _currentManagerIndex = 0;
                    _currentManager = _managers[0];
                }
            }
            else
            {
                _currentManager = null;
                _currentManagerIndex = -1;
            }
        }
        catch (Exception ex)
        {
            ArthurRayPovMod.Log?.LogError($"ArthurRayPovBootstrap: RefreshManagerList failed: {ex}");
        }
    }

    private Avatar FindClosestPlayerToBall()
    {
        if (_ball == null || _players.Count == 0)
            return null;

        var ballPosition = _ball.position;
        Avatar closest = null;
        var bestDistance = float.MaxValue;

        foreach (var player in _players)
        {
            if (!player.IsValid)
                continue;

            var head = GetAvatarHeadPosition(player);
            var distance = (head - ballPosition).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                closest = player;
            }
        }

        return closest;
    }

    private void SetCurrentPlayer(Avatar candidate)
    {
        if (candidate == null || !candidate.IsValid)
            return;

        var index = _players.FindIndex(p => p.InstanceId == candidate.InstanceId);
        if (index >= 0)
        {
            _currentPlayerIndex = index;
            _currentPlayer = _players[index];
        }
        else
        {
            _currentPlayer = candidate;
            _currentPlayerIndex = -1;
        }
    }

    private Vector3 GetAvatarHeadPosition(Avatar player)
    {
        if (player == null)
            return Vector3.zero;

        if (player.Head != null)
            return player.Head.position;

        if (player.Root != null)
            return player.Root.position + Vector3.up * 1.7f;

        return Vector3.zero;
    }

    private Transform FindHeadTransform(Transform root)
    {
        if (root == null)
            return null;

        foreach (var child in EnumerateHierarchy(root, includeInactive: true))
        {
            if (child == root)
                continue;

            if (string.IsNullOrEmpty(child.name))
                continue;

            if (child.name.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0)
                return child;
        }

        return null;
    }

    private bool IsLikelyPlayer(Transform candidate)
    {
        if (candidate == null)
            return false;

        if (MatchesPlayerKeyword(candidate.name))
            return true;

        var parent = candidate.parent;
        var depth = 0;
        while (parent != null && depth < 3)
        {
            if (MatchesPlayerKeyword(parent.name))
                return true;
            parent = parent.parent;
            depth++;
        }

        return false;
    }

    private bool IsLikelyManager(Transform candidate)
    {
        if (candidate == null)
            return false;

        if (MatchesManagerKeyword(candidate.name))
            return true;

        var parent = candidate.parent;
        var depth = 0;
        while (parent != null && depth < 4)
        {
            if (MatchesManagerKeyword(parent.name))
                return true;
            parent = parent.parent;
            depth++;
        }

        return false;
    }

    private bool MatchesPlayerKeyword(string value)
    {
        if (string.IsNullOrEmpty(value))
            return false;

        var lower = value.ToLowerInvariant();
        return lower.Contains("player") ||
               lower.Contains("goalkeeper") ||
               lower.Contains("goalie") ||
               lower.Contains("forward") ||
               lower.Contains("striker") ||
               lower.Contains("winger") ||
               lower.Contains("midfield") ||
               lower.Contains("midfielder") ||
               lower.Contains("defender") ||
               lower.Contains("attacker");
    }

    private bool MatchesManagerKeyword(string value)
    {
        if (string.IsNullOrEmpty(value))
            return false;

        var lower = value.ToLowerInvariant();
        return lower.Contains("manager") ||
               lower.Contains("coach") ||
               lower.Contains("staff") ||
               lower.Contains("gaffer") ||
               lower.Contains("assistant") ||
               lower.Contains("technical") ||
               lower.Contains("touchline") ||
               lower.Contains("sideline");
    }

    private string CleanDisplayName(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return "Unknown Person";

        var cleaned = raw.Replace("(Clone)", string.Empty);
        cleaned = cleaned.Replace("_", " ");
        return cleaned.Trim();
    }

    private Transform TryGetHead(Animator animator)
    {
        if (animator == null)
            return null;

        try
        {
            if (animator.isHuman)
            {
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                if (head != null)
                    return head;
            }
        }
        catch
        {
            // ignore IL2CPP issues
        }

        return null;
    }

    private IEnumerable<Transform> EnumerateHierarchy(Transform root, bool includeInactive)
    {
        if (root == null)
            yield break;

        var stack = new Stack<Transform>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            var current = stack.Pop();

            if (current != root)
            {
                if (includeInactive || current.gameObject.activeInHierarchy)
                    yield return current;
            }

            for (int i = current.childCount - 1; i >= 0; i--)
            {
                var child = current.GetChild(i);
                if (child != null)
                    stack.Push(child);
            }
        }
    }

    private T SafeGetComponent<T>(Transform transform) where T : Component
    {
        if (transform == null)
            return null;

        try
        {
            return transform.GetComponent<T>();
        }
        catch
        {
            return null;
        }
    }

    private void OnGUI()
    {
        if (!_customCameraActive)
            return;

        string label = null;
        if (_cameraMode == CameraMode.PlayerPov)
        {
            if (_currentPlayer != null && !string.IsNullOrEmpty(_currentPlayer.DisplayName))
            {
                label = _currentPlayer.DisplayName;
            }
            else
            {
                EnsureBallReference();
                EnsurePlayerList();
                var carrier = FindClosestPlayerToBall();
                if (carrier != null && !string.IsNullOrEmpty(carrier.DisplayName))
                    label = carrier.DisplayName;
            }
        }
        else if (_cameraMode == CameraMode.ManagerPov)
        {
            EnsureBallReference();
            EnsurePlayerList();
            var focus = FindClosestPlayerToBall();
            if (focus != null && !string.IsNullOrEmpty(focus.DisplayName))
                label = focus.DisplayName;
        }

        if (!string.IsNullOrEmpty(label))
        {
            var canonical = label.Trim();
            var lower = canonical.ToLowerInvariant();
            var squashed = lower.Replace(" ", string.Empty);
            if (lower.Contains("player 3d") ||
                lower.Contains("player-3d") ||
                lower.Contains("player_3d") ||
                squashed.Contains("player3d"))
            {
                return;
            }
        }

        if (string.IsNullOrEmpty(label))
            return;

        if (_hudStyle == null)
        {
            _hudStyle = new GUIStyle();

            if (GUI.skin != null && GUI.skin.label != null)
            {
                _hudStyle.font = GUI.skin.label.font;
                _hudStyle.richText = GUI.skin.label.richText;
            }

            _hudStyle.fontSize = 24;
            _hudStyle.alignment = TextAnchor.UpperRight;
            _hudStyle.fontStyle = FontStyle.Bold;
            _hudStyle.normal.textColor = Color.white;
        }

        var width = 280f;
        var rectX = Mathf.Max(Screen.width * 0.75f - width, 0f);
        var rect = new Rect(rectX, 20f, width, 28f);
        GUI.Label(rect, label, _hudStyle);
    }
    
    private bool EnableCustomCamera()
    {
        string previousCustomTag = null;
        try
        {
            if (_customCamera != null)
            {
                previousCustomTag = _customCamera.tag;
                if (_customCamera.tag == "MainCamera")
                {
                    _customCamera.tag = "Untagged";
                }
            }

            // NOTE: IL2CPP runtime used by FM26 strips many reflection helpers
            // (FindObjectsOfType<T>, Camera.allCameras, Scene.GetRootGameObjects, etc.).
            // Always rely on the simple Camera.main/tag lookup to avoid MissingMethodException.
            var mainCameraCandidate = Camera.main;
            if (mainCameraCandidate == _customCamera)
            {
                mainCameraCandidate = null;
            }

            if (mainCameraCandidate == null)
            {
                var mainTagged = GameObject.FindWithTag("MainCamera");
                if (mainTagged != null)
                {
                    var cam = SafeGetComponent<Camera>(mainTagged.transform);
                    if (cam != null && cam != _customCamera)
                        mainCameraCandidate = cam;
                }
            }

            if (mainCameraCandidate == null && _lastMainCamera != null && _lastMainCamera != _customCamera)
            {
                mainCameraCandidate = _lastMainCamera;
            }

            _lastMainCamera = mainCameraCandidate;
            EnsureBallReference();

            if (_customCamera == null)
            {
                var go = new GameObject("ArthurRayCam_Custom");
                _customCamera = go.AddComponent<Camera>();
                DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                go.tag = "MainCamera";
            }
            else
            {
                _customCamera.tag = "MainCamera";
            }

            if (copySettingsFromMain && _lastMainCamera != null)
            {
                try
                {
                    _customCamera.fieldOfView = _lastMainCamera.fieldOfView;
                    _customCamera.nearClipPlane = _lastMainCamera.nearClipPlane;
                    // Force far clip to 5000 for full stadium visibility (crowds!)
                    _customCamera.farClipPlane = 5000f;
                    _customCamera.allowHDR = _lastMainCamera.allowHDR;
                    _customCamera.allowMSAA = _lastMainCamera.allowMSAA;
                    _customCamera.clearFlags = _lastMainCamera.clearFlags;
                    _customCamera.backgroundColor = _lastMainCamera.backgroundColor;
                    _customCamera.cullingMask = _lastMainCamera.cullingMask;
                    _customCamera.depth = 1f;  // Render after main camera (which is at -1000)

                    ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Set custom camera Far Clip to 5000 for full crowd rendering.");
                }
                catch
                {
                    /* ignore per-field copy issues on IL2CPP */
                }
            }

            // Parent to MatchPlaybackController for crowd rendering
            Transform targetParent = null;
            if (_lastMainCamera != null && _lastMainCamera.transform.parent != null)
            {
                targetParent = _lastMainCamera.transform.parent;
                ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Parenting custom camera to {targetParent.name} for crowd management.");
            }
            else
            {
                ArthurRayPovMod.Log?.LogWarning($"ArthurRayPovBootstrap: Cannot parent custom camera - no main camera parent found.");
            }
            _customCamera.transform.SetParent(targetParent, worldPositionStays: true);

            // Copy missing components from main camera (for crowd rendering, post-processing, etc.)
            if (_lastMainCamera != null)
            {
                try
                {
                    var mainComponents = _lastMainCamera.GetComponents<Component>();
                    var customComponents = _customCamera.GetComponents<Component>();

                    foreach (var comp in mainComponents)
                    {
                        if (comp == null) continue;

                        var compType = comp.GetType();

                        // Skip Transform and Camera (already exist)
                        if (compType == typeof(Transform) || compType == typeof(Camera))
                            continue;

                        // Check if custom camera already has this component type
                        bool alreadyHas = false;
                        foreach (var existing in customComponents)
                        {
                            if (existing != null && existing.GetType() == compType)
                            {
                                alreadyHas = true;
                                break;
                            }
                        }

                        if (!alreadyHas)
                        {
                            // Try to copy component using reflection
                            try
                            {
                                // Use reflection to call AddComponent with the specific type
                                var addComponentMethod = typeof(GameObject).GetMethod("AddComponent", new System.Type[] { });
                                if (addComponentMethod != null)
                                {
                                    var genericMethod = addComponentMethod.MakeGenericMethod(compType);
                                    var newComp = genericMethod.Invoke(_customCamera.gameObject, null);
                                    ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Copied component {compType.Name} to custom camera.");
                                }
                            }
                            catch (Exception ex)
                            {
                                ArthurRayPovMod.Log?.LogWarning($"ArthurRayPovBootstrap: Could not copy component {compType.Name}: {ex.Message}");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    ArthurRayPovMod.Log?.LogWarning($"ArthurRayPovBootstrap: Component copying failed: {ex.Message}");
                }
            }

            if (_lastMainCamera != null)
            {
                // Only save original values if we haven't already modified the camera
                if (!_customCameraActive)
                {
                    _originalMainEnabled = _lastMainCamera.enabled;
                    _originalMainTag = _lastMainCamera.tag;
                    _originalMainDepth = _lastMainCamera.depth;
                    _originalMainCullingMask = _lastMainCamera.cullingMask;
                    ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Saved original main camera state (depth={_originalMainDepth}, cullingMask={_originalMainCullingMask}).");
                }
                else
                {
                    ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Skipping save - using cached original state (depth={_originalMainDepth}, cullingMask={_originalMainCullingMask}).");
                }

                try
                {
                    // CRITICAL for crowd rendering: Keep main camera enabled with FULL culling mask
                    // so the crowd system knows crowds should be visible. The main camera renders first
                    // at a very low depth, then the custom camera renders on top at higher depth.
                    // This way the crowd system uses the main camera's frustum and culling mask,
                    // but we only see the custom camera's output.
                    _lastMainCamera.tag = "Untagged";  // Remove MainCamera tag (custom camera has it now)
                    _lastMainCamera.depth = -1000f;  // Render first (but will be overwritten by custom camera)
                    _lastMainCamera.clearFlags = CameraClearFlags.Nothing;  // Don't clear screen
                    // Keep cullingMask INTACT - crowd system needs this!
                    // Keep enabled so crowd system can use its frustum and culling mask!
                    ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Main camera kept active (depth=-1000, full cullingMask) for crowd system.");
                }
                catch
                {
                }
            }

            _customCamera.gameObject.SetActive(true);
            _customCamera.enabled = true;
            _customCameraActive = true;
            _loggedSyncIssue = false;  // Reset for this activation
            return true;
        }
        catch (Exception ex)
        {
            if (_customCamera != null && previousCustomTag != null)
            {
                _customCamera.tag = previousCustomTag;
            }
            ArthurRayPovMod.Log?.LogError($"ArthurRayPovBootstrap: EnableCustomCamera failed: {ex}");
            _customCameraActive = false;
            return false;
        }
    }

    private void DisableCustomCamera(bool dueToSceneChange)
    {
        try
        {
            if (dueToSceneChange)
                ClearPendingRestore();

            if (_customCamera != null)
            {
                _customCamera.enabled = false;
                _customCamera.gameObject.SetActive(false);
                _customCamera.transform.SetParent(null, worldPositionStays: true);
                _customCamera.tag = "Untagged";
            }

            var cameraToRestore = _lastMainCamera;
            var restoredEnabled = _originalMainEnabled;
            var restoredTag = string.IsNullOrEmpty(_originalMainTag) ? "MainCamera" : _originalMainTag;
            var restoredDepth = _originalMainDepth;
            var restoredCullingMask = _originalMainCullingMask;

            if (cameraToRestore == null)
            {
                cameraToRestore = Camera.main;
                if (cameraToRestore == _customCamera)
                    cameraToRestore = null;

                if (cameraToRestore == null)
                {
                    var mainTagged = GameObject.FindWithTag("MainCamera");
                    if (mainTagged != null)
                    {
                        var candidate = SafeGetComponent<Camera>(mainTagged.transform);
                        if (candidate != null && candidate != _customCamera)
                            cameraToRestore = candidate;
                    }
                }

                if (cameraToRestore != null)
                {
                    restoredEnabled = true;
                    restoredTag = "MainCamera";
                }
            }

            if (cameraToRestore != null)
            {
                try
                {
                    cameraToRestore.gameObject.SetActive(true);
                    cameraToRestore.tag = restoredTag;
                    cameraToRestore.enabled = true;
                    cameraToRestore.depth = restoredDepth;  // Restore original depth
                    cameraToRestore.cullingMask = restoredCullingMask;  // Restore original culling
                    cameraToRestore.clearFlags = CameraClearFlags.Skybox;  // Restore default clear flags
                    ArthurRayPovMod.Log?.LogInfo($"ArthurRayPovBootstrap: Restored main camera (depth={restoredDepth}, cullingMask={restoredCullingMask}).");
                }
                catch
                {
                }
            }
            else
            {
                ArthurRayPovMod.Log?.LogWarning("ArthurRayPovBootstrap: Unable to locate a main camera to restore after disabling custom camera.");
            }

            _customCameraActive = false;
            _cameraMode = CameraMode.None;
            _autoFollowBallCarrier = false;
            _currentPlayer = null;
            _currentPlayerIndex = -1;
            _currentManager = null;
            _currentManagerIndex = -1;
            _loggedMissingManagerOnce = false;
            _managerFreeLookEnabled = false;
            _managerFreeLookLocked = false;
            _managerFreeLookYaw = 0f;
            _managerFreeLookPitch = 0f;

            if (dueToSceneChange)
                ArthurRayPovMod.Log?.LogInfo("ArthurRayPovBootstrap: Scene change detected - custom camera deactivated.");
            else
                ArthurRayPovMod.Log?.LogInfo("ArthurRayPovBootstrap: Custom camera deactivated; restored game camera.");
        }
        catch (Exception ex)
        {
            ArthurRayPovMod.Log?.LogError($"ArthurRayPovBootstrap: DisableCustomCamera failed: {ex}");
        }
        finally
        {
            _ball = null;
            _lastMainCamera = null;
            _matchBuilder = null;
            _originalMainTag = "MainCamera";
            _players.Clear();
            _managers.Clear();
            _hasSmoothedBall = false;
            _smoothedBallPosition = Vector3.zero;
        }
    }
}
