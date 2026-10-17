using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;
using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace XIVRolladeck.IPC;

public sealed class IPCLifestream
{
    private const string Prefix = "Lifestream";

    private readonly IPluginLog _log;
    private bool     _cachedAvailable    = false;
    private DateTime _availableCacheExpiry = DateTime.MinValue;
    private readonly ICallGateSubscriber<IDalamudPlugin> _instance;
    private readonly ICallGateSubscriber<bool> _isBusy;
    private readonly ICallGateSubscriber<string, object> _executeCommand;
    private readonly ICallGateSubscriber<string, string, string, string, bool, bool, (string Name, int World, int City, int Ward, int PropertyType, int Plot, int Apartment, bool ApartmentSubdivision, bool AliasEnabled, string Alias)> _buildAddressBookEntry;

    public IPCLifestream(IDalamudPluginInterface pi, IPluginLog log)
    {
        _log = log;
        _instance = pi.GetIpcSubscriber<IDalamudPlugin>($"{Prefix}.Instance");
        _isBusy = pi.GetIpcSubscriber<bool>($"{Prefix}.IsBusy");
        _executeCommand = pi.GetIpcSubscriber<string, object>($"{Prefix}.ExecuteCommand");
        _buildAddressBookEntry = pi.GetIpcSubscriber<string, string, string, string, bool, bool, (string Name, int World, int City, int Ward, int PropertyType, int Plot, int Apartment, bool ApartmentSubdivision, bool AliasEnabled, string Alias)>($"{Prefix}.BuildAddressBookEntry");
    }

    public bool IsAvailable()
    {
        if (DateTime.UtcNow < _availableCacheExpiry)
            return _cachedAvailable;

        try
        {
            _ = _isBusy.InvokeFunc();
            _cachedAvailable = true;
        }
        catch (Exception ex)
        {
            _log.Debug($"Lifestream IPC unavailable: {ex.Message}");
            _cachedAvailable = false;
        }

        _availableCacheExpiry = DateTime.UtcNow.AddSeconds(10);
        return _cachedAvailable;
    }

    public bool IsBusy()
    {
        try
        {
            return _isBusy.InvokeFunc();
        }
        catch (Exception ex)
        {
            _log.Debug($"Failed to query Lifestream busy state: {ex.Message}");
            return false;
        }
    }

    public bool TryExecuteCommand(string? lifestreamArguments)
    {
        if (string.IsNullOrWhiteSpace(lifestreamArguments) || !IsAvailable() || IsBusy()) return false;

        try
        {
            _executeCommand.InvokeAction(lifestreamArguments.Trim());
            return true;
        }
        catch (Exception ex)
        {
            _log.Warning($"Failed to send ExecuteCommand to Lifestream: {ex.Message}");
            return false;
        }
    }

    public bool TryGoToVenue(string? lifestreamArguments) => TryExecuteCommand(lifestreamArguments);

    public void TryOpenAddressBook()
    {
        // Strategy 1: call Lifestream's own registered command handler directly
        foreach (var cmd in new[] { "/lifestream", "/ls", "/li" })
        {
            if (Plugin.CommandManager.Commands.TryGetValue(cmd, out var info))
            {
                try
                {
                    info.Handler(cmd, "");
                    _log.Debug($"Opened Lifestream via command: {cmd}");
                    return;
                }
                catch (Exception ex)
                {
                    _log.Debug($"Command {cmd} handler threw: {ex.Message}");
                }
            }
        }

        // Strategy 2: scan all instance fields on the plugin for a WindowSystem by type
        try
        {
            var plugin = _instance.InvokeFunc();
            if (plugin == null) return;

            var pluginType = plugin.GetType();

            WindowSystem? ws = pluginType
                .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Select(f => { try { return f.GetValue(plugin) as WindowSystem; } catch { return null; } })
                .FirstOrDefault(v => v != null);

            // Also check static fields and the Service type
            if (ws == null)
            {
                var allTypes = new[] { pluginType }
                    .Concat(pluginType.Assembly.GetTypes().Where(t => t.Name is "Service" or "Plugin" or "P"));
                foreach (var t in allTypes)
                {
                    ws = t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                        .Select(f => { try { return f.GetValue(null) as WindowSystem; } catch { return null; } })
                        .FirstOrDefault(v => v != null);
                    if (ws != null) break;
                }
            }

            if (ws == null)
            {
                _log.Warning("TryOpenAddressBook: could not locate Lifestream WindowSystem");
                return;
            }

            var target = ws.Windows.FirstOrDefault(w =>
                w.WindowName.Contains("Lifestream", StringComparison.OrdinalIgnoreCase))
                ?? ws.Windows.FirstOrDefault();

            if (target == null)
            {
                _log.Warning($"TryOpenAddressBook: WindowSystem found but has no windows");
                return;
            }

            target.IsOpen = true;
            _log.Debug($"Opened Lifestream window: {target.WindowName}");
        }
        catch (Exception ex)
        {
            _log.Warning($"TryOpenAddressBook fallback failed: {ex.Message}");
        }
    }

