using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using ArchDiver.Shared.Models;

namespace ArchDiver.GUI.ViewModels;

public partial class NodeViewModel : ObservableObject
{
    private readonly Node _model;

    [ObservableProperty]
    private double _x;

    [ObservableProperty]
    private double _y;

    [ObservableProperty]
    private double _width = 52;

    [ObservableProperty]
    private double _height = 52;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isHovered;

    [ObservableProperty]
    private bool _isHighlighted;

    [ObservableProperty]
    private float _smellScore;

    [ObservableProperty]
    private bool _hasSmell;

    [ObservableProperty]
    private NodeSeverity _severity = NodeSeverity.Low;

    [ObservableProperty]
    private string _smellName = "Clean Component";

    [ObservableProperty]
    private int _inDegree;

    [ObservableProperty]
    private int _outDegree;

    [ObservableProperty]
    private int _uniqueIdentifiersCount = 0;

    [ObservableProperty]
    private int _averageCyclomaticComplexity = 0;

    /// <summary>
    /// Classes contained within this component in hierarchical order.
    /// </summary>
    public ObservableCollection<ClassMetricItem> Classes { get; } = new();

    public bool HasClasses => Classes.Count > 0;

    /// <summary>
    /// Flat collection of all constituent methods across classes (for metrics/convenience).
    /// </summary>
    public ObservableCollection<MethodMetricItem> Methods { get; } = new();

    public bool HasMethods => Methods.Count > 0;

    public NodeViewModel(Node model, double x = 0, double y = 0, float smellScore = 0f)
    {
        _model = model;
        _x = x;
        _y = y;
        _smellScore = smellScore;
        _width = 52;
        _height = 52;

        UpdateSmellProfile(smellScore);
    }

    public void UpdateSmellProfile(float score)
    {
        SmellScore = score;
        if (score >= 0.70f)
        {
            Severity = NodeSeverity.High;
            HasSmell = true;
            SmellName = "God Component";
        }
        else if (score >= 0.50f)
        {
            Severity = NodeSeverity.Medium;
            HasSmell = true;
            SmellName = "Feature Concentration";
        }
        else
        {
            Severity = NodeSeverity.Low;
            HasSmell = false;
            SmellName = "Clean Component";
        }
    }

    /// <summary>
    /// Populates hierarchical classes and their constituent methods for this component.
    /// </summary>
    public void SetRealClasses(IEnumerable<ClassMetricItem> classes)
    {
        Classes.Clear();
        Methods.Clear();

        bool firstClass = true;
        foreach (var c in classes)
        {
            c.IsExpanded = firstClass;
            firstClass = false;
            Classes.Add(c);

            bool firstMethod = true;
            foreach (var m in c.Methods)
            {
                m.IsExpanded = firstMethod;
                firstMethod = false;
                Methods.Add(m);
            }
        }

        RecalculateAverages();
    }

    /// <summary>
    /// Populates constituent methods directly, wrapping them in a class representation.
    /// </summary>
    public void SetRealMethods(IEnumerable<MethodMetricItem> methods)
    {
        Classes.Clear();
        Methods.Clear();

        var methodList = methods.ToList();
        bool first = true;
        foreach (var m in methodList)
        {
            if (first)
            {
                m.IsExpanded = true;
                first = false;
            }
            Methods.Add(m);
        }

        if (methodList.Count > 0)
        {
            var defaultClass = new ClassMetricItem(Name, 0.0, methodList, isExpanded: true);
            Classes.Add(defaultClass);
        }

        RecalculateAverages();
    }

    private void RecalculateAverages()
    {
        if (Methods.Count > 0)
        {
            AverageCyclomaticComplexity = (int)Math.Round(Methods.Average(m => m.CyclomaticComplexity));
            UniqueIdentifiersCount = Methods.Sum(m => m.UniqueLocalIdentifiers);
        }
        else
        {
            AverageCyclomaticComplexity = 0;
            UniqueIdentifiersCount = 0;
        }

        OnPropertyChanged(nameof(Classes));
        OnPropertyChanged(nameof(HasClasses));
        OnPropertyChanged(nameof(Methods));
        OnPropertyChanged(nameof(HasMethods));
    }

    public Node Model => _model;

    public int Id => _model.Id;

    public string Name => _model.Name;

    public NodeType Type => _model.Type;

    public double[] Features => _model.Features;

    public bool ContainsPoint(double px, double py)
    {
        double dx = px - X;
        double dy = py - Y;
        double r = Math.Max(Width, Height) / 2.0;
        return (dx * dx + dy * dy) <= (r * r);
    }

    public int EfferentCount => OutDegree;
    public int AfferentCount => InDegree;
}
