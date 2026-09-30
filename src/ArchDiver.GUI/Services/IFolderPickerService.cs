using System.Threading.Tasks;

namespace ArchDiver.GUI.Services;

/// <summary>
/// Abstraction for folder selection dialogs, decoupling ViewModels from Avalonia window APIs.
/// </summary>
public interface IFolderPickerService
{
    Task<string?> OpenFolderPickerAsync(string title = "Select Codebase Directory to Analyze with ArchDiver Core");
}
