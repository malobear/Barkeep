// Barkeep: The starting point. Dalamud creates this when Barkeep loads: it sets up the windows,
// the /barkeep command and the shared pieces (library, backups, xivbars client).
// Works with: everything. Start here, then see docs/how-it-works.md.

using System;
using System.IO;
using Barkeep.Library;
using Barkeep.Online;
using Barkeep.Windows;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace Barkeep;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static IUnlockState UnlockState { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IGameConfig GameConfig { get; private set; } = null!;

    private const string CommandName = "/barkeep";

    public Configuration Configuration { get; }
    public Backups Backups { get; }
    public LayoutLibrary Library { get; }
    public FolderWatcher Watcher { get; } = new();
    public XivBarsClient XivBars { get; } = new(typeof(Plugin).Assembly.GetName().Version?.ToString(3) ?? "0");

    private readonly WindowSystem windowSystem = new("Barkeep");
    private readonly MainWindow mainWindow;
    private readonly SettingsWindow settingsWindow;

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Backups = new Backups(() => LibraryPath, () => Configuration.BackupsToKeep);
        Library = new LayoutLibrary(() => LibraryPath, RecycleBin.Send);

        mainWindow = new MainWindow(this);
        settingsWindow = new SettingsWindow(this);
        windowSystem.AddWindow(mainWindow);
        windowSystem.AddWindow(settingsWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open Barkeep. Use \"/barkeep settings\" for settings.",
        });

        PluginInterface.UiBuilder.Draw += windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleSettingsUi;
    }

    /// <summary>The folder that holds saved layouts, with a Backups subfolder inside.</summary>
    public string LibraryPath =>
        string.IsNullOrWhiteSpace(Configuration.LibraryFolder)
            ? Path.Combine(PluginInterface.ConfigDirectory.FullName, "Layouts")
            : Configuration.LibraryFolder;

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleSettingsUi;
        CommandManager.RemoveHandler(CommandName);
        windowSystem.RemoveAllWindows();
        Watcher.Dispose();
        XivBars.Dispose();
    }

    private void OnCommand(string command, string args)
    {
        if (args.Trim().Equals("settings", StringComparison.OrdinalIgnoreCase))
            ToggleSettingsUi();
        else
            ToggleMainUi();
    }

    public void ToggleMainUi() => mainWindow.Toggle();
    public void ToggleSettingsUi() => settingsWindow.Toggle();
}
