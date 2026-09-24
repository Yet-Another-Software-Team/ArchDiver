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

    public void SetRealMethods(IEnumerable<MethodMetricItem> methods)
    {
        Methods.Clear();
        bool first = true;
        foreach (var m in methods)
        {
            if (first)
            {
                m.IsExpanded = true;
                first = false;
            }
            Methods.Add(m);
        }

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
        double dx = px - (X + Width / 2);
        double dy = py - (Y + Height / 2);
        double r = Math.Max(Width, Height) / 2;
        return (dx * dx + dy * dy) <= (r * r);
    }

    public int EfferentCount => OutDegree;
    public int AfferentCount => InDegree;
}
