using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Barkeep.Windows;

public class MainWindow : Window
{
    private readonly Plugin plugin;

    public MainWindow(Plugin plugin) : base("Barkeep###BarkeepMain")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(400, 300),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void Draw()
    {
        var player = Plugin.PlayerState;
        if (!player.IsLoaded || !player.ClassJob.IsValid)
        {
            ImGui.TextUnformatted("Log in to a character to use Barkeep.");
            return;
        }

        ImGui.TextUnformatted($"Current job: {player.ClassJob.Value.Abbreviation}");
        ImGui.TextUnformatted($"Library folder: {plugin.LibraryPath}");

        if (ImGui.Button("Settings"))
            plugin.ToggleSettingsUi();
    }
}
