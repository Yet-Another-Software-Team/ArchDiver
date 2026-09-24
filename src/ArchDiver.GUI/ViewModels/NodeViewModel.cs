using System;
using ArchDiver.Shared.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ArchDiver.GUI.ViewModels;

public partial class NodeViewModel : ViewModelBase
{
    private readonly Node _model;

    [ObservableProperty]
    private double _x;

    [ObservableProperty]
    private double _y;

    [ObservableProperty]
    private double _width = 110;

    [ObservableProperty]
    private double _height = 50;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isHovered;

    [ObservableProperty]
    private bool _isHighlighted;

    [ObservableProperty]
    private int _inDegree;

    [ObservableProperty]
    private int _outDegree;

    [ObservableProperty]
    private float _smellScore;

    [ObservableProperty]
    private bool _hasSmell;

    public NodeViewModel(Node model, double x = 0, double y = 0, float smellScore = 0f)
    {
        _model = model;
        _x = x;
        _y = y;
        _smellScore = smellScore;
        _hasSmell = smellScore >= 0.75f;
        _width = model.Type == NodeType.Component ? 130 : 110;
        _height = model.Type == NodeType.Component ? 54 : 46;
    }

    public Node Model => _model;

    public int Id => _model.Id;

    public string Name
    {
        get => _model.Name;
        set
        {
            if (_model.Name != value)
            {
                _model.Name = value;
                OnPropertyChanged();
            }
        }
    }

    public NodeType Type
    {
        get => _model.Type;
        set
        {
            if (_model.Type != value)
            {
                _model.Type = value;
                Width = value == NodeType.Component ? 130 : 110;
                Height = value == NodeType.Component ? 54 : 46;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TypeDisplayName));
            }
        }
    }

    public double[] Features
    {
        get => _model.Features;
        set
        {
            _model.Features = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FeaturesString));
        }
    }

    public string TypeDisplayName => Type switch
    {
        NodeType.Component => "Component (Module)",
        NodeType.Class => "Class / Type",
        _ => Type.ToString()
    };

    public string FeaturesString => Features.Length == 0
        ? "None"
        : string.Join(", ", Features);

    public string SmellScoreDisplay => SmellScore > 0
        ? $"{SmellScore:P1} {(HasSmell ? "(Smell Alert!)" : "(Low Risk)")}"
        : "Not evaluated";

    public int TotalDegree => InDegree + OutDegree;

    public bool ContainsPoint(double px, double py)
    {
        double halfW = Width / 2.0;
        double halfH = Height / 2.0;
        return px >= (X - halfW) && px <= (X + halfW) &&
               py >= (Y - halfH) && py <= (Y + halfH);
    }
}
