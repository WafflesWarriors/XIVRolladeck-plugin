using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Textures;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Game.Gui;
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
    [PluginService] public static INotificationManager DalamudNotifications { get; private set; } = null!;
    [PluginService] public static ITextureProvider Textures { get; private set; } = null!;
    [PluginService] public static IGameGui GameGui { get; private set; } = null!;
    [PluginService] public static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] public static IClientState ClientState { get; private set; } = null!;

    public static IPCLifestream Lifestream { get; private set; } = null!;
    public static Systems.NotificationManager NotificationManager { get; private set; } = null!;
    public static Systems.HousingDetector HousingDetector { get; private set; } = null!;
    public static ImageCacheService Images { get; private set; } = null!;


    private const string CommandName   = "/rolladeck";
    private const string CommandAlias1 = "/xivrolladeck";
    private const string CommandAlias2 = "/rdk";

    private readonly WindowSystem _windowSystem = new("XIV Rolladeck");
    public Configuration Config { get; private set; }

    private readonly LiveDJService _service;
    private readonly FavoritesManager _favorites;
    private readonly Systems.NotificationManager _notifications;
    private readonly Systems.HousingDetector _housingDetector;
    private readonly RefreshController _refresh;
    private readonly MainWindow _mainWindow;
    private ConfigWindow? _configWindow;


    public Plugin()
    {
        // Load config
        Config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        SaveConfig();

        // IPC + systems
        Lifestream = new IPCLifestream(PluginInterface, Log);
        _service = new LiveDJService();
        _favorites = new FavoritesManager(Config);
        _notifications = new Systems.NotificationManager(DalamudNotifications, _favorites, Log);
        NotificationManager = _notifications;
        _housingDetector = new Systems.HousingDetector(ClientState, Framework, ChatGui, DalamudNotifications, _service, Config, Log);
        HousingDetector = _housingDetector;
        _refresh = new RefreshController(Framework, _service, Config, _notifications, Log);
        _refresh.OnDataUpdated += _housingDetector.OnLiveDataRefreshed;
        Images = new ImageCacheService(PluginInterface, Textures, Log);


        // Main window
        _mainWindow = new MainWindow(_refresh, _favorites, Config, this, Log, Lifestream, DalamudNotifications, Images);
        _windowSystem.AddWindow(_mainWindow);

        // Config window
        _configWindow = new ConfigWindow(this, Config, _notifications, _favorites, _refresh, Lifestream);
        _windowSystem.AddWindow(_configWindow);

        // Commands
        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open XIV Rolladeck. Use 'config' to open settings."
        });
        CommandManager.AddHandler(CommandAlias1, new CommandInfo(OnCommand)
        {
            HelpMessage  = "Alias for /rolladeck",
            ShowInHelp   = false,
        });
        CommandManager.AddHandler(CommandAlias2, new CommandInfo(OnCommand)
        {
            HelpMessage  = "Alias for /rolladeck",
            ShowInHelp   = false,
        });

        // UI events
        PluginInterface.UiBuilder.Draw += DrawUI;
        PluginInterface.UiBuilder.OpenMainUi += OpenMainUI;
        PluginInterface.UiBuilder.OpenConfigUi += OpenConfigUi;
        Framework.Update += OnFrameworkUpdate;

        if (Config.ShowWindowOnLogin)
            _mainWindow.IsOpen = true;
    }

    private bool _wasPfOpen = false;

    private void OnFrameworkUpdate(Dalamud.Plugin.Services.IFramework framework)
    {
        if (!Config.AttachToPartyFinder) return;

        var addon   = GameGui.GetAddonByName("LookingForGroup", 1);
        bool pfOpen = !addon.IsNull && addon.IsVisible;

        if (pfOpen && !_wasPfOpen)
            _mainWindow.IsOpen = true;

        _wasPfOpen = pfOpen;
    }

    private void OnCommand(string command, string args)
    {
        if (args.Trim().ToLowerInvariant() == "config")
            OpenConfigUi();
        else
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

    public void OpenConfigUi()
    {
        _configWindow!.IsOpen = true;
    }


    public void SaveConfig()
    {
        PluginInterface.SavePluginConfig(Config);
    }

    public void RefreshNow()
    {
        _refresh.ForceRefresh();
    }

    public void ResetMainWindowSize()
    {
        _mainWindow.RequestSizeReset();
    }


    public void Dispose()
    {
        CommandManager.RemoveHandler(CommandName);
        CommandManager.RemoveHandler(CommandAlias1);
        CommandManager.RemoveHandler(CommandAlias2);

        Framework.Update -= OnFrameworkUpdate;
        PluginInterface.UiBuilder.Draw -= DrawUI;
        PluginInterface.UiBuilder.OpenMainUi -= OpenMainUI;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenConfigUi;

        _windowSystem.RemoveAllWindows();

        Images.Dispose();

        _refresh.OnDataUpdated -= _housingDetector.OnLiveDataRefreshed;
        _housingDetector.Dispose();
        _refresh.Dispose();
        _service.Dispose();
        _mainWindow.Dispose();
    }
}