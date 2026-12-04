using System;
#if ENABLE_INPUT_SYSTEM || HAS_UNITY_INPUT_SYSTEM
using System.Collections.Generic;
using System.Reflection;
#endif
using UnityEngine;

namespace Local.VfxCore.Runtime.Gallery
{
    /// <summary>
    /// Logical key identifiers used by the VFX Gallery across both the new Unity Input System
    /// and the legacy UnityEngine.Input Manager.
    /// </summary>
    public enum VfxGalleryKey
    {
        Escape,
        Space,
        R,
        P,
        F,
        H,
        A,
        D,
        LeftArrow,
        RightArrow,
        Backspace,
        Backquote,
        Digit0,
        Digit1,
        Digit2,
        Digit3,
        Digit4,
        Digit5,
        Digit6,
        Digit7,
        Digit8,
        Digit9,
        B
    }

    /// <summary>
    /// Zero-dependency dual-backend input bridge supporting Unity 6 Input System (Old / New / Both).
    /// Binds to UnityEngine.InputSystem via cached delegates when available so the runtime assembly
    /// requires no mandatory package reference to Unity.InputSystem.
    /// </summary>
    public static class VfxGalleryInput
    {
        private static readonly InputSystemBridge NewInput = new InputSystemBridge();

        /// <summary>
        /// True when the Unity Input System backend is bound and has at least one active pointer or keyboard.
        /// </summary>
        public static bool IsUsingNewInputSystem => NewInput.IsAvailable && (NewInput.HasMouse || NewInput.HasKeyboard);

        public static Vector2 MousePosition
        {
            get
            {
                if (NewInput.TryGetMousePosition(out Vector2 pos))
                {
                    return pos;
                }

#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
                Vector3 legacy = Input.mousePosition;
                return new Vector2(legacy.x, legacy.y);
#else
                return Vector2.zero;
#endif
            }
        }

        public static Vector2 MouseScrollDelta
        {
            get
            {
                if (NewInput.TryGetMouseScroll(out Vector2 scroll))
                {
                    // New Input System reports scroll in pixel-like units (commonly +/-120 per notch on Windows).
                    // Normalize to match legacy Input.mouseScrollDelta notch scale (~1.0 per detent).
                    if (Mathf.Abs(scroll.y) > 10f || Mathf.Abs(scroll.x) > 10f)
                    {
                        scroll /= 120f;
                    }
                    return scroll;
                }

#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
                return Input.mouseScrollDelta;
#else
                return Vector2.zero;
#endif
            }
        }

        public static bool GetMouseButton(int button)
        {
            if (NewInput.TryGetMouseButton(button, out bool pressed))
            {
                return pressed;
            }

#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            return Input.GetMouseButton(button);
#else
            return false;
#endif
        }

        public static bool GetMouseButtonDown(int button)
        {
            if (NewInput.TryGetMouseButtonDown(button, out bool pressed))
            {
                return pressed;
            }

#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            return Input.GetMouseButtonDown(button);
#else
            return false;
#endif
        }

        public static bool GetMouseButtonUp(int button)
        {
            if (NewInput.TryGetMouseButtonUp(button, out bool released))
            {
                return released;
            }

#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            return Input.GetMouseButtonUp(button);
#else
            return false;
#endif
        }

