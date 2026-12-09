using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ArchDiver.GUI.ViewModels;

/// <summary>
/// Represents a class inside an architecture component, containing its constituent methods.
/// </summary>
public partial class ClassMetricItem : ObservableObject
{
    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private double _lcom;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChevronIcon))]
    private bool _isExpanded;

    public string ChevronIcon => IsExpanded ? "▼" : "▶";

    public ObservableCollection<MethodMetricItem> Methods { get; } = new();

    public int MethodsCount => Methods.Count;

    public int LinesOfCode => Methods.Sum(m => m.LinesOfCode);

    public int CyclomaticComplexity => Methods.Count > 0
        ? (int)Math.Round(Methods.Average(m => m.CyclomaticComplexity))
        : 0;

    public int UniqueLocalIdentifiers => Methods.Sum(m => m.UniqueLocalIdentifiers);

    public ClassMetricItem(
        string name,
        double lcom = 0.0,
        IEnumerable<MethodMetricItem>? methods = null,
        bool isExpanded = true)
    {
        _name = name;
        _lcom = lcom;
        _isExpanded = isExpanded;

        if (methods != null)
        {
            foreach (var m in methods)
            {
                Methods.Add(m);
            }
        }
    }

    [RelayCommand]
    private void Toggle()
    {
        IsExpanded = !IsExpanded;
    }
}
