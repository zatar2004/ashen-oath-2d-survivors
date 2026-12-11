using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AshenOath.Input
{
    public enum InputDeviceKind { KeyboardMouse, Gamepad, Touch }

    /// <summary>
    /// Gameplay input from the AshenOathControls asset (keyboard, gamepad) merged with the on-screen
    /// touch controls. Exposes the last used device so the UI can show touch controls or focus
    /// rings, resets every action on focus loss so no movement can stick, and reports gamepad loss.
    /// </summary>
    public sealed class InputService
    {
        InputActionAsset _asset;
        InputActionMap _gameplay;
        InputAction _move;
        InputAction _pause;
        readonly InputAction[] _items = new InputAction[4];

        /// <summary>Written by the touch joystick (already normalised to length ≤ 1).</summary>
        public Vector2 TouchMove;
        public InputDeviceKind LastDevice { get; private set; } = InputDeviceKind.KeyboardMouse;

        public event Action PausePressed;
        public event Action<int> ItemPressed;
        public event Action<InputDeviceKind> DeviceKindChanged;
        public event Action GamepadDisconnected;

        public void Initialize(InputActionAsset asset)
        {
            _asset = asset;
            if (_asset == null)
            {
                Debug.LogError("[Input] No InputActionAsset assigned in GameConfig.");
                return;
            }
            _gameplay = _asset.FindActionMap("Gameplay", throwIfNotFound: true);
            _move = _gameplay.FindAction("Move", true);
            _pause = _gameplay.FindAction("Pause", true);
            for (int i = 0; i < 4; i++)
            {
                int slot = i;
                _items[i] = _gameplay.FindAction($"Item{i + 1}", true);
                _items[i].performed += _ => ItemPressed?.Invoke(slot);
            }
            _pause.performed += _ => PausePressed?.Invoke();
            _gameplay.Enable();
            InputSystem.onDeviceChange += OnDeviceChange;
            if (Touchscreen.current != null && Keyboard.current == null) LastDevice = InputDeviceKind.Touch;
        }

        public void Dispose()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            _gameplay?.Disable();
            PausePressed = null;
            ItemPressed = null;
            DeviceKindChanged = null;
            GamepadDisconnected = null;
        }

        public Vector2 Move
        {
            get
            {
                Vector2 v = _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
                if (TouchMove.sqrMagnitude > v.sqrMagnitude) v = TouchMove;
                return v.sqrMagnitude > 1f ? v.normalized : v;
            }
        }

        public void PressTouchItem(int slot)
        {
            SetDevice(InputDeviceKind.Touch);
            ItemPressed?.Invoke(slot);
        }

        public void PressTouchPause()
        {
            SetDevice(InputDeviceKind.Touch);
            PausePressed?.Invoke();
        }

        /// <summary>Clears held state (focus loss, pause, scene change).</summary>
        public void ResetAll()
        {
            TouchMove = Vector2.zero;
            if (_gameplay == null) return;
            _gameplay.Disable();
            _gameplay.Enable();
        }

        /// <summary>Call once per frame to track which kind of device the player is using.</summary>
        public void Update()
        {
            var gp = Gamepad.current;
            if (gp != null && (gp.leftStick.ReadValue().sqrMagnitude > 0.1f || gp.buttonSouth.wasPressedThisFrame ||
                               gp.startButton.wasPressedThisFrame || gp.dpad.ReadValue().sqrMagnitude > 0.1f))
                SetDevice(InputDeviceKind.Gamepad);
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) SetDevice(InputDeviceKind.KeyboardMouse);
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.delta.ReadValue().sqrMagnitude > 4f))
                SetDevice(InputDeviceKind.KeyboardMouse);
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.wasPressedThisFrame) SetDevice(InputDeviceKind.Touch);
        }

        void SetDevice(InputDeviceKind kind)
        {
            if (kind == LastDevice) return;
            LastDevice = kind;
            DeviceKindChanged?.Invoke(kind);
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is Gamepad && (change == InputDeviceChange.Disconnected || change == InputDeviceChange.Removed))
            {
                ResetAll();
                GamepadDisconnected?.Invoke();
            }
        }
    }
}
