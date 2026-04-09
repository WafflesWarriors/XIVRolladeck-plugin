# Beta Feature Flags

## Overview

Unfinished or experimental features are hidden behind a beta flag system so they can be tested in-game without being visible to general users. The pattern is lightweight — a boolean on `Configuration`, a hidden chat command to toggle it, and a conditional render in the UI.

---

## How It Works

### 1. The flag lives in `Configuration.cs`

Add a `bool` property defaulting to `false`:

```csharp
// Configuration.cs
public bool EnableMyFeature { get; set; } = false;
```

Because `Configuration` is serialized to disk by Dalamud, the flag persists across sessions once a tester enables it.

### 2. The toggle is a hidden subcommand of `/rolladeck`

Dalamud doesn't support multi-word commands (`/rolladeck foo` routes to `OnCommand` with `args = "foo"`). Add a `case` to the `switch` in `Plugin.cs:OnCommand`:

```csharp
// Plugin.cs — OnCommand switch
case "myfeature":
    Config.EnableMyFeature = !Config.EnableMyFeature;
    SaveConfig();
    ChatGui.Print($"[XIV Rolladeck] My Feature {(Config.EnableMyFeature ? "ENABLED" : "DISABLED")}");
    break;
```

Keep `ShowInHelp = false` on the parent command — there's nothing extra to register. The case is automatically reachable via all three command aliases (`/rolladeck`, `/xivrolladeck`, `/rdk`).

### 3. Gate the UI behind the flag

Only render the feature if the flag is on:

```csharp
// ConfigWindow.cs — Draw()
if (_config.EnableMyFeature)
{
    if (ImGui.BeginTabItem("My Feature")) { DrawMyFeatureTab(); ImGui.EndTabItem(); }
}
```

Use the same guard anywhere else the feature touches the UI (cards, action bars, etc.).

---

## Existing Example — Account Linking

The account sync tab is the first feature using this pattern:

| Piece | Location |
|-------|----------|
| Flag | `Configuration.EnableAccountLinking` (default `false`) |
| Toggle command | `/rolladeck beta` (or `/rdk beta`, `/xivrolladeck beta`) |
| UI gate | `ConfigWindow.cs:Draw()` wraps the Account tab |

To enable it as a tester: type `/rolladeck beta` in any chat channel. A confirmation prints to chat and the Account tab appears in `/rolladeck config` immediately.

---

## Shipping a Feature

When a beta feature is ready to go live:

1. Change the default in `Configuration.cs` from `false` to `true`.
2. Remove the `case` from `OnCommand` (and any `ChatGui.Print` call).
3. Remove the `if (_config.EnableX)` guard from the UI — just render unconditionally.
4. Delete the flag property from `Configuration.cs` and replace any remaining `_config.EnableX` references with `true` or remove the condition entirely.

The serialized config files of existing users will have the old `false` value, but since you've removed the property, Dalamud's deserializer ignores the stale key — no migration needed.
