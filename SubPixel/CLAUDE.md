# SubPixel — Unity Desktop Overlay Anti-Burn-in App

## Project Overview

Create a Unity project called **SubPixel** — a transparent desktop overlay app for Windows that displays an animated character (pet) walking over **inactive windows** to vary pixel colors on an OLED display, helping reduce static image retention.

The pet should:
- Walk across areas of the screen occupied by **inactive (non-foreground) windows**
- **Avoid the active/foreground window** (the one the user is interacting with)
- **Avoid the mouse cursor** (keep a comfortable radius away)
- **Not walk on empty desktop areas** (no windows = no point)
- Be **opaque** so the OLED pixels underneath actually change color
- The overlay window must be **click-through** on transparent areas so the user can interact with everything normally

This project also serves as a learning exercise for **Unity transparent overlays** for future use in an idle game.

---

## Code Rules

### Access Modifiers
- Prefer `internal` over `public`
- Use `[SerializeField]` with private fields for Inspector

### Code Style
- NO `var` — always use explicit types
- English for all code and comments

### Error Handling
- NO defensive coding — let code fail fast
- NO `GetValueOrDefault()`, `?? default`, silent try-catch
- Direct access: `dictionary[key]` not `dictionary.GetValueOrDefault(key)`
- NO fallbacks with `Resources.Load` — use `[SerializeField]` and fail if not assigned

### Communication (with Claude)
- When facing doubts, options, or design decisions: present multiple choice questions before proceeding
- UPDATE this file ALWAYS when: creating new manager/controller/system, adding new code pattern, changing folder structure, adding new enum or important data type, changing system flow
- Delegate manual Unity tasks to user (create prefabs, drag refs, etc.)

---

## Technical Requirements

### Platform
- Windows 10/11 only
- Unity 6.3 LTS — **Built-in Render Pipeline** (NOT URP — URP overwrites framebuffer alpha)
- Graphics API: **Direct3D11 explicit** (not automatic)
- .NET / C# scripting backend

