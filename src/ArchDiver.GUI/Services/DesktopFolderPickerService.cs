using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;

namespace ArchDiver.GUI.Services;

/// <summary>
/// Default implementation of <see cref="IFolderPickerService"/> that utilizes Avalonia's <see cref="IStorageProvider"/>.
/// </summary>
public class DesktopFolderPickerService : IFolderPickerService
{
    public async Task<string?> OpenFolderPickerAsync(string title = "Select Codebase Directory to Analyze with ArchDiver Core")
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && desktop.MainWindow != null)
        {
            var folders = await desktop.MainWindow.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = title,
                AllowMultiple = false
            });

            if (folders.Count > 0)
            {
                return folders[0].Path.LocalPath;
            }
        }

        return null;
    }
}
