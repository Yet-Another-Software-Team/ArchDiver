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

    public static readonly StyledProperty<bool> ShowEdgeLabelsProperty =
        AvaloniaProperty.Register<GraphCanvasControl, bool>(nameof(ShowEdgeLabels), defaultValue: true);

    // Brushes and Pens cached for fast rendering
    private static readonly IBrush BackgroundBrush = new SolidColorBrush(Color.FromRgb(20, 24, 33));
    private static readonly IBrush GridDotBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
    private static readonly IBrush ComponentFill = new SolidColorBrush(Color.FromRgb(30, 41, 59));
    private static readonly IBrush ComponentHeader = new SolidColorBrush(Color.FromRgb(59, 130, 246));
    private static readonly IPen ComponentPen = new Pen(new SolidColorBrush(Color.FromRgb(96, 165, 250)), 1.5);

    private static readonly IBrush ClassFill = new SolidColorBrush(Color.FromRgb(26, 46, 38));
    private static readonly IBrush ClassHeader = new SolidColorBrush(Color.FromRgb(16, 185, 129));
    private static readonly IPen ClassPen = new Pen(new SolidColorBrush(Color.FromRgb(52, 211, 153)), 1.5);

    private static readonly IPen SelectionPen = new Pen(new SolidColorBrush(Color.FromRgb(250, 204, 21)), 2.5);
    private static readonly IPen HighlightPen = new Pen(new SolidColorBrush(Color.FromRgb(56, 189, 248)), 2.0);
    private static readonly IPen SmellPen = new Pen(new SolidColorBrush(Color.FromRgb(239, 68, 68)), 2.0);

    // Edge pens
    private static readonly IPen ContainsCompPen = new Pen(new SolidColorBrush(Color.FromRgb(245, 158, 11)), 2.0, DashStyle.Dash);
    private static readonly IPen ContainsClassPen = new Pen(new SolidColorBrush(Color.FromRgb(59, 130, 246)), 2.0);
    private static readonly IPen ContainedByCompPen = new Pen(new SolidColorBrush(Color.FromRgb(168, 85, 247)), 2.0, DashStyle.Dot);
    private static readonly IPen ImportsPen = new Pen(new SolidColorBrush(Color.FromRgb(16, 185, 129)), 2.0);

    private static readonly IBrush LabelBgBrush = new SolidColorBrush(Color.FromArgb(220, 15, 23, 42));
    private static readonly IPen LabelBorderPen = new Pen(new SolidColorBrush(Color.FromArgb(120, 148, 163, 184)), 1.0);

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
            ShowGridProperty,
            ShowEdgeLabelsProperty);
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

    public bool ShowEdgeLabels
    {
        get => GetValue(ShowEdgeLabelsProperty);
        set => SetValue(ShowEdgeLabelsProperty, value);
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
            // 1. Check if clicked a node (reverse iteration to hit top-most first)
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

            // 3. Clicked empty background: start panning or clear selection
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
            _draggedNode.X = graphPt.X - _dragOffset.X;
            _draggedNode.Y = graphPt.Y - _dragOffset.Y;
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
        context.DrawRectangle(BackgroundBrush, null, new Rect(0, 0, Bounds.Width, Bounds.Height));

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

        int step = 40;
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

        double srcRadius = Math.Min(edge.Source.Width, edge.Source.Height) / 2.0;
        double tgtRadius = Math.Min(edge.Target.Width, edge.Target.Height) / 2.0;

        var startPt = new Point(src.X + unitX * srcRadius, src.Y + unitY * srcRadius);
        var endPt = new Point(tgt.X - unitX * tgtRadius, tgt.Y - unitY * tgtRadius);

        IPen pen = edge.Type switch
        {
            EdgeType.ComponentContainsComponent => ContainsCompPen,
            EdgeType.ComponentContainsClass => ContainsClassPen,
            EdgeType.ClassContainedByComponent => ContainedByCompPen,
            EdgeType.ClassImportsClass => ImportsPen,
            _ => ContainsClassPen
        };

        if (edge.IsSelected)
        {
            pen = SelectionPen;
        }
        else if (edge.IsHighlighted)
        {
            pen = HighlightPen;
        }

        context.DrawLine(pen, startPt, endPt);
        DrawArrowHead(context, endPt, unitX, unitY, pen.Brush);

        if (ShowEdgeLabels)
        {
            Point mid = new Point((startPt.X + endPt.X) / 2.0, (startPt.Y + endPt.Y) / 2.0);
            var labelText = new FormattedText(
                edge.Label,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                Typeface.Default,
                9,
                Brushes.LightGray);

            double pillW = labelText.Width + 12;
            double pillH = labelText.Height + 6;
            var pillRect = new RoundedRect(new Rect(mid.X - pillW / 2, mid.Y - pillH / 2, pillW, pillH), 4);

            context.DrawRectangle(LabelBgBrush, LabelBorderPen, pillRect);
            context.DrawText(labelText, new Point(mid.X - labelText.Width / 2, mid.Y - labelText.Height / 2));
        }
    }

    private static void DrawArrowHead(DrawingContext context, Point tip, double unitX, double unitY, IBrush? brush)
    {
        double arrowSize = 10;
        double arrowWidth = 6;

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
        double x = node.X - node.Width / 2.0;
        double y = node.Y - node.Height / 2.0;
        var nodeRect = new Rect(x, y, node.Width, node.Height);

        bool isComp = node.Type == NodeType.Component;
        float cornerRadius = isComp ? 8f : 12f;

        // Selection / Highlight / Smell ring
        if (node.IsSelected)
        {
            var selectRect = new RoundedRect(new Rect(x - 5, y - 5, node.Width + 10, node.Height + 10), cornerRadius + 4);
            context.DrawRectangle(null, SelectionPen, selectRect);
        }
        else if (node.HasSmell)
        {
            var smellRect = new RoundedRect(new Rect(x - 4, y - 4, node.Width + 8, node.Height + 8), cornerRadius + 3);
            context.DrawRectangle(null, SmellPen, smellRect);
        }
        else if (node.IsHighlighted || node.IsHovered)
        {
            var haloRect = new RoundedRect(new Rect(x - 3, y - 3, node.Width + 6, node.Height + 6), cornerRadius + 2);
            context.DrawRectangle(null, HighlightPen, haloRect);
        }

        // Node card background
        var cardRect = new RoundedRect(nodeRect, cornerRadius);
        var bgBrush = isComp ? ComponentFill : ClassFill;
        var borderPen = node.HasSmell ? SmellPen : (isComp ? ComponentPen : ClassPen);
        context.DrawRectangle(bgBrush, borderPen, cardRect);

        // Header accent bar
        if (isComp)
        {
            var barRect = new RoundedRect(new Rect(x + 1, y + 1, node.Width - 2, 6), 6);
            context.DrawRectangle(ComponentHeader, null, barRect);
        }
        else
        {
            var barRect = new RoundedRect(new Rect(x + 1, y + 1, node.Width - 2, 5), 4);
            context.DrawRectangle(ClassHeader, null, barRect);
        }

        // Type tag badge ("COMP" or "CLASS")
        string tag = isComp ? "COMP" : "CLASS";
        var tagColor = isComp ? Color.FromRgb(147, 197, 253) : Color.FromRgb(110, 231, 183);
        var tagText = new FormattedText(
            tag,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold),
            9,
            new SolidColorBrush(tagColor));
        context.DrawText(tagText, new Point(x + 10, y + (isComp ? 10 : 8)));

        // Smell alert badge if smell detected by Core
        if (node.HasSmell)
        {
            var alertText = new FormattedText(
                "SMELL",
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold),
                8,
                new SolidColorBrush(Color.FromRgb(248, 113, 113)));
            context.DrawText(alertText, new Point(x + node.Width - alertText.Width - 28, y + (isComp ? 10 : 8)));
        }

        // Id badge ("#1")
        var idText = new FormattedText(
            $"#{node.Id}",
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            Typeface.Default,
            9,
            new SolidColorBrush(Color.FromRgb(148, 163, 184)));
        context.DrawText(idText, new Point(x + node.Width - idText.Width - 10, y + (isComp ? 10 : 8)));

        // Node Name text
        string displayName = TruncateName(node.Name, isComp ? 14 : 12);
        var nameText = new FormattedText(
            displayName,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold),
            12,
            Brushes.White);

        double nameX = x + (node.Width - nameText.Width) / 2.0;
        double nameY = y + (isComp ? 26 : 22);
        context.DrawText(nameText, new Point(nameX, nameY));
    }

    private static string TruncateName(string name, int maxLen)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;
        if (name.Length <= maxLen) return name;
        return string.Concat(name.AsSpan(0, maxLen - 2), "..");
    }
}
