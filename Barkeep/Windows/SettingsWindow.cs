using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Barkeep.Windows;

public class SettingsWindow : Window
{
    private readonly Plugin plugin;
    private string folderInput;

    public SettingsWindow(Plugin plugin) : base("Barkeep Settings###BarkeepSettings")
    {
        this.plugin = plugin;
        folderInput = plugin.Configuration.LibraryFolder;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 150),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void Draw()
    {
        var config = plugin.Configuration;

        ImGui.TextUnformatted("Layout library folder (leave empty for the default):");
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("##folder", ref folderInput, 260, ImGuiInputTextFlags.EnterReturnsTrue))
        {
            config.LibraryFolder = folderInput.Trim();
            config.Save();
        }
        ImGui.TextDisabled($"In use: {plugin.LibraryPath}");

        var keep = config.BackupsToKeep;
        ImGui.SetNextItemWidth(120);
        if (ImGui.InputInt("Backups to keep", ref keep))
        {
            config.BackupsToKeep = System.Math.Clamp(keep, 1, 100);
            config.Save();
        }
    }
}
