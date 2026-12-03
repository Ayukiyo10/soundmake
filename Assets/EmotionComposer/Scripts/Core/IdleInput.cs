using System;
using System.Reflection;
using UnityEngine;

namespace EmotionComposer.Core
{
    /// <summary>
    /// マウス・キー・タッチの操作があったかを調べる(放置でタイトルへ戻すため)。
    /// 新しい Input System と、古い Input Manager のどちらの設定でも動くようにしている。
    /// </summary>
    public sealed class IdleInput
    {
        private Vector2 _lastMouse;
        private bool _hasMouse;

        // 新しい Input System(参照を増やさないよう、名前で探して使う)
        private readonly PropertyInfo _mouseCurrent, _keyboardCurrent, _touchCurrent;
        private readonly bool _useNew;

        public IdleInput()
        {
            var mouseType = Type.GetType("UnityEngine.InputSystem.Mouse, Unity.InputSystem");
            if (mouseType == null) return;
            _mouseCurrent = mouseType.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
            _keyboardCurrent = Type.GetType("UnityEngine.InputSystem.Keyboard, Unity.InputSystem")?
                .GetProperty("current", BindingFlags.Public | BindingFlags.Static);
            _touchCurrent = Type.GetType("UnityEngine.InputSystem.Touchscreen, Unity.InputSystem")?
                .GetProperty("current", BindingFlags.Public | BindingFlags.Static);
            _useNew = _mouseCurrent != null;
        }

        /// <summary>前回呼んだときから、何か操作があれば true</summary>
        public bool AnyActivity()
        {
            bool active = false;
            Vector2 mouse = default;
            bool gotMouse = false;
            try
            {
                if (_useNew) active = NewSystem(out mouse, out gotMouse);
            }
            catch (Exception) { /* 読めなければ古い方式に任せる */ }

#if ENABLE_LEGACY_INPUT_MANAGER
            try
            {
                if (Input.anyKey || Input.touchCount > 0 || Input.mouseScrollDelta.sqrMagnitude > 0f) active = true;
                if (!gotMouse) { mouse = Input.mousePosition; gotMouse = true; }
            }
            catch (Exception) { }
#endif
            if (gotMouse)
            {
                if (_hasMouse && (mouse - _lastMouse).sqrMagnitude > 4f) active = true; // 2px 以上動いたら操作とみなす
                _lastMouse = mouse;
                _hasMouse = true;
            }
            return active;
        }

        /// <summary>今のマウスの位置(画面の左下が 0,0 のピクセル)。読めなければ false</summary>
        public bool TryGetMouse(out Vector2 pos)
        {
            pos = default;
            try
            {
                if (_useNew)
                {
                    var mouse = _mouseCurrent.GetValue(null);
                    var p = mouse?.GetType().GetProperty("position")?.GetValue(mouse);
                    var read = p?.GetType().GetMethod("ReadValue", Type.EmptyTypes);
                    if (read != null) { pos = (Vector2)read.Invoke(p, null); return true; }
                }
            }
            catch (Exception) { }
#if ENABLE_LEGACY_INPUT_MANAGER
            try { pos = Input.mousePosition; return true; } catch (Exception) { }
#endif
            return false;
        }

        private bool NewSystem(out Vector2 mousePos, out bool gotMouse)
        {
            bool active = false;
            mousePos = default;
            gotMouse = false;

            var mouse = _mouseCurrent.GetValue(null);
            if (mouse != null)
            {
                var pos = mouse.GetType().GetProperty("position")?.GetValue(mouse);
                var read = pos?.GetType().GetMethod("ReadValue", Type.EmptyTypes);
                if (read != null) { mousePos = (Vector2)read.Invoke(pos, null); gotMouse = true; }
                if (IsPressed(mouse, "leftButton") || IsPressed(mouse, "rightButton") || IsPressed(mouse, "middleButton")) active = true;
            }

            var keyboard = _keyboardCurrent?.GetValue(null);
            if (keyboard != null && IsPressed(keyboard, "anyKey")) active = true;

            var touch = _touchCurrent?.GetValue(null);
            if (touch != null && IsPressed(touch, "press")) active = true;
            return active;
        }

        private static bool IsPressed(object device, string controlName)
        {
            var control = device.GetType().GetProperty(controlName)?.GetValue(device);
            var prop = control?.GetType().GetProperty("isPressed");
            return prop != null && (bool)prop.GetValue(control);
        }
    }
}
