using System;
using UnityEngine;

internal class TransparentWindowController : MonoBehaviour
{
    private IntPtr _hwnd;

    internal IntPtr WindowHandle => _hwnd;

    internal void Initialize()
    {
#if !UNITY_EDITOR
        _hwnd = NativeWindowManager.GetActiveWindow();

        // 1. Extend DWM frame into entire client area (must be first)
        NativeWindowManager.MARGINS margins = new NativeWindowManager.MARGINS { cxLeftWidth = -1 };
        NativeWindowManager.DwmExtendFrameIntoClientArea(_hwnd, ref margins);

        // 2. Set extended window style: layered + click-through
        NativeWindowManager.SetWindowLong(
            _hwnd,
            NativeWindowManager.GWL_EXSTYLE,
            NativeWindowManager.WS_EX_LAYERED | NativeWindowManager.WS_EX_TRANSPARENT
        );

        // 3. Set window as topmost
        NativeWindowManager.SetWindowPos(_hwnd, NativeWindowManager.HWND_TOPMOST, 0, 0, 0, 0, 0);
#endif
    }
}
