using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

public enum UIKey { Escape, Enter, F1, F2, F3, F4, F5, F9, H, Q, E, P, I, R, C, M, W, A, S, D, Space, Up, Down, Left, Right, Tab, N1, N2, N3, N4, N5, N6, L, X, T, Y }

/// <summary>Hem eski (Input Manager) hem yeni (Input System) girdi ayarında çalışır.</summary>
public static class UIInput
{
    public static bool AnyKeyDown()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.anyKeyDown;
#elif ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        var m = Mouse.current;
        return (k != null && k.anyKey.wasPressedThisFrame) || (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame));
#else
        return false;
#endif
    }

    public static bool Down(UIKey key)
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(ToCode(key));
#elif ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return false;
        return kb[ToKey(key)].wasPressedThisFrame;
#else
        return false;
#endif
    }

    public static bool Held(UIKey key)
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(ToCode(key));
#elif ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return false;
        return kb[ToKey(key)].isPressed;
#else
        return false;
#endif
    }

    /// <summary>İleri/geri ekseni (W-S / Yukarı-Aşağı): -1..1</summary>
    public static float Vertical()
    {
        float v = 0f;
        if (Held(UIKey.W) || Held(UIKey.Up)) v += 1f;
        if (Held(UIKey.S) || Held(UIKey.Down)) v -= 1f;
        return v;
    }

    /// <summary>Sağ/sol ekseni (D-A / Sağ-Sol): -1..1</summary>
    public static float Horizontal()
    {
        float v = 0f;
        if (Held(UIKey.D) || Held(UIKey.Right)) v += 1f;
        if (Held(UIKey.A) || Held(UIKey.Left)) v -= 1f;
        return v;
    }

#if ENABLE_LEGACY_INPUT_MANAGER
    static KeyCode ToCode(UIKey k)
    {
        switch (k)
        {
            case UIKey.Escape: return KeyCode.Escape;
            case UIKey.Enter: return KeyCode.Return;
            case UIKey.F1: return KeyCode.F1;
            case UIKey.F2: return KeyCode.F2;
            case UIKey.F3: return KeyCode.F3;
            case UIKey.F4: return KeyCode.F4;
            case UIKey.F5: return KeyCode.F5;
            case UIKey.F9: return KeyCode.F9;
            case UIKey.H: return KeyCode.H;
            case UIKey.Q: return KeyCode.Q;
            case UIKey.E: return KeyCode.E;
            case UIKey.P: return KeyCode.P;
            case UIKey.I: return KeyCode.I;
            case UIKey.R: return KeyCode.R;
            case UIKey.C: return KeyCode.C;
            case UIKey.M: return KeyCode.M;
            case UIKey.W: return KeyCode.W;
            case UIKey.A: return KeyCode.A;
            case UIKey.S: return KeyCode.S;
            case UIKey.D: return KeyCode.D;
            case UIKey.Space: return KeyCode.Space;
            case UIKey.Up: return KeyCode.UpArrow;
            case UIKey.Down: return KeyCode.DownArrow;
            case UIKey.Left: return KeyCode.LeftArrow;
            case UIKey.Right: return KeyCode.RightArrow;
            case UIKey.Tab: return KeyCode.Tab;
            case UIKey.N1: return KeyCode.Alpha1;
            case UIKey.N2: return KeyCode.Alpha2;
            case UIKey.N3: return KeyCode.Alpha3;
            case UIKey.N4: return KeyCode.Alpha4;
            case UIKey.N5: return KeyCode.Alpha5;
            case UIKey.N6: return KeyCode.Alpha6;
            case UIKey.L: return KeyCode.L;
            case UIKey.X: return KeyCode.X;
            case UIKey.T: return KeyCode.T;
            case UIKey.Y: return KeyCode.Y;
        }
        return KeyCode.None;
    }
#endif

#if ENABLE_INPUT_SYSTEM
    static Key ToKey(UIKey k)
    {
        switch (k)
        {
            case UIKey.Escape: return Key.Escape;
            case UIKey.Enter: return Key.Enter;
            case UIKey.F1: return Key.F1;
            case UIKey.F2: return Key.F2;
            case UIKey.F3: return Key.F3;
            case UIKey.F4: return Key.F4;
            case UIKey.F5: return Key.F5;
            case UIKey.F9: return Key.F9;
            case UIKey.H: return Key.H;
            case UIKey.Q: return Key.Q;
            case UIKey.E: return Key.E;
            case UIKey.P: return Key.P;
            case UIKey.I: return Key.I;
            case UIKey.R: return Key.R;
            case UIKey.C: return Key.C;
            case UIKey.M: return Key.M;
            case UIKey.W: return Key.W;
            case UIKey.A: return Key.A;
            case UIKey.S: return Key.S;
            case UIKey.D: return Key.D;
            case UIKey.Space: return Key.Space;
            case UIKey.Up: return Key.UpArrow;
            case UIKey.Down: return Key.DownArrow;
            case UIKey.Left: return Key.LeftArrow;
            case UIKey.Right: return Key.RightArrow;
            case UIKey.Tab: return Key.Tab;
            case UIKey.N1: return Key.Digit1;
            case UIKey.N2: return Key.Digit2;
            case UIKey.N3: return Key.Digit3;
            case UIKey.N4: return Key.Digit4;
            case UIKey.N5: return Key.Digit5;
            case UIKey.N6: return Key.Digit6;
            case UIKey.L: return Key.L;
            case UIKey.X: return Key.X;
            case UIKey.T: return Key.T;
            case UIKey.Y: return Key.Y;
        }
        return Key.None;
    }
#endif

    /// <summary>Sahnede EventSystem yoksa oluşturur ve doğru girdi modülünü ekler.</summary>
    public static void EnsureEventSystem()
    {
        var es = Object.FindAnyObjectByType<EventSystem>();
        if (es == null)
        {
            var go = new GameObject("EventSystem");
            es = go.AddComponent<EventSystem>();
        }
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var legacy = es.GetComponent<StandaloneInputModule>();
        if (legacy != null) Object.Destroy(legacy);
        if (es.GetComponent<InputSystemUIInputModule>() == null)
        {
            var m = es.gameObject.AddComponent<InputSystemUIInputModule>();
            try { m.AssignDefaultActions(); } catch (System.Exception) { }
        }
#else
        if (es.GetComponent<BaseInputModule>() == null) es.gameObject.AddComponent<StandaloneInputModule>();
#endif
    }
}
