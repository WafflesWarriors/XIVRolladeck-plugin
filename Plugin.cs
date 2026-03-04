using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using System;
using System.IO;
using XIVRolladeck.UI;

namespace XIVRolladeck;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] public static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] public static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] public static Dalamud.Plugin.Services.IPluginLog Log { get; private set; } = null!;


    private const string CommandName = "/rolladeck";

    private readonly MainWindow _mainWindow;
    private readonly WindowSystem _windowSystem;
    private readonly Configuration _config;

    public Plugin()
    {
        _config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        _mainWindow = new MainWindow();
        _windowSystem = new WindowSystem("XIVRolladeck");
        _windowSystem.AddWindow(_mainWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open the XIV Rolladeck live DJ list"
        });

        PluginInterface.UiBuilder.Draw += DrawUI;
        PluginInterface.UiBuilder.OpenMainUi += OpenMainUI;

        if (_config.ShowWindowOnLogin)
        {
            _mainWindow.IsOpen = true;
        }
    }

    private void OnCommand(string command, string args)
    {
        _mainWindow.IsOpen = !_mainWindow.IsOpen;
    }

    private void DrawUI() => _windowSystem.Draw();
    private void OpenMainUI() => _mainWindow.IsOpen = true;

    public void Dispose()
    {
        _windowSystem.RemoveAllWindows();
        _mainWindow.Dispose();
        CommandManager.RemoveHandler(CommandName);
        PluginInterface.UiBuilder.Draw -= DrawUI;
        PluginInterface.UiBuilder.OpenMainUi -= OpenMainUI;
    }
}