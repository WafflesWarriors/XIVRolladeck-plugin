using System;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Game.Gui.PartyFinder;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Textures;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Game.Gui;
using XIVRolladeck.Api;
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
    [PluginService] public static IObjectTable      ObjectTable  { get; private set; } = null!;
    [PluginService] public static IPartyFinderGui   PartyFinder  { get; private set; } = null!;

    public static IPCLifestream                Lifestream          { get; private set; } = null!;
    public static Systems.NotificationManager  NotificationManager { get; private set; } = null!;
    public static Systems.HousingDetector      HousingDetector     { get; private set; } = null!;
    public static ImageCacheService            Images              { get; private set; } = null!;
    public static Systems.VenueDirectoryService VenueDirectory     { get; private set; } = null!;
    public static Systems.PartyFinderMonitor   PartyFinderMonitor  { get; private set; } = null!;


    private const string CommandName   = "/rolladeck";
    private const string CommandAlias1 = "/xivrolladeck";
    private const string CommandAlias2 = "/rdk";

    private readonly WindowSystem _windowSystem = new("XIV Rolladeck");
    public Configuration Config { get; private set; }

    private readonly RolladeckClient _client;
    private readonly LiveDJService _service;
    private readonly FavoritesManager _favorites;
    private readonly Systems.NotificationManager _notifications;
    private readonly Systems.HousingDetector _housingDetector;
    private readonly RefreshController _refresh;
    private readonly MainWindow _mainWindow;
    private ConfigWindow? _configWindow;
    // private UI.PartyFinderOverlay? _pfOverlay; // overlay disabled — revisit later


    public Plugin()
    {
        // Load config
        Config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Config.SearchTerm = "";
        SaveConfig();

        // IPC + systems
        Lifestream = new IPCLifestream(PluginInterface, Log);
        _client    = new RolladeckClient();
        _service   = new LiveDJService();
        _favorites = new FavoritesManager(Config, _client);
        _notifications = new Systems.NotificationManager(DalamudNotifications, _favorites, Log);
        NotificationManager = _notifications;
        _housingDetector = new Systems.HousingDetector(ClientState, Framework, ChatGui, DalamudNotifications, _service, Config, Log);
        HousingDetector = _housingDetector;
        _refresh = new RefreshController(Framework, _service, Config, _notifications, Log);
        _refresh.OnDataUpdated += _housingDetector.OnLiveDataRefreshed;
        _refresh.OnDataUpdated += OnRefreshDataUpdated;
        Images = new ImageCacheService(PluginInterface, Textures, Log);

        VenueDirectory     = new Systems.VenueDirectoryService(_client, Config);
        PartyFinderMonitor = new Systems.PartyFinderMonitor(PartyFinder, VenueDirectory);

        // Fetch venue directory in background; re-evaluate any listings received before it loaded
        FireAndForget(VenueDirectory.RefreshAsync().ContinueWith(_ => PartyFinderMonitor.Reprocess()));

        // Kick off web sync on startup if linked (fire-and-forget)
        // After sync completes, reprocess so reconcile runs with the now-populated _webDjIds.
        if (Config.IsLinked)
            FireAndForget(SyncThenReconcileAsync());


        // Main window
        _mainWindow = new MainWindow(_refresh, _favorites, Config, this, Log, Lifestream, DalamudNotifications, Images);
        _windowSystem.AddWindow(_mainWindow);
        // _pfOverlay = new UI.PartyFinderOverlay(Images, _mainWindow); // overlay disabled — revisit later

        // Config window
        _configWindow = new ConfigWindow(this, Config, _notifications, _favorites, _refresh, Lifestream, _client);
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

    private DateTime _lastFavoritesSync = DateTime.MinValue;
    private static readonly TimeSpan FavoritesSyncCooldown = TimeSpan.FromMinutes(5);

    private void OnRefreshDataUpdated()
    {
        _favorites.ReconcileLiveDJsWithWebFavorites(_refresh.CurrentDJs);
        _favorites.ReconcileLiveVenuesWithWebFavorites(_refresh.CurrentVenues);

        // Periodically re-sync web favorites so changes made on the website appear in the plugin.
        if (Config.IsLinked && DateTime.UtcNow - _lastFavoritesSync >= FavoritesSyncCooldown)
        {
            _lastFavoritesSync = DateTime.UtcNow;
            FireAndForget(SyncAndReconcileDirectAsync());
        }
    }

    // Sync web favorites then reconcile directly (avoids re-triggering OnDataUpdated via ReprocessCurrentData).
    private async System.Threading.Tasks.Task SyncAndReconcileDirectAsync()
    {
        await _favorites.SyncFromWebAsync().ConfigureAwait(false);
        _favorites.ReconcileLiveDJsWithWebFavorites(_refresh.CurrentDJs);
        _favorites.ReconcileLiveVenuesWithWebFavorites(_refresh.CurrentVenues);
    }

    // Sync web favorites then immediately reconcile against current live data.
    // Fixes the race where PerformRefresh fires OnDataUpdated before SyncFromWebAsync returns.
    private async System.Threading.Tasks.Task SyncThenReconcileAsync()
    {
        await _favorites.SyncFromWebAsync().ConfigureAwait(false);
        _refresh.ReprocessCurrentData();
    }

    private static void FireAndForget(System.Threading.Tasks.Task task)
    {
        task.ContinueWith(
            t => Log.Error($"[Plugin] Unhandled exception: {t.Exception?.Flatten()}"),
            System.Threading.CancellationToken.None,
            System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted,
            System.Threading.Tasks.TaskScheduler.Default);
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
        switch (args.Trim().ToLowerInvariant())
        {
            case "config":
                OpenConfigUi();
                break;
            case "beta":
                OnBetaCommand();
                break;
            default:
                _mainWindow.IsOpen = !_mainWindow.IsOpen;
                break;
        }
    }

    private void OnBetaCommand()
    {
        Config.EnableAccountLinking = !Config.EnableAccountLinking;
        SaveConfig();
        var state = Config.EnableAccountLinking ? "ENABLED" : "DISABLED";
        ChatGui.Print($"[XIV Rolladeck] Account Linking {state}");
    }

    private void DrawUI()
    {
        _windowSystem.Draw();
        // _pfOverlay?.Draw(PartyFinderMonitor.EnrichedListings.ToList()); // overlay disabled — revisit later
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
        _refresh.OnDataUpdated -= OnRefreshDataUpdated;
        PartyFinderMonitor.Dispose();
        VenueDirectory.Dispose();
        _housingDetector.Dispose();
        _refresh.Dispose();
        _service.Dispose();
        _client.Dispose();
        _mainWindow.Dispose();
    }
}