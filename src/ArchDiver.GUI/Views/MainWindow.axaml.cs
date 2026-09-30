using Avalonia.Controls;
using Avalonia.Interactivity;
using ArchDiver.GUI.ViewModels;

namespace ArchDiver.GUI.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    public async void OnBrowseFolderClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            await vm.BrowseFolderAsync();
        }
    }
}