    public bool TryBuildAddressBookEntry(string world, string city, string ward, string plotOrApartment, bool isApartment, bool isSubdivision, string? venueName, out (string Name, int World, int City, int Ward, int PropertyType, int Plot, int Apartment, bool ApartmentSubdivision, bool AliasEnabled, string Alias)? entry)
    {
        entry = null;
        if (!IsAvailable() || IsBusy()) return false;

        try
        {
            var built = _buildAddressBookEntry.InvokeFunc(world, city, ward, plotOrApartment, isApartment, isSubdivision);

            if (!string.IsNullOrWhiteSpace(venueName))
            {
                built = (venueName.Trim(), built.World, built.City, built.Ward, built.PropertyType, built.Plot, built.Apartment, built.ApartmentSubdivision, true, venueName.Trim());
            }

            entry = built;
            return true;
        }
        catch (Exception ex)
        {
            _log.Warning($"Failed to build Lifestream address book entry: {ex.Message}");
            return false;
        }
    }

    public bool TryAddAddressBookEntry(string world, string city, string ward, string plotOrApartment, bool isApartment, bool isSubdivision, string? venueName)
    {
        if (!TryBuildAddressBookEntry(world, city, ward, plotOrApartment, isApartment, isSubdivision, venueName, out var entry) || entry == null) return false;

        try
        {
            var plugin = _instance.InvokeFunc();
            if (plugin == null)
            {
                _log.Warning("Failed to get Lifestream plugin instance");
                return false;
            }

            var pluginType = plugin.GetType();
            var configField = pluginType.GetField("Config", BindingFlags.Instance | BindingFlags.NonPublic);
            var config = configField?.GetValue(plugin);
            if (config == null)
            {
                _log.Warning("Failed to resolve Lifestream Config");
                return false;
            }

            var foldersField = config.GetType().GetField("AddressBookFolders", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (foldersField?.GetValue(config) is not IList folders)
            {
                _log.Warning("Failed to resolve Lifestream AddressBookFolders");
                return false;
            }

            var targetFolder = GetOrCreateNamedAddressBookFolder(pluginType.Assembly, folders, "Rolladeck addresses");
            if (targetFolder == null)
            {
                _log.Warning("Could not resolve or create the 'Rolladeck addresses' book");
                return false;
            }

            var entriesField = targetFolder.GetType().GetField("Entries", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (entriesField?.GetValue(targetFolder) is not IList entries)
            {
                _log.Warning("Failed to resolve Lifestream folder entries");
                return false;
            }

            var entryType = pluginType.Assembly.GetType("Lifestream.Data.AddressBookEntry");
            if (entryType == null)
            {
                _log.Warning("Failed to resolve Lifestream.Data.AddressBookEntry");
                return false;
            }

            foreach (var existing in entries.Cast<object>())
            {
                var existingWorld = entryType.GetField("World", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(existing);
                var existingCity = entryType.GetField("City", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(existing);
                var existingWard = entryType.GetField("Ward", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(existing);
                var existingPropertyType = entryType.GetField("PropertyType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(existing);
                var existingPlot = entryType.GetField("Plot", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(existing);
                var existingApartment = entryType.GetField("Apartment", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(existing);
                var existingApartmentSubdivision = entryType.GetField("ApartmentSubdivision", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(existing);

                if (Equals(existingWorld, entry.Value.World) &&
                    Convert.ToInt32(existingCity) == entry.Value.City &&
                    Equals(existingWard, entry.Value.Ward) &&
                    Convert.ToInt32(existingPropertyType) == entry.Value.PropertyType &&
                    Equals(existingPlot, entry.Value.Plot) &&
                    Equals(existingApartment, entry.Value.Apartment) &&
                    Equals(existingApartmentSubdivision, entry.Value.ApartmentSubdivision))
                {
                    entryType.GetField("Name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(existing, entry.Value.Name);
                    entryType.GetField("AliasEnabled", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(existing, entry.Value.AliasEnabled);
                    entryType.GetField("Alias", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(existing, entry.Value.Alias);

                    return TrySaveEzConfig();
                }
            }

            var newEntry = Activator.CreateInstance(entryType);
            if (newEntry == null)
            {
                _log.Warning("Failed to construct Lifestream address book entry");
                return false;
            }

            entryType.GetField("Name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(newEntry, entry.Value.Name);
            entryType.GetField("World", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(newEntry, entry.Value.World);
            entryType.GetField("City", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(newEntry, Enum.ToObject(entryType.GetField("City", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.FieldType, entry.Value.City));
            entryType.GetField("Ward", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(newEntry, entry.Value.Ward);
            entryType.GetField("PropertyType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(newEntry, Enum.ToObject(entryType.GetField("PropertyType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.FieldType, entry.Value.PropertyType));
            entryType.GetField("Plot", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(newEntry, entry.Value.Plot);
            entryType.GetField("Apartment", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(newEntry, entry.Value.Apartment);
            entryType.GetField("ApartmentSubdivision", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(newEntry, entry.Value.ApartmentSubdivision);
            entryType.GetField("AliasEnabled", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(newEntry, entry.Value.AliasEnabled);
            entryType.GetField("Alias", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(newEntry, entry.Value.Alias);

            entries.Add(newEntry);

            return TrySaveEzConfig();
        }
        catch (Exception ex)
        {
            _log.Warning($"Dirty Lifestream address book add failed: {ex}");
            return false;
        }
    }

    private bool TrySaveEzConfig()
    {
        try
        {
            var ezConfigType = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name == "ECommons")?.GetType("ECommons.Configuration.EzConfig");
            var saveMethod = ezConfigType?.GetMethod("Save", BindingFlags.Static | BindingFlags.Public);
            if (saveMethod == null)
            {
                _log.Warning("Failed to resolve ECommons.Configuration.EzConfig.Save");
                return false;
            }

            saveMethod.Invoke(null, null);
            return true;
        }
        catch (Exception ex)
        {
            _log.Warning($"Failed to save Lifestream config via EzConfig.Save: {ex.Message}");
            return false;
        }
    }

    private object? GetOrCreateNamedAddressBookFolder(Assembly lifestreamAssembly, IList folders, string desiredName)
    {
        var existing = GetNamedAddressBookFolder(lifestreamAssembly, folders, desiredName);
        if (existing != null) return existing;

        var folderType = lifestreamAssembly.GetType("Lifestream.Data.AddressBookFolder");
        if (folderType == null)
        {
            _log.Warning("Failed to resolve Lifestream.Data.AddressBookFolder");
            return null;
        }

        var newFolder = Activator.CreateInstance(folderType);
        if (newFolder == null)
        {
            _log.Warning("Failed to construct Lifestream address book folder");
            return null;
        }

        var created = TryCreateAddressBookFolderViaFileSystem(lifestreamAssembly, newFolder, desiredName);
        if (!created)
        {
            _log.Warning($"Failed to create Lifestream address book folder '{desiredName}'");
            return null;
        }

        var resolved = GetNamedAddressBookFolder(lifestreamAssembly, folders, desiredName);
        if (resolved != null) return resolved;

        // The file system should have registered the new folder in Lifestream's config list.
        // If it didn't, entries added to a detached folder would never be saved — so make sure
        // it's actually in the list before handing it back.
        if (!folders.Contains(newFolder))
            folders.Add(newFolder);
        return newFolder;
    }

    private object? GetNamedAddressBookFolder(Assembly lifestreamAssembly, IList folders, string desiredName)
    {
        foreach (var folder in folders.Cast<object>())
        {
            var name = TryGetAddressBookFolderName(lifestreamAssembly, folder);
            if (name != null && name.Equals(desiredName, StringComparison.OrdinalIgnoreCase))
            {
                return folder;
            }
        }

        return null;
    }

    /// <summary>
    /// Resolves Lifestream's static AddressBookFileSystemManager singleton. Lifestream 2.6.x
    /// exposes it as a public static auto-property; older builds (and its public GitHub
    /// source) use a public static field — a GetField-only lookup silently returns null on
    /// 2.6.x, which broke "Save Address". Try the property first, then the field.
    /// </summary>
    private static object? GetAddressBookFileSystemManager(Assembly lifestreamAssembly)
    {
        var serviceType = lifestreamAssembly.GetType("Lifestream.Services.Service");
        if (serviceType == null) return null;

        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        return serviceType.GetProperty("AddressBookFileSystemManager", flags)?.GetValue(null)
            ?? serviceType.GetField("AddressBookFileSystemManager", flags)?.GetValue(null);
    }

    private string? TryGetAddressBookFolderName(Assembly lifestreamAssembly, object folder)
    {
        try
        {
            var manager = GetAddressBookFileSystemManager(lifestreamAssembly);
            if (manager == null) return null;

            var fileSystemField = manager.GetType().GetField("FileSystem", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var fileSystem = fileSystemField?.GetValue(manager);
            if (fileSystem == null) return null;

            var findLeaf = fileSystem.GetType().GetMethod("FindLeaf", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (findLeaf == null) return null;

            var args = new object?[] { folder, null };
            var found = findLeaf.Invoke(fileSystem, args);
            if (found is not bool ok || !ok || args[1] == null) return null;

            var leaf = args[1]!;
            var nameProperty = leaf.GetType().GetProperty("Name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (nameProperty?.GetValue(leaf) is string propName) return propName;

            var nameField = leaf.GetType().GetField("Name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (nameField?.GetValue(leaf) is string fieldName) return fieldName;

            return null;
        }
        catch (Exception ex)
        {
            _log.Debug($"Failed to resolve Lifestream address book folder name: {ex.Message}");
            return null;
        }
    }

    private bool TryCreateAddressBookFolderViaFileSystem(Assembly lifestreamAssembly, object folder, string desiredName)
    {
        try
        {
            var manager = GetAddressBookFileSystemManager(lifestreamAssembly);
            if (manager == null)
            {
                _log.Warning($"Failed to resolve Lifestream AddressBookFileSystemManager (Lifestream {lifestreamAssembly.GetName().Version})");
                return false;
            }

            var fileSystemField = manager.GetType().GetField("FileSystem", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var fileSystem = fileSystemField?.GetValue(manager);
            if (fileSystem == null)
            {
                _log.Warning("Failed to resolve Lifestream address book FileSystem");
                return false;
            }

            var create = fileSystem.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(x => x.Name == "Create" && x.GetParameters().Length == 3);

            if (create == null)
            {
                _log.Warning("Failed to resolve Lifestream FileSystem.Create");
                return false;
            }

            var args   = new object?[] { folder, desiredName, null };
            var result = create.Invoke(fileSystem, args);

            // Create(item, name, out error): don't report success if Lifestream rejected it.
            if (result is false || (args[2] is string err && err.Length > 0))
            {
                _log.Warning($"Lifestream refused to create address book folder '{desiredName}': {args[2] ?? "(no error text)"}");
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _log.Warning($"Failed to create Lifestream address book folder via file system: {ex.Message}");
            return false;
        }
    }
}