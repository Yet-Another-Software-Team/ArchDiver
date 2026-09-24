using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using ArchDiver.GUI.ViewModels;
using ArchDiver.Shared.Models;

namespace ArchDiver.GUI.Controls;

public class GraphCanvasControl : Control
{
    public static readonly StyledProperty<System.Collections.ObjectModel.ObservableCollection<NodeViewModel>?> NodesProperty =
        AvaloniaProperty.Register<GraphCanvasControl, System.Collections.ObjectModel.ObservableCollection<NodeViewModel>?>(nameof(Nodes));

    public static readonly StyledProperty<System.Collections.ObjectModel.ObservableCollection<EdgeViewModel>?> EdgesProperty =
        AvaloniaProperty.Register<GraphCanvasControl, System.Collections.ObjectModel.ObservableCollection<EdgeViewModel>?>(nameof(Edges));

    public static readonly StyledProperty<NodeViewModel?> SelectedNodeProperty =
        AvaloniaProperty.Register<GraphCanvasControl, NodeViewModel?>(nameof(SelectedNode), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<EdgeViewModel?> SelectedEdgeProperty =
        AvaloniaProperty.Register<GraphCanvasControl, EdgeViewModel?>(nameof(SelectedEdge), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<double> ZoomProperty =
        AvaloniaProperty.Register<GraphCanvasControl, double>(nameof(Zoom), defaultValue: 1.0, defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<double> PanXProperty =
        AvaloniaProperty.Register<GraphCanvasControl, double>(nameof(PanX), defaultValue: 0.0, defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<double> PanYProperty =
        AvaloniaProperty.Register<GraphCanvasControl, double>(nameof(PanY), defaultValue: 0.0, defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<bool> ShowGridProperty =
        AvaloniaProperty.Register<GraphCanvasControl, bool>(nameof(ShowGrid), defaultValue: true);

    // Brushes and Pens matching the modern sleek mockup palette
    private static readonly IBrush CanvasBgBrush = new SolidColorBrush(Color.FromRgb(15, 20, 30));
    private static readonly IBrush GridDotBrush = new SolidColorBrush(Color.FromArgb(45, 148, 163, 184));

    // Vibrant Node Brushes (Solid Squircles)
    private static readonly IBrush BlueNodeBrush = new SolidColorBrush(Color.FromRgb(74, 159, 255));   // Clean / Low
    private static readonly IBrush AmberNodeBrush = new SolidColorBrush(Color.FromRgb(217, 145, 18));  // Medium / Cyclic
    private static readonly IBrush RedNodeBrush = new SolidColorBrush(Color.FromRgb(220, 53, 53));     // High Severity

    // Node Outline & Selection
    private static readonly IPen SelectedNodeRingPen = new Pen(new SolidColorBrush(Color.FromRgb(255, 255, 255)), 2.8);
    private static readonly IPen HoverNodeRingPen = new Pen(new SolidColorBrush(Color.FromArgb(160, 255, 255, 255)), 1.8);

    // Edge Pens matching mockup colors
    private static readonly IPen BlueEdgePen = new Pen(new SolidColorBrush(Color.FromRgb(74, 159, 255)), 2.2);
    private static readonly IPen AmberEdgePen = new Pen(new SolidColorBrush(Color.FromRgb(217, 145, 18)), 2.2);
    private static readonly IPen SelectedEdgePen = new Pen(new SolidColorBrush(Color.FromRgb(255, 255, 255)), 2.8);

    private static readonly Typeface MonospaceTypeface = new Typeface("JetBrains Mono, Consolas, Roboto Mono, Courier New, monospace");

    // Interaction state
    private NodeViewModel? _draggedNode;
    private Point _dragOffset;
    private bool _isPanning;
    private Point _lastPanPoint;

    static GraphCanvasControl()
    {
        AffectsRender<GraphCanvasControl>(
            NodesProperty,
            EdgesProperty,
            SelectedNodeProperty,
            SelectedEdgeProperty,
            ZoomProperty,
            PanXProperty,
            PanYProperty,
            ShowGridProperty);
    }

    public GraphCanvasControl()
    {
        ClipToBounds = true;
    }

    public System.Collections.ObjectModel.ObservableCollection<NodeViewModel>? Nodes
    {
        get => GetValue(NodesProperty);
        set => SetValue(NodesProperty, value);
    }

    public System.Collections.ObjectModel.ObservableCollection<EdgeViewModel>? Edges
    {
        get => GetValue(EdgesProperty);
        set => SetValue(EdgesProperty, value);
    }

    public NodeViewModel? SelectedNode
    {
        get => GetValue(SelectedNodeProperty);
        set => SetValue(SelectedNodeProperty, value);
    }

    public EdgeViewModel? SelectedEdge
    {
        get => GetValue(SelectedEdgeProperty);
        set => SetValue(SelectedEdgeProperty, value);
    }

    public double Zoom
    {
        get => GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    public double PanX
    {
        get => GetValue(PanXProperty);
        set => SetValue(PanXProperty, value);
    }

    public double PanY
    {
        get => GetValue(PanYProperty);
        set => SetValue(PanYProperty, value);
    }

    public bool ShowGrid
    {
        get => GetValue(ShowGridProperty);
        set => SetValue(ShowGridProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == NodesProperty)
        {
            if (change.OldValue is INotifyCollectionChanged oldColl)
                oldColl.CollectionChanged -= OnNodesCollectionChanged;
            if (change.NewValue is INotifyCollectionChanged newColl)
                newColl.CollectionChanged += OnNodesCollectionChanged;

            HookNodeEvents();
        }
        else if (change.Property == EdgesProperty)
        {
            if (change.OldValue is INotifyCollectionChanged oldColl)
                oldColl.CollectionChanged -= OnEdgesCollectionChanged;
            if (change.NewValue is INotifyCollectionChanged newColl)
                newColl.CollectionChanged += OnEdgesCollectionChanged;

            HookEdgeEvents();
        }
    }

    private void OnNodesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        HookNodeEvents();
        InvalidateVisual();
    }

    private void OnEdgesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        HookEdgeEvents();
        InvalidateVisual();
    }

    private void HookNodeEvents()
    {
        if (Nodes == null) return;
        foreach (var node in Nodes)
        {
            node.PropertyChanged -= OnNodeItemPropertyChanged;
            node.PropertyChanged += OnNodeItemPropertyChanged;
        }
    }

    private void HookEdgeEvents()
    {
        if (Edges == null) return;
        foreach (var edge in Edges)
        {
            edge.PropertyChanged -= OnEdgeItemPropertyChanged;
            edge.PropertyChanged += OnEdgeItemPropertyChanged;
        }
    }

    private void OnNodeItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        InvalidateVisual();
    }

    private void OnEdgeItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        InvalidateVisual();
    }

    private Point ScreenToGraph(Point pt)
    {
        return new Point((pt.X - PanX) / Zoom, (pt.Y - PanY) / Zoom);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        var currentPoint = e.GetCurrentPoint(this);
        var graphPt = ScreenToGraph(currentPoint.Position);

        if (currentPoint.Properties.IsLeftButtonPressed)
        {
            // 1. Check if clicked a node
            NodeViewModel? hitNode = null;
            if (Nodes != null)
            {
                for (int i = Nodes.Count - 1; i >= 0; i--)
                {
                    if (Nodes[i].ContainsPoint(graphPt.X, graphPt.Y))
                    {
                        hitNode = Nodes[i];
                        break;
                    }
                }
            }

            if (hitNode != null)
            {
                SelectedNode = hitNode;
                SelectedEdge = null;
                _draggedNode = hitNode;
                _dragOffset = new Point(graphPt.X - hitNode.X, graphPt.Y - hitNode.Y);
                e.Pointer.Capture(this);
                e.Handled = true;
                InvalidateVisual();
                return;
            }

            // 2. Check if clicked an edge
            EdgeViewModel? hitEdge = HitTestEdge(graphPt);
            if (hitEdge != null)
            {
                SelectedEdge = hitEdge;
                SelectedNode = null;
                e.Handled = true;
                InvalidateVisual();
                return;
            }

            // 3. Clicked empty background: deselect or pan
            SelectedNode = null;
            SelectedEdge = null;
            _isPanning = true;
            _lastPanPoint = currentPoint.Position;
            e.Pointer.Capture(this);
            e.Handled = true;
            InvalidateVisual();
        }
        else if (currentPoint.Properties.IsMiddleButtonPressed || currentPoint.Properties.IsRightButtonPressed)
        {
            _isPanning = true;
            _lastPanPoint = currentPoint.Position;
            e.Pointer.Capture(this);
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        var pt = e.GetPosition(this);
        var graphPt = ScreenToGraph(pt);

        if (_draggedNode != null)
        {
            _draggedNode.X = Math.Round(graphPt.X - _dragOffset.X);
            _draggedNode.Y = Math.Round(graphPt.Y - _dragOffset.Y);
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        if (_isPanning)
        {
            PanX += pt.X - _lastPanPoint.X;
            PanY += pt.Y - _lastPanPoint.Y;
            _lastPanPoint = pt;
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        // Hover handling
        bool hoverChanged = false;
        if (Nodes != null)
        {
            foreach (var n in Nodes)
            {
                bool hovered = n.ContainsPoint(graphPt.X, graphPt.Y);
                if (n.IsHovered != hovered)
                {
                    n.IsHovered = hovered;
                    hoverChanged = true;
                }
            }
        }

        if (hoverChanged) InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        if (_draggedNode != null || _isPanning)
        {
            _draggedNode = null;
            _isPanning = false;
            e.Pointer.Capture(null);
            e.Handled = true;
            InvalidateVisual();
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);

        var mousePos = e.GetPosition(this);
        double oldZoom = Zoom;
        double zoomFactor = e.Delta.Y > 0 ? 1.15 : (1.0 / 1.15);
        double newZoom = Math.Clamp(oldZoom * zoomFactor, 0.25, 3.5);

        if (Math.Abs(newZoom - oldZoom) > 0.001)
        {
            PanX = mousePos.X - (mousePos.X - PanX) * (newZoom / oldZoom);
            PanY = mousePos.Y - (mousePos.Y - PanY) * (newZoom / oldZoom);
            Zoom = newZoom;
            InvalidateVisual();
            e.Handled = true;
        }
    }

    private EdgeViewModel? HitTestEdge(Point pt)
    {
        if (Edges == null) return null;

        foreach (var edge in Edges)
        {
            if (!edge.IsVisible) continue;

            double dist = DistanceToSegment(pt, new Point(edge.Source.X, edge.Source.Y), new Point(edge.Target.X, edge.Target.Y));
            if (dist < 8.0)
            {
                return edge;
            }
        }
        return null;
    }

    private static double DistanceToSegment(Point p, Point v, Point w)
    {
        double l2 = (v.X - w.X) * (v.X - w.X) + (v.Y - w.Y) * (v.Y - w.Y);
        if (l2 < 0.0001) return Math.Sqrt((p.X - v.X) * (p.X - v.X) + (p.Y - v.Y) * (p.Y - v.Y));

        double t = Math.Max(0, Math.Min(1, ((p.X - v.X) * (w.X - v.X) + (p.Y - v.Y) * (w.Y - v.Y)) / l2));
        Point projection = new Point(v.X + t * (w.X - v.X), v.Y + t * (w.Y - v.Y));
        return Math.Sqrt((p.X - projection.X) * (p.X - projection.X) + (p.Y - projection.Y) * (p.Y - projection.Y));
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        // 1. Draw canvas background
        context.DrawRectangle(CanvasBgBrush, null, new Rect(0, 0, Bounds.Width, Bounds.Height));

        // 2. Push Zoom & Pan matrix transform
        var transform = Matrix.CreateScale(Zoom, Zoom) * Matrix.CreateTranslation(PanX, PanY);
        using (context.PushTransform(transform))
        {
            // Draw background dot grid in graph space
            if (ShowGrid)
            {
                DrawGrid(context);
            }

            // Draw Edges
            if (Edges != null)
            {
                foreach (var edge in Edges)
                {
                    if (edge.IsVisible)
                    {
                        DrawEdge(context, edge);
                    }
                }
            }

            // Draw Nodes
            if (Nodes != null)
            {
                foreach (var node in Nodes)
                {
                    DrawNode(context, node);
                }
            }
        }
    }

    private void DrawGrid(DrawingContext context)
    {
        var topLeft = ScreenToGraph(new Point(0, 0));
        var botRight = ScreenToGraph(new Point(Bounds.Width, Bounds.Height));

        int step = 32;
        double startX = Math.Floor(topLeft.X / step) * step;
        double endX = Math.Ceiling(botRight.X / step) * step;
        double startY = Math.Floor(topLeft.Y / step) * step;
        double endY = Math.Ceiling(botRight.Y / step) * step;

        for (double x = startX; x <= endX; x += step)
        {
            for (double y = startY; y <= endY; y += step)
            {
                context.DrawEllipse(GridDotBrush, null, new Point(x, y), 1.2, 1.2);
            }
        }
    }

    private void DrawEdge(DrawingContext context, EdgeViewModel edge)
    {
        var src = new Point(edge.Source.X, edge.Source.Y);
        var tgt = new Point(edge.Target.X, edge.Target.Y);

        double dx = tgt.X - src.X;
        double dy = tgt.Y - src.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist < 10) return;

        double unitX = dx / dist;
        double unitY = dy / dist;

        // Radius for square node boundary: 26px
        double nodeHalf = 26.0;

        var startPt = new Point(src.X + unitX * nodeHalf, src.Y + unitY * nodeHalf);
        var endPt = new Point(tgt.X - unitX * nodeHalf, tgt.Y - unitY * nodeHalf);

        // Color matches source node theme or Amber for cyclic
        bool isAmber = edge.Source.Severity == NodeSeverity.Medium || edge.Target.Severity == NodeSeverity.Medium;
        IPen pen = isAmber ? AmberEdgePen : BlueEdgePen;

        if (edge.IsSelected)
        {
            pen = SelectedEdgePen;
        }

        context.DrawLine(pen, startPt, endPt);
        DrawArrowHead(context, endPt, unitX, unitY, pen.Brush);
    }

    private static void DrawArrowHead(DrawingContext context, Point tip, double unitX, double unitY, IBrush? brush)
    {
        double arrowSize = 11;
        double arrowWidth = 6.5;

        Point basePt = new Point(tip.X - unitX * arrowSize, tip.Y - unitY * arrowSize);
        Point left = new Point(basePt.X - unitY * arrowWidth, basePt.Y + unitX * arrowWidth);
        Point right = new Point(basePt.X + unitY * arrowWidth, basePt.Y - unitX * arrowWidth);

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(tip, true);
            ctx.LineTo(left);
            ctx.LineTo(right);
            ctx.EndFigure(true);
        }

        context.DrawGeometry(brush ?? Brushes.White, null, geom);
    }

    private void DrawNode(DrawingContext context, NodeViewModel node)
    {
        double size = 48.0;
        double x = node.X - size / 2.0;
        double y = node.Y - size / 2.0;
        var nodeRect = new Rect(x, y, size, size);
        float cornerRadius = 14f;

        // 1. Selection Ring (Prominent White border ring as seen in Image 2)
        if (node.IsSelected)
        {
            var selectRect = new RoundedRect(new Rect(x - 4, y - 4, size + 8, size + 8), cornerRadius + 3);
            context.DrawRectangle(null, SelectedNodeRingPen, selectRect);
        }
        else if (node.IsHovered || node.IsHighlighted)
        {
            var hoverRect = new RoundedRect(new Rect(x - 3, y - 3, size + 6, size + 6), cornerRadius + 2);
            context.DrawRectangle(null, HoverNodeRingPen, hoverRect);
        }

        // 2. Node Squircle Card Fill
        IBrush fillBrush = node.Severity switch
        {
            NodeSeverity.High => RedNodeBrush,
            NodeSeverity.Medium => AmberNodeBrush,
            _ => BlueNodeBrush
        };

        var cardRect = new RoundedRect(nodeRect, cornerRadius);
        context.DrawRectangle(fillBrush, null, cardRect);

        // 3. Node Name Text (Placed cleanly UNDERNEATH the node in monospace font)
        var nameText = new FormattedText(
            node.Name,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            MonospaceTypeface,
            12.5,
            Brushes.White);

        double labelX = node.X - nameText.Width / 2.0;
        double labelY = node.Y + size / 2.0 + 7.0;
        context.DrawText(nameText, new Point(labelX, labelY));
    }
}
