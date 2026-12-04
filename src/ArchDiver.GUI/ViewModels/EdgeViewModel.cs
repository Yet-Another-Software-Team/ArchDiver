using ArchDiver.Shared.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ArchDiver.GUI.ViewModels;

public partial class EdgeViewModel : ViewModelBase
{
    private readonly Edge _model;

    [ObservableProperty]
    private NodeViewModel _source;

    [ObservableProperty]
    private NodeViewModel _target;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isHovered;

    [ObservableProperty]
    private bool _isHighlighted;

    [ObservableProperty]
    private bool _isVisible = true;

    public EdgeViewModel(Edge model, NodeViewModel source, NodeViewModel target)
    {
        _model = model;
        _source = source;
        _target = target;
    }

    public Edge Model => _model;

    public int SourceId => _model.SourceId;
    public int TargetId => _model.TargetId;

    public EdgeType Type
    {
        get => _model.Type;
        set
        {
            if (_model.Type != value)
            {
                _model.Type = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TypeDisplayName));
                OnPropertyChanged(nameof(Label));
            }
        }
    }

    public string TypeDisplayName => Type switch
    {
        EdgeType.ComponentContainsComponent => "Component → Component",
        EdgeType.ComponentContainsClass => "Component → Class",
        EdgeType.ClassContainedByComponent => "Class ∈ Component",
        EdgeType.ClassImportsClass => "Class → Class (Import)",
        _ => Type.ToString()
    };

    public string Label => Type switch
    {
        EdgeType.ComponentContainsComponent => "contains",
        EdgeType.ComponentContainsClass => "contains",
        EdgeType.ClassContainedByComponent => "in",
        EdgeType.ClassImportsClass => "imports",
        _ => Type.ToString()
    };
}
