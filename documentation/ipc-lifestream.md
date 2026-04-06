# Lifestream IPC Integration

**File:** `IPC/IPCLifestream.cs`

This is the most complex file in the project. It bridges XIVRolladeck with the [Lifestream](https://github.com/NightmareXIV/Lifestream) plugin using a combination of Dalamud IPC and direct reflection into Lifestream's internals.

---

## Why Reflection?

Lifestream does not expose a full public API for address book management. Rather than adding a direct assembly reference (which would break whenever Lifestream updates), `IPCLifestream` accesses Lifestream's private types at runtime via reflection. This is more fragile but decouples XIVRolladeck from Lifestream's build cycle.

All reflection calls are wrapped in try/catch. Failures are logged but never crash the plugin.

---

## Capabilities

### 1. Availability & Status
```csharp
bool IsAvailable()   // true if Lifestream IPC is functional
bool IsBusy()        // true if Lifestream is mid-teleport
```

Check `IsAvailable()` before any other operation. The UI uses this to decide whether to show Lifestream-dependent buttons.

### 2. Teleportation
```csharp
void TryExecuteCommand(string lifestreamArguments)
void TryGoToVenue(string lifestreamArguments)   // alias
```

Passes a raw command string to Lifestream's IPC execute endpoint. The `Lifestream` field on a `LiveDJ` object contains the correct argument string pre-formatted by the API.

**Example:** `TryGoToVenue(dj.Lifestream)` where `dj.Lifestream` might be `"w Goblet 8 42"`.

### 3. Address Book Entry Creation
```csharp
bool TryAddAddressBookEntry(LiveDJ dj)
```

Full workflow:
1. Build the entry tuple from DJ venue data (`TryBuildAddressBookEntry`)
2. Get or create the "Rolladeck addresses" folder in Lifestream's address book
3. Check for a duplicate entry by comparing world + ward + plot coordinates
4. If duplicate exists: update the alias name
5. If no duplicate: create a new entry
6. Save Lifestream's config via EzConfig

Returns `true` if successful.

**Required fields on `LiveDJ`** for this to work:
- `World` — target world name
- `District` / `Zone` — housing zone (e.g. Goblet)
- `Ward` — ward number
- `Plot` — plot number
- `VenueName` — used as the address book alias

If any required field is missing or blank, the method returns `false` without attempting anything.

### 4. Address Book Window
```csharp
void TryOpenAddressBook()
```

Attempts to open Lifestream's main window using three fallback strategies (in order):
1. Invoke a known slash command handler (`/lifestream`, `/ls`, `/li`)
2. Reflect on the Lifestream plugin instance's `WindowSystem` to find and toggle the main window
3. Scan the assembly's static fields and `Service` class for a `WindowSystem` instance

If all three fail, the call is a no-op.

---

## Folder Management

The address book entries created by this plugin live in a folder called **"Rolladeck addresses"** inside Lifestream's address book. This folder is created automatically if it doesn't exist.

```csharp
object? GetOrCreateNamedAddressBookFolder(object addressBookManager, string folderName)
```

Internally uses:
1. `TryCreateAddressBookFolderViaFileSystem()` — uses Lifestream's `FileSystem` API to create a folder node
2. `TryGetAddressBookFolderName()` — reflects into the folder object to read its display name for comparison

---

## Reflection Targets

When working on this file, these are the Lifestream internals being accessed:

| Target | Access Method | Purpose |
|--------|--------------|---------|
| `Lifestream.Config` | Static field/property reflection | Root config object |
| `Config.AddressBookManager` | Property reflection | Address book container |
| `AddressBookManager.Entries` | Field reflection | List of address book entries |
| `AddressBookManager.RootFolder` | Field reflection | Root folder for hierarchy |
| `AddressBookEntry` | Constructor + field set | Create new entry |
| `EzConfig.Save()` | Static method invoke | Persist after changes |
| `WindowSystem` | Field scan | Open Lifestream's UI |

---

## Debugging

If Lifestream integration stops working after a Lifestream update, enable **Debug Notifications** in the Config window — this logs every reflection step and failure reason. Check `/xllog` (Dalamud log) for output.

Common failure points after a Lifestream update:
- Field/property renamed → reflection returns null
- `AddressBookEntry` constructor signature changed → entry creation fails
- IPC endpoint name changed → `IsAvailable()` returns false

When this happens, inspect Lifestream's source for the changed type and update the reflection targets in `IPCLifestream.cs`.
