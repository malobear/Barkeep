// Barkeep: Barkeep's settings, saved by Dalamud: where the library folder is and how many backups to keep.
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

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