        public static bool GetKeyDown(VfxGalleryKey key)
        {
            if (NewInput.TryGetKeyDown(key, out bool down))
            {
                return down;
            }

#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            return GetLegacyKeyDown(key);
#else
            return false;
#endif
        }

#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
        private static bool GetLegacyKeyDown(VfxGalleryKey key)
        {
            switch (key)
            {
                case VfxGalleryKey.Escape: return Input.GetKeyDown(KeyCode.Escape);
                case VfxGalleryKey.Space: return Input.GetKeyDown(KeyCode.Space);
                case VfxGalleryKey.R: return Input.GetKeyDown(KeyCode.R);
                case VfxGalleryKey.P: return Input.GetKeyDown(KeyCode.P);
                case VfxGalleryKey.F: return Input.GetKeyDown(KeyCode.F);
                case VfxGalleryKey.H: return Input.GetKeyDown(KeyCode.H);
                case VfxGalleryKey.A: return Input.GetKeyDown(KeyCode.A);
                case VfxGalleryKey.D: return Input.GetKeyDown(KeyCode.D);
                case VfxGalleryKey.LeftArrow: return Input.GetKeyDown(KeyCode.LeftArrow);
                case VfxGalleryKey.RightArrow: return Input.GetKeyDown(KeyCode.RightArrow);
                case VfxGalleryKey.Backspace: return Input.GetKeyDown(KeyCode.Backspace);
                case VfxGalleryKey.Backquote: return Input.GetKeyDown(KeyCode.BackQuote);
                case VfxGalleryKey.Digit0: return Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0);
                case VfxGalleryKey.Digit1: return Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
                case VfxGalleryKey.Digit2: return Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
                case VfxGalleryKey.Digit3: return Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3);
                case VfxGalleryKey.Digit4: return Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4);
                case VfxGalleryKey.Digit5: return Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5);
                case VfxGalleryKey.Digit6: return Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6);
                case VfxGalleryKey.Digit7: return Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Keypad7);
                case VfxGalleryKey.Digit8: return Input.GetKeyDown(KeyCode.Alpha8) || Input.GetKeyDown(KeyCode.Keypad8);
                case VfxGalleryKey.Digit9: return Input.GetKeyDown(KeyCode.Alpha9) || Input.GetKeyDown(KeyCode.Keypad9);
                case VfxGalleryKey.B: return Input.GetKeyDown(KeyCode.B);
                default: return false;
            }
        }
