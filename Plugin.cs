using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using XIVRolladeck.IPC;
using XIVRolladeck.Systems;
using XIVRolladeck.UI;

namespace XIVRolladeck;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] public static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] public static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] public static IPluginLog Log { get; private set; } = null!;
    [PluginService] public static IFramework Framework { get; private set; } = null!;
    [PluginService] public static INotificationManager Notifications { get; private set; } = null!;

    public static IPCLifestream Lifestream { get; private set; } = null!;

    private const string CommandName = "/rolladeck";

    private readonly WindowSystem _windowSystem = new("XIVRolladeck");
    private readonly Configuration _config;

    private readonly LiveDJService _service;
    private readonly FavoritesManager _favorites;
    private readonly Systems.NotificationManager _notifications;
    private readonly RefreshController _refresh;
    private readonly MainWindow _mainWindow;

    public Plugin()
    {
        _config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        Lifestream = new IPCLifestream(PluginInterface, Log);

        _service = new LiveDJService();
        _favorites = new FavoritesManager(_config);
        _notifications = new Systems.NotificationManager(Notifications, _favorites);
        _refresh = new RefreshController(Framework, _service, _notifications);

        _mainWindow = new MainWindow(_refresh, _favorites);
        _windowSystem.AddWindow(_mainWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open the XIV Rolladeck live DJ list"
        });

        PluginInterface.UiBuilder.Draw += DrawUI;
        PluginInterface.UiBuilder.OpenMainUi += OpenMainUI;

        if (_config.ShowWindowOnLogin)
            _mainWindow.IsOpen = true;
    }

    private void OnCommand(string command, string args)
    {
        _mainWindow.IsOpen = !_mainWindow.IsOpen;
    }

    private void DrawUI()
    {
        _windowSystem.Draw();
    }

    private void OpenMainUI()
    {
        _mainWindow.IsOpen = true;
    }

    public void Dispose()
    {
        CommandManager.RemoveHandler(CommandName);

        PluginInterface.UiBuilder.Draw -= DrawUI;
        PluginInterface.UiBuilder.OpenMainUi -= OpenMainUI;

        _windowSystem.RemoveAllWindows();

        _refresh.Dispose();
        _service.Dispose();
        _mainWindow.Dispose();
    }
}