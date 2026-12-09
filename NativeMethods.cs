using System.Diagnostics;
using System.Runtime.InteropServices;

namespace QuickTranslateAI;

internal static class NativeMethods
{
    public const int WM_HOTKEY = 0x0312;
    public const int WM_KEYDOWN = 0x0100;
    public const int WM_SYSKEYDOWN = 0x0104;
    public const int WH_KEYBOARD_LL = 13;

    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_WIN = 0x0008;
    public const uint MOD_NOREPEAT = 0x4000;

    public const int WS_EX_LAYERED = 0x00080000;
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int WS_EX_TOOLWINDOW = 0x00000080;

    public const int ULW_ALPHA = 0x00000002;
    public const byte AC_SRC_OVER = 0x00;
    public const byte AC_SRC_ALPHA = 0x01;

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint MAPVK_VK_TO_VSC = 0;

    private const ushort VK_SHIFT = 0x10;
    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_MENU = 0x12; // Alt
    private const ushort VK_LWIN = 0x5B;
    private const ushort VK_RWIN = 0x5C;
    private const ushort VK_A = 0x41;
    private const ushort VK_C = 0x43;
    private const ushort VK_V = 0x56;

    public delegate nint LowLevelKeyboardProc(int nCode, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SIZE
    {
        public int cx;
        public int cy;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct BLENDFUNCTION
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public INPUTUNION u;
    }

    // Must include MOUSEINPUT so sizeof(INPUT) == 40 bytes on x64 Windows (required by SendInput).
    [StructLayout(LayoutKind.Explicit)]
    private struct INPUTUNION
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnregisterHotKey(nint hWnd, int id);

    [DllImport("user32.dll")]
    public static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(nint hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern nint SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll")]
    public static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    public static extern nint GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UpdateLayeredWindow(
        nint hwnd,
        nint hdcDst,
        ref POINT pptDst,
        ref SIZE psize,
        nint hdcSrc,
        ref POINT pptSrc,
        int crKey,
        ref BLENDFUNCTION pblend,
        int dwFlags);

    [DllImport("user32.dll")]
    public static extern nint GetDC(nint hWnd);

    [DllImport("user32.dll")]
    public static extern int ReleaseDC(nint hWnd, nint hDC);

    [DllImport("gdi32.dll")]
    public static extern nint CreateCompatibleDC(nint hdc);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteDC(nint hdc);

    [DllImport("gdi32.dll")]
    public static extern nint SelectObject(nint hdc, nint hgdiobj);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(nint hObject);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool DestroyIcon(nint hIcon);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyW(uint uCode, uint uMapType);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("dwmapi.dll")]
    public static extern int DwmFlush();

    [DllImport("winmm.dll")]
    public static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    public static extern uint timeEndPeriod(uint uPeriod);

    // Lightweight COM IUIAutomation check to detect if the focused element is an editable text field.
    private static readonly Guid ClsidCUIAutomation = new("FF48DBA4-60EF-4201-AA87-54103EEF594E");
    private static readonly Guid IidIUIAutomation = new("30CBE57D-D9D0-452A-AB13-7AC5AC4825EE");
    private const int UIA_ControlTypePropertyId = 30003;
    private const int UIA_ValueIsReadOnlyPropertyId = 30046;
    private const int UIA_EditControlTypeId = 50004;
    private const int UIA_ComboBoxControlTypeId = 50003;
    private const int UIA_DocumentControlTypeId = 50030;
    private static IUIAutomation? _cachedUia;

    [ComImport, Guid("30CBE57D-D9D0-452A-AB13-7AC5AC4825EE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomation
    {
        void CompareElements();
        void CompareRuntimeIds();
        void GetRootElement();
        void ElementFromHandle();
        void ElementFromPoint();
        [PreserveSig] int GetFocusedElement(out IUIAutomationElement element);
    }

    [ComImport, Guid("D22108AA-8AC5-49A5-837B-37BBB3D92915"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationElement
    {
        void SetFocus();
        void GetRuntimeId();
        void FindFirst();
        void FindAll();
        void FindFirstBuildCache();
        void FindAllBuildCache();
        void BuildUpdatedCache();
        [PreserveSig] int GetCurrentPropertyValue(int propertyId, out object retVal);
    }

    public static bool IsFocusedElementEditable()
    {
        try
        {
            if (_cachedUia is null)
            {
                var type = Type.GetTypeFromCLSID(ClsidCUIAutomation);
                if (type is null) return false;
                _cachedUia = (IUIAutomation?)Activator.CreateInstance(type);
            }
            var uia = _cachedUia;
            if (uia is null) return false;

            if (uia.GetFocusedElement(out var elem) != 0 || elem is null)
            {
                return false;
            }

            if (elem.GetCurrentPropertyValue(UIA_ControlTypePropertyId, out var ctObj) == 0 && ctObj is int ct)
            {
                if (ct == UIA_EditControlTypeId || ct == UIA_ComboBoxControlTypeId)
                {
                    if (elem.GetCurrentPropertyValue(UIA_ValueIsReadOnlyPropertyId, out var roObj) == 0 && roObj is bool ro && ro)
                    {
                        return false;
                    }
                    return true;
                }

                // Rich editors / Electron & Chromium contenteditable inputs often report Document with ValueIsReadOnly == false
                if (ct == UIA_DocumentControlTypeId)
                {
                    if (elem.GetCurrentPropertyValue(UIA_ValueIsReadOnlyPropertyId, out var roObj) == 0 && roObj is bool ro && !ro)
                    {
                        return true;
                    }
                }
            }
        }
        catch
        {
            _cachedUia = null;
            // Fall back to false (Reader) if UIA fails.
        }

        return false;
    }

    public static void EnableRoundedCorners(nint hwnd)
    {
        try
        {
            const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
            int preference = 2; // DWMWCP_ROUND
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
        }
        catch
        {
            // Ignore on older Windows versions.
        }
    }

    public static void EnableDarkTitleBar(nint hwnd)
    {
        try
        {
            const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
            int enabled = 1;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int));
        }
        catch
        {
            // Ignore on older Windows versions.
        }
    }

    public static async Task WaitForModifiersReleaseAsync(int maxWaitMs = 600)
    {
        ushort[] modifiers = [VK_MENU, VK_CONTROL, VK_SHIFT, VK_LWIN, VK_RWIN];
        const int stepMs = 15;

        for (var elapsed = 0; elapsed < maxWaitMs; elapsed += stepMs)
        {
            var anyDown = false;
            foreach (var vk in modifiers)
            {
                if ((GetAsyncKeyState(vk) & 0x8000) != 0)
                {
                    anyDown = true;
                    break;
                }
            }

            if (!anyDown)
            {
                await Task.Delay(20);
                return;
            }

            await Task.Delay(stepMs);
        }
    }

    public static async Task<bool> SendCtrlKeyAsync(char key)
    {
        var vk = char.ToUpperInvariant(key) switch
        {
            'A' => VK_A,
            'C' => VK_C,
            'V' => VK_V,
            _ => (ushort)char.ToUpperInvariant(key)
        };

        var cbSize = Marshal.SizeOf<INPUT>();
        INPUT[] down =
        [
            CreateKeyInput(VK_CONTROL, keyUp: false),
            CreateKeyInput(vk, keyUp: false)
        ];
        var sentDown = SendInput((uint)down.Length, down, cbSize);

        await Task.Delay(25);

        INPUT[] up =
        [
            CreateKeyInput(vk, keyUp: true),
            CreateKeyInput(VK_CONTROL, keyUp: true)
        ];
        var sentUp = SendInput((uint)up.Length, up, cbSize);

        if (sentDown == 0 || sentUp == 0)
        {
            var err = Marshal.GetLastWin32Error();
            AppLogger.Error($"SendInput failed for Ctrl+{key}: sentDown={sentDown}, sentUp={sentUp}, cbSize={cbSize}, win32Err={err}");
            return false;
        }

        return true;
    }

    private static INPUT CreateKeyInput(ushort vk, bool keyUp)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new INPUTUNION
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = (ushort)MapVirtualKeyW(vk, MAPVK_VK_TO_VSC),
                    dwFlags = keyUp ? KEYEVENTF_KEYUP : 0,
                    time = 0,
                    dwExtraInfo = 0
                }
            }
        };
    }

    public sealed class PopupKeyInterceptor : IDisposable
    {
        private readonly Func<Keys, bool> _onKeyDown;
        private readonly LowLevelKeyboardProc _proc;
        private nint _hookId;

        public PopupKeyInterceptor(Func<Keys, bool> onKeyDown)
        {
            _onKeyDown = onKeyDown;
            _proc = HookCallback;
            using var curProcess = Process.GetCurrentProcess();
            using var curModule = curProcess.MainModule;
            var modHandle = GetModuleHandle(curModule?.ModuleName);
            _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, modHandle, 0);
        }

        private nint HookCallback(int nCode, nint wParam, nint lParam)
        {
            if (nCode >= 0 && (wParam == WM_KEYDOWN || wParam == WM_SYSKEYDOWN))
            {
                var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                var key = (Keys)info.vkCode;
                if (_onKeyDown(key))
                {
                    return 1;
                }
            }

            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            if (_hookId != 0)
            {
                UnhookWindowsHookEx(_hookId);
                _hookId = 0;
            }
        }
    }
}