#endif

        /// <summary>
        /// Converts a bottom-left Unity screen point (Input.mousePosition) into top-left GUI coordinates.
        /// </summary>
        public static Vector2 ScreenToGuiPoint(Vector2 screenPosition)
        {
            return new Vector2(screenPosition.x, Screen.height - screenPosition.y);
        }

        private sealed class InputSystemBridge
        {
#if ENABLE_INPUT_SYSTEM || HAS_UNITY_INPUT_SYSTEM
            private bool initialized;
            private bool available;

            private Func<object> getMouseCurrent;
            private Func<object, object> getMousePositionControl;
            private Func<object, object> getMouseScrollControl;
            private Func<object, object> getMouseLeftButton;
            private Func<object, object> getMouseRightButton;
            private Func<object, object> getMouseMiddleButton;

            private Func<object, Vector2> readVector2Control;
            private Func<object, bool> getButtonIsPressed;
            private Func<object, bool> getButtonWasPressed;
            private Func<object, bool> getButtonWasReleased;

            private Func<object> getKeyboardCurrent;
            private readonly Dictionary<VfxGalleryKey, Func<object, object>[]> keyControlGetters =
                new Dictionary<VfxGalleryKey, Func<object, object>[]>();

            public bool IsAvailable
            {
                get
                {
                    EnsureInitialized();
                    return available;
                }
            }

            public bool HasMouse
            {
                get
                {
                    EnsureInitialized();
                    return available && getMouseCurrent != null && getMouseCurrent() != null;
                }
            }

            public bool HasKeyboard
            {
                get
                {
                    EnsureInitialized();
                    return available && getKeyboardCurrent != null && getKeyboardCurrent() != null;
                }
            }

            public bool TryGetMousePosition(out Vector2 position)
            {
                EnsureInitialized();
                if (available && getMouseCurrent != null && getMousePositionControl != null && readVector2Control != null)
                {
                    object mouse = getMouseCurrent();
                    if (mouse != null)
                    {
                        object control = getMousePositionControl(mouse);
                        if (control != null)
                        {
                            position = readVector2Control(control);
                            return true;
                        }
                    }
                }

                position = Vector2.zero;
                return false;
            }

            public bool TryGetMouseScroll(out Vector2 scroll)
            {
                EnsureInitialized();
                if (available && getMouseCurrent != null && getMouseScrollControl != null && readVector2Control != null)
                {
                    object mouse = getMouseCurrent();
                    if (mouse != null)
                    {
                        object control = getMouseScrollControl(mouse);
                        if (control != null)
                        {
                            scroll = readVector2Control(control);
                            return true;
                        }
                    }
                }

                scroll = Vector2.zero;
                return false;
            }

            public bool TryGetMouseButton(int button, out bool pressed)
            {
                return TryReadMouseButton(button, getButtonIsPressed, out pressed);
            }

            public bool TryGetMouseButtonDown(int button, out bool pressed)
            {
                return TryReadMouseButton(button, getButtonWasPressed, out pressed);
            }

            public bool TryGetMouseButtonUp(int button, out bool released)
            {
                return TryReadMouseButton(button, getButtonWasReleased, out released);
            }

            public bool TryGetKeyDown(VfxGalleryKey key, out bool wasPressed)
            {
                EnsureInitialized();
                if (available && getKeyboardCurrent != null && getButtonWasPressed != null)
                {
                    object keyboard = getKeyboardCurrent();
                    if (keyboard != null && keyControlGetters.TryGetValue(key, out Func<object, object>[] getters))
                    {
                        for (int i = 0; i < getters.Length; i++)
                        {
                            object keyControl = getters[i](keyboard);
                            if (keyControl != null && getButtonWasPressed(keyControl))
                            {
                                wasPressed = true;
                                return true;
                            }
                        }

                        wasPressed = false;
                        return true;
                    }
                }

                wasPressed = false;
                return false;
            }

            private bool TryReadMouseButton(int button, Func<object, bool> stateReader, out bool value)
            {
                EnsureInitialized();
                if (available && getMouseCurrent != null && stateReader != null)
                {
                    object mouse = getMouseCurrent();
                    if (mouse != null)
                    {
                        object buttonControl = GetMouseButtonControl(mouse, button);
                        if (buttonControl != null)
                        {
                            value = stateReader(buttonControl);
                            return true;
                        }
                    }
                }

                value = false;
                return false;
            }

            private object GetMouseButtonControl(object mouse, int button)
            {
                switch (button)
                {
                    case 0: return getMouseLeftButton != null ? getMouseLeftButton(mouse) : null;
                    case 1: return getMouseRightButton != null ? getMouseRightButton(mouse) : null;
                    case 2: return getMouseMiddleButton != null ? getMouseMiddleButton(mouse) : null;
                    default: return null;
                }
            }

            private void EnsureInitialized()
            {
                if (initialized)
                {
                    return;
                }

                initialized = true;

                try
                {
                    Type mouseType = FindType("UnityEngine.InputSystem.Mouse");
                    Type keyboardType = FindType("UnityEngine.InputSystem.Keyboard");
                    Type buttonControlType = FindType("UnityEngine.InputSystem.Controls.ButtonControl");
                    Type vector2ControlType = FindType("UnityEngine.InputSystem.Controls.Vector2Control");

                    if (mouseType == null && keyboardType == null)
                    {
                        available = false;
                        return;
                    }

                    if (buttonControlType != null)
                    {
                        getButtonIsPressed = CreateBoolPropertyGetter(buttonControlType, "isPressed");
                        getButtonWasPressed = CreateBoolPropertyGetter(buttonControlType, "wasPressedThisFrame");
                        getButtonWasReleased = CreateBoolPropertyGetter(buttonControlType, "wasReleasedThisFrame");
                    }

                    if (vector2ControlType != null)
                    {
                        MethodInfo readValueMethod = vector2ControlType.GetMethod(
                            "ReadValue",
                            BindingFlags.Instance | BindingFlags.Public,
                            null,
                            Type.EmptyTypes,
                            null);
                        if (readValueMethod != null && readValueMethod.ReturnType == typeof(Vector2))
                        {
                            readVector2Control = CreateTypedMethodCaller<Vector2>(readValueMethod);
                        }
                    }

                    if (mouseType != null)
                    {
                        getMouseCurrent = CreateStaticObjectPropertyGetter(mouseType, "current");
                        getMousePositionControl = CreateObjectPropertyGetter(mouseType, "position");
                        getMouseScrollControl = CreateObjectPropertyGetter(mouseType, "scroll");
                        getMouseLeftButton = CreateObjectPropertyGetter(mouseType, "leftButton");
                        getMouseRightButton = CreateObjectPropertyGetter(mouseType, "rightButton");
                        getMouseMiddleButton = CreateObjectPropertyGetter(mouseType, "middleButton");
                    }

                    if (keyboardType != null)
                    {
                        getKeyboardCurrent = CreateStaticObjectPropertyGetter(keyboardType, "current");
                        RegisterKey(keyboardType, VfxGalleryKey.Escape, "escapeKey");
                        RegisterKey(keyboardType, VfxGalleryKey.Space, "spaceKey");
                        RegisterKey(keyboardType, VfxGalleryKey.R, "rKey");
                        RegisterKey(keyboardType, VfxGalleryKey.P, "pKey");
                        RegisterKey(keyboardType, VfxGalleryKey.F, "fKey");
                        RegisterKey(keyboardType, VfxGalleryKey.H, "hKey");
                        RegisterKey(keyboardType, VfxGalleryKey.A, "aKey");
                        RegisterKey(keyboardType, VfxGalleryKey.D, "dKey");
                        RegisterKey(keyboardType, VfxGalleryKey.LeftArrow, "leftArrowKey");
                        RegisterKey(keyboardType, VfxGalleryKey.RightArrow, "rightArrowKey");
                        RegisterKey(keyboardType, VfxGalleryKey.Backspace, "backspaceKey");
                        RegisterKey(keyboardType, VfxGalleryKey.Backquote, "backquoteKey");
                        RegisterKey(keyboardType, VfxGalleryKey.Digit0, "digit0Key", "numpad0Key");
                        RegisterKey(keyboardType, VfxGalleryKey.Digit1, "digit1Key", "numpad1Key");
                        RegisterKey(keyboardType, VfxGalleryKey.Digit2, "digit2Key", "numpad2Key");
                        RegisterKey(keyboardType, VfxGalleryKey.Digit3, "digit3Key", "numpad3Key");
                        RegisterKey(keyboardType, VfxGalleryKey.Digit4, "digit4Key", "numpad4Key");
                        RegisterKey(keyboardType, VfxGalleryKey.Digit5, "digit5Key", "numpad5Key");
                        RegisterKey(keyboardType, VfxGalleryKey.Digit6, "digit6Key", "numpad6Key");
                        RegisterKey(keyboardType, VfxGalleryKey.Digit7, "digit7Key", "numpad7Key");
                        RegisterKey(keyboardType, VfxGalleryKey.Digit8, "digit8Key", "numpad8Key");
                        RegisterKey(keyboardType, VfxGalleryKey.Digit9, "digit9Key", "numpad9Key");
                        RegisterKey(keyboardType, VfxGalleryKey.B, "bKey");
                    }

                    available = (getMouseCurrent != null && readVector2Control != null && getButtonIsPressed != null)
                             || (getKeyboardCurrent != null && getButtonWasPressed != null);
                }
                catch
                {
                    available = false;
                }
            }

            private void RegisterKey(Type keyboardType, VfxGalleryKey key, params string[] propertyNames)
            {
                List<Func<object, object>> list = new List<Func<object, object>>(propertyNames.Length);
                for (int i = 0; i < propertyNames.Length; i++)
                {
                    Func<object, object> getter = CreateObjectPropertyGetter(keyboardType, propertyNames[i]);
                    if (getter != null)
                    {
                        list.Add(getter);
                    }
                }

                if (list.Count > 0)
                {
                    keyControlGetters[key] = list.ToArray();
                }
            }

            private static Type FindType(string fullName)
            {
                Type direct = Type.GetType(fullName + ", Unity.InputSystem", false);
                if (direct != null)
                {
                    return direct;
                }

                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type candidate = assemblies[i].GetType(fullName, false);
                    if (candidate != null)
                    {
                        return candidate;
                    }
                }

                return null;
            }

            private static Func<object> CreateStaticObjectPropertyGetter(Type ownerType, string propertyName)
            {
                PropertyInfo prop = ownerType.GetProperty(propertyName, BindingFlags.Static | BindingFlags.Public);
                MethodInfo getter = prop != null ? prop.GetGetMethod(false) : null;
                if (getter == null)
                {
                    return null;
                }

                MethodInfo helper = typeof(InputSystemBridge)
                    .GetMethod(nameof(BuildStaticObjectGetter), BindingFlags.Static | BindingFlags.NonPublic)
                    .MakeGenericMethod(getter.ReturnType);
                return (Func<object>)helper.Invoke(null, new object[] { getter });
            }

            private static Func<object, object> CreateObjectPropertyGetter(Type ownerType, string propertyName)
            {
                PropertyInfo prop = ownerType.GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
                MethodInfo getter = prop != null ? prop.GetGetMethod(false) : null;
                if (getter == null)
                {
                    return null;
                }

                MethodInfo helper = typeof(InputSystemBridge)
                    .GetMethod(nameof(BuildInstanceObjectGetter), BindingFlags.Static | BindingFlags.NonPublic)
                    .MakeGenericMethod(getter.DeclaringType, getter.ReturnType);
                return (Func<object, object>)helper.Invoke(null, new object[] { getter });
            }

            private static Func<object, bool> CreateBoolPropertyGetter(Type ownerType, string propertyName)
            {
                PropertyInfo prop = ownerType.GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
                MethodInfo getter = prop != null ? prop.GetGetMethod(false) : null;
                if (getter == null || getter.ReturnType != typeof(bool))
                {
                    return null;
                }

                return CreateTypedMethodCaller<bool>(getter);
            }

            private static Func<object, TResult> CreateTypedMethodCaller<TResult>(MethodInfo method)
            {
                MethodInfo helper = typeof(InputSystemBridge)
                    .GetMethod(nameof(BuildInstanceTypedCaller), BindingFlags.Static | BindingFlags.NonPublic)
                    .MakeGenericMethod(method.DeclaringType, typeof(TResult));
                return (Func<object, TResult>)helper.Invoke(null, new object[] { method });
            }

            private static Func<object> BuildStaticObjectGetter<TReturn>(MethodInfo getter)
            {
                Func<TReturn> del = (Func<TReturn>)Delegate.CreateDelegate(typeof(Func<TReturn>), getter);
                return () => del();
            }

            private static Func<object, object> BuildInstanceObjectGetter<TTarget, TReturn>(MethodInfo getter)
            {
                Func<TTarget, TReturn> del = (Func<TTarget, TReturn>)Delegate.CreateDelegate(typeof(Func<TTarget, TReturn>), getter);
                return instance => del((TTarget)instance);
            }

            private static Func<object, TResult> BuildInstanceTypedCaller<TTarget, TResult>(MethodInfo method)
            {
                Func<TTarget, TResult> del = (Func<TTarget, TResult>)Delegate.CreateDelegate(typeof(Func<TTarget, TResult>), method);
                return instance => del((TTarget)instance);
            }
#else
            public bool IsAvailable => false;
            public bool HasMouse => false;
            public bool HasKeyboard => false;

            public bool TryGetMousePosition(out Vector2 position)
            {
                position = Vector2.zero;
                return false;
            }

            public bool TryGetMouseScroll(out Vector2 scroll)
            {
                scroll = Vector2.zero;
                return false;
            }

            public bool TryGetMouseButton(int button, out bool pressed)
            {
                pressed = false;
                return false;
            }

            public bool TryGetMouseButtonDown(int button, out bool pressed)
            {
                pressed = false;
                return false;
            }

            public bool TryGetMouseButtonUp(int button, out bool released)
            {
                released = false;
                return false;
            }

            public bool TryGetKeyDown(VfxGalleryKey key, out bool wasPressed)
            {
                wasPressed = false;
                return false;
            }
#endif
        }
    }
}