### Unity Project Settings (all critical for DWM transparency)
- Resolution: Match desktop resolution
- Fullscreen Mode: **Fullscreen Window** (borderless)
- Run in Background: **Yes**
- Color Space: **Gamma** (not Linear)
- **Use DXGI Flip Model Swapchain: OFF** (DWM can't read alpha with flip model)
- **Preserve Framebuffer Alpha: ON** (Unity must keep alpha channel intact)
- Graphics API: **D3D11 explicit** (disable Auto Graphics API)

### Camera Setup
- Clear Flags: **Solid Color**
- Background: **(0, 0, 0, 0)** — transparent black for DWM alpha compositing
- Orthographic projection: size = `Screen.height / 2f` for 1:1 pixel mapping
- Position: `(Screen.width/2, Screen.height/2, -10)` — centers on screen

---

## Architecture

```
Assets/
├── Scripts/
│   ├── Win32/
│   │   └── NativeWindowManager.cs    # P/Invoke wrappers for user32.dll, dwmapi.dll
│   ├── Core/
│   │   ├── TransparentWindowController.cs  # Makes Unity window transparent + topmost + click-through
│   │   └── AppBootstrapper.cs              # Initialization sequence
│   ├── Desktop/
│   │   ├── DesktopWindowEnumerator.cs      # EnumWindows — lists all visible windows and their rects
│   │   ├── ForegroundWindowTracker.cs      # Tracks the currently active window
│   │   └── MouseTracker.cs                 # Tracks cursor position
│   ├── Pet/
│   │   ├── PetController.cs               # Main AI: decides where to go, movement, state machine
│   │   ├── PetAnimator.cs                 # Sprite animation controller
│   │   └── TargetZoneCalculator.cs        # Calculates valid zones (inactive windows minus exclusions)
│   └── Config/
│       └── PetSettings.cs                 # ScriptableObject with configurable parameters
├── Sprites/
│   └── (placeholder sprites for the pet — simple colored square or circle is fine initially)
└── Scenes/
    └── Main.unity
```

---

## Detailed Implementation

### 1. NativeWindowManager.cs — Win32 P/Invoke Wrappers

Wrap all needed Win32 API calls:

```csharp
// Required imports from user32.dll:
[DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] static extern bool GetCursorPos(out POINT lpPoint);
[DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
[DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
[DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr hWnd);
[DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int nIndex);
[DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int nIndex, uint dwNewLong);
[DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
[DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);
[DllImport("user32.dll")] static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
[DllImport("user32.dll")] static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
[DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);

// Required structs:
public struct POINT { public int X, Y; }
public struct RECT { public int Left, Top, Right, Bottom; }
public struct MARGINS { public int cxLeftWidth, cxRightWidth, cyTopHeight, cyBottomHeight; }

// Required constants:
const int GWL_EXSTYLE = -20;
const uint WS_EX_LAYERED = 0x80000;
const uint WS_EX_TRANSPARENT = 0x20;  // Click-through
const uint LWA_COLORKEY = 0x1;
static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
const uint SWP_NOMOVE = 0x0002;
const uint SWP_NOSIZE = 0x0001;
const uint SWP_SHOWWINDOW = 0x0040;
```

### 2. TransparentWindowController.cs — Core Overlay Setup

This is the most critical script. On `Start()`:

1. **Find Unity's own window handle** — use `GetActiveWindow()` or find by window class name
2. **Set window style to layered + transparent:**
   ```csharp
   uint extStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
   SetWindowLong(hwnd, GWL_EXSTYLE, extStyle | WS_EX_LAYERED | WS_EX_TRANSPARENT);
   ```
3. **Set color key transparency** — make a specific color (e.g., magenta `0xFF00FF`) fully transparent:
   ```csharp
   SetLayeredWindowAttributes(hwnd, 0xFF00FF, 0, LWA_COLORKEY);  // magenta = transparent
   ```
4. **Extend DWM frame** for transparency compositing:
   ```csharp
   MARGINS margins = new MARGINS { cxLeftWidth = -1 };  // -1 = extend to entire window
   DwmExtendFrameIntoClientArea(hwnd, ref margins);
   ```
5. **Set window as topmost:**
   ```csharp
   SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
   ```
6. **Unity camera background must be the color key color** (magenta) so all areas without rendered objects become transparent

**IMPORTANT:** The click-through (`WS_EX_TRANSPARENT`) makes the ENTIRE window click-through. Mouse events pass through to whatever is underneath. The pet sprite is visible but not clickable. This is the desired behavior.

**Alternative approach if color key doesn't work well:** Use `DwmExtendFrameIntoClientArea` with margins of -1 and set the camera clear color to (0,0,0,0). Black pixels with alpha=0 become transparent. This approach is cleaner but requires testing.

### 3. DesktopWindowEnumerator.cs — Find All Windows

Every ~0.5 seconds, enumerate all visible windows:

```
EnumWindows callback:
  - Skip windows that are not visible (IsWindowVisible)
  - Skip windows with no title (GetWindowTextLength == 0)
  - Skip our own Unity window
  - Skip windows with WS_EX_TOOLWINDOW style (tooltips, etc.)
  - For each valid window, store: hWnd, RECT (position/size), whether it's the foreground window
  - Return a List<WindowInfo> with all valid window rects
```

### 4. ForegroundWindowTracker.cs

Poll `GetForegroundWindow()` every frame or every 0.1s. Store the RECT of the foreground window as an exclusion zone.

### 5. MouseTracker.cs

Poll `GetCursorPos()` every frame. Define a circular exclusion zone around the cursor (configurable radius, default ~150px).

### 6. TargetZoneCalculator.cs — Where Can the Pet Go?

This is the brain. Calculates valid areas:

```
valid_zones = union(all inactive window rects) - foreground_window_rect - mouse_exclusion_circle
```

Implementation approach:
- Maintain a list of `Rect` for all inactive windows
- Subtract the foreground window rect (if overlapping)
- Subtract the mouse exclusion zone
- From the remaining valid zones, pick a target position for the pet
- When the pet arrives at a position, it should **linger there for a while** (configurable, e.g., 5-15 seconds) to give the pixels time to change, then move to a new spot
- Prefer zones the pet hasn't visited recently (track visited positions loosely)

### 7. PetController.cs — Pet AI State Machine

States:
- **Idle** — standing still at current position, playing idle animation (can vary colors subtly)
- **Walking** — moving toward a target position
- **Lingering** — staying at a spot, cycling through color variations to exercise pixels
- **Fleeing** — mouse got too close, move away quickly

Behavior loop:
1. Get valid zones from TargetZoneCalculator
2. Pick a random position within a valid zone
3. Walk there (smooth lerp or simple movement)
4. Linger for N seconds while cycling sprite colors/animations
5. Pick new target, repeat
6. If mouse approaches within exclusion radius → flee state
7. If foreground window changes and pet is now on the active window → immediately pick new target

### 8. PetSettings.cs — ScriptableObject Config

```csharp
[CreateAssetMenu(fileName = "PetSettings", menuName = "SubPixel/Settings")]
public class PetSettings : ScriptableObject
{
    [Header("Movement")]
    public float moveSpeed = 100f;          // pixels per second
    public float lingerDuration = 10f;      // seconds to stay at each spot
    public float fleeSpeed = 300f;          // pixels per second when fleeing

    [Header("Exclusion")]
    public float mouseExclusionRadius = 150f;  // pixels
    public float windowPollInterval = 0.5f;    // seconds between EnumWindows calls

    [Header("Visuals")]
    public float colorCycleSpeed = 1f;      // how fast to vary colors while lingering
    public int petSizePixels = 64;          // pet sprite size
}
```

---

## Key Implementation Notes

### Transparency Approach
There are two known approaches for Unity transparent overlays on Windows. Try them in this order:

**Approach A — Color Key (simpler):**
- Camera clears to a specific color (magenta `#FF00FF`)
- `SetLayeredWindowAttributes` with `LWA_COLORKEY` makes that exact color transparent
- Everything else (the pet sprite) remains visible
- Pro: Simple. Con: Any magenta pixel in the pet becomes transparent too.

**Approach B — DWM Alpha (cleaner but trickier):**
- Camera clears to (0,0,0,0)
- Use `DwmExtendFrameIntoClientArea` with margins = -1
- Render with a shader that outputs proper alpha
- Pro: True alpha transparency. Con: May need custom shaders and Unity render pipeline tweaks.

Start with Approach A. If it works, ship it. If not, fall back to Approach B.

### Performance Considerations
- This app runs **permanently in the background**. It MUST be lightweight.
- Target: <1% CPU, <50MB RAM, minimal GPU usage
- Use a simple 2D sprite, not 3D
- Poll windows at 0.5s intervals, not every frame
- Poll mouse position at ~10Hz, not every frame (Update is fine, just cache)
- Consider lowering Unity's target framerate: `Application.targetFrameRate = 30;`
- Use `QualitySettings.vSyncCount = 0;` and low target framerate to reduce GPU load

### Build Settings
- Build as a **Windows standalone** (.exe)
- Player Settings → Resolution and Presentation:
  - Fullscreen Mode: Fullscreen Window
  - Resolution: native desktop
  - Allow resolution dialog: disabled
  - Run in Background: enabled
- Scripting Backend: IL2CPP preferred for performance, Mono is fine for prototyping
- Add to Windows startup (optional, user preference) — can be done later

### Excluding Our Own Window from EnumWindows
When enumerating windows, we need to exclude the SubPixel Unity window itself. Store our own hWnd on startup and filter it out in the EnumWindows callback.

---

## Phase 1 — MVP ✅ IMPLEMENTED

Scripts created:
- `Assets/Scripts/Win32/NativeWindowManager.cs` — Win32 P/Invoke (GetActiveWindow, SetWindowLong, SetLayeredWindowAttributes, DwmExtendFrameIntoClientArea, SetWindowPos)
- `Assets/Scripts/Config/PetSettings.cs` — ScriptableObject with movement, exclusion, visuals, performance settings
- `Assets/Scripts/Core/TransparentWindowController.cs` — Color key transparency (magenta), topmost, click-through. Guarded with `#if !UNITY_EDITOR`
- `Assets/Scripts/Core/AppBootstrapper.cs` — Initialization sequence: performance settings → camera 1:1 pixel setup → window transparency → pet init
- `Assets/Scripts/Pet/PetController.cs` — State machine (Idle→Walking→Lingering) with color cycling via HSV

Key patterns:
- **Explicit initialization**: AppBootstrapper calls `Initialize()` on controllers in order. PetController starts `enabled = false`, enabled after init.
- **1:1 pixel mapping**: Camera ortho size = `Screen.height / 2f`, position centered on screen. World units = screen pixels.
- **DWM alpha approach**: Camera clears to `(0,0,0,0)`, `DwmExtendFrameIntoClientArea` with margins=-1 makes alpha=0 pixels transparent. DXGI flip model swapchain must be disabled in Player Settings.

## Phase 2 — Desktop Awareness

5. Enumerate windows and identify inactive ones
6. Track the foreground window and mouse position
7. Constrain pet movement to inactive window areas only

## Phase 3 — Smart Behavior

8. Implement lingering with color cycling at each position
9. Add flee behavior when mouse approaches
10. React to foreground window changes
11. Prefer areas not recently visited

## Phase 4 — Polish

12. Add proper sprite animations (walk, idle, linger, flee)
13. Add a system tray icon with settings (optional)
14. Performance profiling and optimization
15. Auto-start option (optional)

---

## Testing Checklist

- [ ] Window is fully transparent except for the pet sprite
- [ ] Pet is always on top of all windows
- [ ] Clicking through transparent areas reaches the app underneath
- [ ] Pet only walks on areas covered by inactive windows
- [ ] Pet avoids the foreground/active window
- [ ] Pet avoids the mouse cursor
- [ ] Pet lingers at positions for the configured duration
- [ ] Pet colors/animation vary while lingering
- [ ] When switching active windows, pet reacts and moves off the newly active window
- [ ] CPU usage stays below 1-2% during normal operation
- [ ] Works on multi-monitor setups (bonus, not required for MVP)
