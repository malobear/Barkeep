// Barkeep: Barkeep's settings, saved by Dalamud: library folder, backups to keep, and controller options.
// Changed in: Windows/SettingsWindow.cs.

using System;
using Dalamud.Configuration;

namespace Barkeep;

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 0;

    /// <summary>Folder for saved layouts and backups. Empty means the default folder.</summary>
    public string LibraryFolder { get; set; } = string.Empty;

    /// <summary>How many automatic backups to keep before the oldest are removed.</summary>
    public int BackupsToKeep { get; set; } = 10;

    /// <summary>Button names for cross hotbars: PlayStation (Triangle, L2...) or Xbox (Y, LT...).</summary>
    public Barkeep.Layouts.ButtonStyle ButtonStyle { get; set; } = Barkeep.Layouts.ButtonStyle.PlayStation;

    /// <summary>
    /// The name put on layouts you make from your own bars, so friends know who shared them.
    /// Empty by default: Barkeep never uses your character name unless you type it here.
    /// </summary>
    public string AuthorName { get; set; } = string.Empty;

    /// <summary>For controller players: list cross hotbars before normal hotbars.</summary>
    public bool CrossHotbarsFirst { get; set; }

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
