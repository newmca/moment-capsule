using System;
using UnityEngine;
#if MOMENTCAPSULE_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using HotkeyCode = UnityEngine.InputSystem.Key;
#else
using HotkeyCode = UnityEngine.KeyCode;
#endif

namespace MomentCapsule
{
    /// The key that saves a moment when no host binds one. Reads the Input System's keyboard
    /// when that package is the active input handling, else the legacy input manager. A name is
    /// a key of the active one (`F9`, `M`, `Space`); a single digit means the top-row digit key.
    public sealed class MomentHotkey
    {
#if MOMENTCAPSULE_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        private const string DigitPrefix = "Digit";
#else
        private const string DigitPrefix = "Alpha";
#endif

        private readonly HotkeyCode _key;

        private MomentHotkey(bool valid, bool set, HotkeyCode key)
        {
            IsValid = valid;
            IsSet = set;
            _key = key;
        }

        /// False when the name is not a key the active input handling knows.
        public bool IsValid { get; }

        /// Whether a key is bound; an empty name binds none and is valid.
        public bool IsSet { get; }

        public static MomentHotkey Parse(string name)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                return new MomentHotkey(true, false, default);
            }

            if (name.Length == 1 && char.IsDigit(name[0]))
            {
                name = DigitPrefix + name;
            }

            // A numeric string would parse as a raw enum value; a key is named.
            if (char.IsLetter(name[0])
                && Enum.TryParse(name, true, out HotkeyCode key)
                && Enum.IsDefined(typeof(HotkeyCode), key)
                && !key.Equals(default(HotkeyCode)))
            {
                return new MomentHotkey(true, true, key);
            }

            return new MomentHotkey(false, false, default);
        }

        /// Whether the key went down this frame. Main thread, while playing.
        public bool WasPressedThisFrame()
        {
            if (!IsSet)
            {
                return false;
            }

#if MOMENTCAPSULE_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
            return keyboard != null && keyboard[_key].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(_key);
#else
            return false;
#endif
        }
    }
}
