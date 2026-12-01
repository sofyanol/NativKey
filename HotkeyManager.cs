namespace QuickTranslateAI;

public sealed class HotkeyManager : NativeWindow, IDisposable
{
    private readonly Dictionary<int, Action> _callbacks = [];
    private int _nextId = 1;

    public HotkeyManager()
    {
        CreateHandle(new CreateParams());
    }

    public bool TryRegister(string hotkeyText, Action callback, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(hotkeyText))
        {
            return true; // Optional hotkey left empty.
        }

        if (!TryParseHotkey(hotkeyText, out var modifiers, out var key))
        {
            error = $"Invalid hotkey format: {hotkeyText}";
            return false;
        }

        var id = _nextId++;
        if (!NativeMethods.RegisterHotKey(Handle, id, modifiers | NativeMethods.MOD_NOREPEAT, (uint)key))
        {
            error = $"Could not register hotkey ({hotkeyText}). It may already be in use by another app.";
            return false;
        }

        _callbacks[id] = callback;
        return true;
    }

    public void UnregisterAll()
    {
        foreach (var id in _callbacks.Keys)
        {
            NativeMethods.UnregisterHotKey(Handle, id);
        }

        _callbacks.Clear();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY)
        {
            var id = m.WParam.ToInt32();
            if (_callbacks.TryGetValue(id, out var callback))
            {
                callback();
            }
        }

        base.WndProc(ref m);
    }

    public static bool TryParseHotkey(string text, out uint modifiers, out Keys key)
    {
        modifiers = 0;
        key = Keys.None;

        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var part in parts)
        {
            switch (part.ToUpperInvariant())
            {
                case "CTRL":
                case "CONTROL":
                    modifiers |= NativeMethods.MOD_CONTROL;
                    break;
                case "ALT":
                    modifiers |= NativeMethods.MOD_ALT;
                    break;
                case "SHIFT":
                    modifiers |= NativeMethods.MOD_SHIFT;
                    break;
                case "WIN":
                case "WINDOWS":
                    modifiers |= NativeMethods.MOD_WIN;
                    break;
                default:
                    if (!Enum.TryParse<Keys>(part, ignoreCase: true, out key))
                    {
                        return false;
                    }
                    break;
            }
        }

        return modifiers != 0 && key != Keys.None;
    }

    public static string FormatHotkey(Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        if (key is Keys.ControlKey or Keys.LControlKey or Keys.RControlKey
            or Keys.Menu or Keys.LMenu or Keys.RMenu
            or Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey
            or Keys.LWin or Keys.RWin or Keys.None)
        {
            return string.Empty;
        }

        var parts = new List<string>();
        if ((keyData & Keys.Control) == Keys.Control) parts.Add("Ctrl");
        if ((keyData & Keys.Alt) == Keys.Alt) parts.Add("Alt");
        if ((keyData & Keys.Shift) == Keys.Shift) parts.Add("Shift");

        if (parts.Count == 0)
        {
            return string.Empty;
        }

        parts.Add(key.ToString());
        return string.Join("+", parts);
    }

    public void Dispose()
    {
        UnregisterAll();
        DestroyHandle();
    }
}
