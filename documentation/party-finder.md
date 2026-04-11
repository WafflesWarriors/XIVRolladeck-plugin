# Party Finder Integration

## Overview

When the FFXIV Party Finder window (`LookingForGroup`) is open, XIV Rolladeck automatically opens beside it and locks to its position and height. This lets you browse live DJs and venues side by side while recruiting a group, without juggling windows or switching focus.

---

## Behavior

### When Party Finder opens

- XIV Rolladeck's main window is made visible (`IsOpen = true`).
- On every frame while Party Finder is visible:
  - The plugin window is positioned to the **left** of Party Finder with a 4-pixel gap.
  - The plugin window height is set to match the rendered screen height of Party Finder (`RootNode->Height * Scale`).
  - The window becomes **non-moveable** and **non-resizable** (NoMove + NoResize flags are added).

### When Party Finder closes

- NoMove and NoResize flags are removed — the window becomes freely moveable and resizable again.
- If **Close when Party Finder closes** is enabled, the plugin window closes automatically.

### Opening the plugin manually

The plugin opens normally via `/rolladeck` regardless of Party Finder state. The attachment behavior only triggers when Party Finder opens while the plugin was not already open.

---

## Config Options

Located in **Settings → General → Party Finder**.

| Setting | Default | Description |
|---------|---------|-------------|
| `AttachToPartyFinder` | `true` | Master toggle. When on, auto-opens and docks the plugin window to the Party Finder window. |
| `CloseWithPartyFinder` | `false` | When on, closes the plugin window when Party Finder closes. |

---

## Implementation Details

**Detection:** `Plugin.cs` hooks `IFramework.Update` and checks `GameGui.GetAddonByName("LookingForGroup", 1)` each frame. A rising-edge flag (`_wasPfOpen`) triggers `IsOpen = true` on the first frame the addon becomes visible.

**Positioning and sizing:** Handled in `MainWindow.PreDraw()` (called before ImGui renders the window each frame):

```csharp
// Position: directly left of Party Finder with a 4px gap
ImGui.SetNextWindowPos(new Vector2(addon.X - _lastWindowWidth - gap, addon.Y));

// Height: match Party Finder's rendered screen height
float pfHeight = atkUnit->RootNode->Height * atkUnit->Scale;
ImGui.SetNextWindowSize(new Vector2(_lastWindowWidth, pfHeight));
```

`_lastWindowWidth` is captured at the end of each Draw call so the position calculation uses the actual rendered width from the previous frame (one-frame lag, imperceptible).

**Lock/unlock:** `ImGuiWindowFlags.NoMove` and `ImGuiWindowFlags.NoResize` are added to `Flags` while Party Finder is visible, then removed when it closes. The Dalamud `Size` and `SizeCondition` are also temporarily managed to avoid fighting with the explicit `SetNextWindowSize` call.

---

## Files

| File | Role |
|------|------|
| `Configuration.cs` | `AttachToPartyFinder`, `CloseWithPartyFinder` |
| `Plugin.cs` | `OnFrameworkUpdate` — rising-edge detection, `IsOpen = true` |
| `UI/MainWindow.cs` | `PreDraw` — position/size lock, flag management, close-on-PF-close logic |
| `UI/ConfigWindow.cs` | "Party Finder" section in General tab |
