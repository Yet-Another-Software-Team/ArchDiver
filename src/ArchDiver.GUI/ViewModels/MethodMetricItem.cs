using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ArchDiver.GUI.ViewModels;

public enum NodeSeverity
{
    Low,
    Medium,
    High
}

public partial class MethodMetricItem : ViewModelBase
{
    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _accessLevel = "Private";

    [ObservableProperty]
    private int _linesOfCode = 100;

    [ObservableProperty]
    private int _cyclomaticComplexity = 10;

    [ObservableProperty]
    private int _uniqueLocalIdentifiers = 10;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChevronIcon))]
    private bool _isExpanded;

    public string ChevronIcon => IsExpanded ? "⌄" : "›";

    public MethodMetricItem(string name, string accessLevel, int loc, int complexity, int identifiers, bool isExpanded = false)
    {
        _name = name;
        _accessLevel = accessLevel;
        _linesOfCode = loc;
        _cyclomaticComplexity = complexity;
        _uniqueLocalIdentifiers = identifiers;
        _isExpanded = isExpanded;
    }

    [RelayCommand]
    public void Toggle()
    {
        IsExpanded = !IsExpanded;
    }
}
