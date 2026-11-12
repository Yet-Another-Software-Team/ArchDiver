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

    // Interaction state with movement hysteresis
    private NodeViewModel? _potentialDragNode;
    private bool _isDraggingNode;
    private Point _pointerPressScreenPos;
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

    /// <summary>
    /// Computes the selection probability score of a Node given a pointer position in screen coordinates.
    /// Uses Gaussian probability likelihood with distance in screen space to remain robust across all zoom levels.
    /// </summary>
    public double ComputeNodeProbability(NodeViewModel node, Point screenPt)
    {
        double nodeCenterX = node.X * Zoom + PanX;
        double nodeCenterY = node.Y * Zoom + PanY;
        double nodeHalf = 24.0 * Zoom; // 48px standard node diameter in graph space

        double left = nodeCenterX - nodeHalf;
        double right = nodeCenterX + nodeHalf;
        double top = nodeCenterY - nodeHalf;
        double bottom = nodeCenterY + nodeHalf;

        // Euclidean distance from pointer to rectangular card boundary in screen coordinates
        double clampedX = Math.Clamp(screenPt.X, left, right);
        double clampedY = Math.Clamp(screenPt.Y, top, bottom);
        double boxDist = Math.Sqrt((screenPt.X - clampedX) * (screenPt.X - clampedX) + (screenPt.Y - clampedY) * (screenPt.Y - clampedY));
        double centerDist = Math.Sqrt((screenPt.X - nodeCenterX) * (screenPt.X - nodeCenterX) + (screenPt.Y - nodeCenterY) * (screenPt.Y - nodeCenterY));

        // Directly inside the node card: high confidence (0.90 to 1.0, higher closer to center)
        if (boxDist == 0.0)
        {
            double centerRatio = Math.Clamp(centerDist / Math.Max(1.0, nodeHalf), 0.0, 1.0);
            return 1.0 - 0.10 * centerRatio;
        }

        // Outside node card: smooth Gaussian probability falloff (sigma = 18px in screen space)
        const double sigma = 18.0;
        return 0.88 * Math.Exp(-(boxDist * boxDist) / (2.0 * sigma * sigma));
    }

    /// <summary>
    /// Computes the selection probability score of an Edge given a pointer position in screen coordinates.
    /// Penalizes edge likelihood when the click is near endpoint nodes so clicking nodes takes precedence.
    /// </summary>
    public double ComputeEdgeProbability(EdgeViewModel edge, Point screenPt)
    {
        if (!edge.IsVisible) return 0.0;

        double sX = edge.Source.X * Zoom + PanX;
        double sY = edge.Source.Y * Zoom + PanY;
        double tX = edge.Target.X * Zoom + PanX;
        double tY = edge.Target.Y * Zoom + PanY;

        Point sPt = new Point(sX, sY);
        Point tPt = new Point(tX, tY);

        double edgeDist = DistanceToSegment(screenPt, sPt, tPt);

        // Gaussian likelihood with sigma = 10.0 screen pixels and prior weight 0.75
        const double sigma = 10.0;
        double prob = 0.75 * Math.Exp(-(edgeDist * edgeDist) / (2.0 * sigma * sigma));

        // Penalize edge if click is close to either endpoint node center
        double distToSrc = Math.Sqrt((screenPt.X - sX) * (screenPt.X - sX) + (screenPt.Y - sY) * (screenPt.Y - sY));
        double distToTgt = Math.Sqrt((screenPt.X - tX) * (screenPt.X - tX) + (screenPt.Y - tY) * (screenPt.Y - tY));
        double minEndDist = Math.Min(distToSrc, distToTgt);
        double endRadius = 24.0 * Zoom;
        if (minEndDist < endRadius + 14.0)
        {
            double penalty = Math.Clamp((minEndDist - endRadius) / 14.0, 0.05, 1.0);
            prob *= penalty;
        }

        return prob;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        var currentPoint = e.GetCurrentPoint(this);
        var screenPt = currentPoint.Position;
        var graphPt = ScreenToGraph(screenPt);

        if (currentPoint.Properties.IsLeftButtonPressed)
        {
            // Probabilistic selection: compute maximum likelihood across all candidate nodes and edges
            NodeViewModel? bestNode = null;
            double maxNodeProb = 0.0;

            if (Nodes != null)
            {
                for (int i = Nodes.Count - 1; i >= 0; i--)
                {
                    double p = ComputeNodeProbability(Nodes[i], screenPt);
                    if (p > maxNodeProb)
                    {
                        maxNodeProb = p;
                        bestNode = Nodes[i];
                    }
                }
            }

            EdgeViewModel? bestEdge = null;
            double maxEdgeProb = 0.0;

            if (Edges != null)
            {
                foreach (var edge in Edges)
                {
                    double p = ComputeEdgeProbability(edge, screenPt);
                    if (p > maxEdgeProb)
                    {
                        maxEdgeProb = p;
                        bestEdge = edge;
                    }
                }
            }

            const double SelectionConfidenceCutoff = 0.12;

            if (Math.Max(maxNodeProb, maxEdgeProb) >= SelectionConfidenceCutoff)
            {
                if (maxNodeProb >= maxEdgeProb && bestNode != null)
                {
                    SelectedNode = bestNode;
                    SelectedEdge = null;
                    _potentialDragNode = bestNode;
                    _pointerPressScreenPos = screenPt;
                    _isDraggingNode = false;
                    _dragOffset = new Point(graphPt.X - bestNode.X, graphPt.Y - bestNode.Y);
                }
                else if (bestEdge != null)
                {
                    SelectedEdge = bestEdge;
                    SelectedNode = null;
                    _potentialDragNode = null;
                }

                e.Pointer.Capture(this);
                e.Handled = true;
                InvalidateVisual();
                return;
            }

            // Clicked empty background: deselect active element and initiate canvas pan
            SelectedNode = null;
            SelectedEdge = null;
            _potentialDragNode = null;
            _isPanning = true;
            _lastPanPoint = screenPt;
            e.Pointer.Capture(this);
            e.Handled = true;
            InvalidateVisual();
        }
        else if (currentPoint.Properties.IsMiddleButtonPressed || currentPoint.Properties.IsRightButtonPressed)
        {
            _isPanning = true;
            _lastPanPoint = screenPt;
            e.Pointer.Capture(this);
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        var screenPt = e.GetPosition(this);
        var graphPt = ScreenToGraph(screenPt);

        // Node drag with 4px screen hysteresis to prevent accidental micro-drags during clicks
        if (_potentialDragNode != null)
        {
            double dx = screenPt.X - _pointerPressScreenPos.X;
            double dy = screenPt.Y - _pointerPressScreenPos.Y;
            if (!_isDraggingNode && (dx * dx + dy * dy) > 16.0)
            {
                _isDraggingNode = true;
            }

            if (_isDraggingNode)
            {
                _potentialDragNode.X = Math.Round(graphPt.X - _dragOffset.X);
                _potentialDragNode.Y = Math.Round(graphPt.Y - _dragOffset.Y);
                InvalidateVisual();
                e.Handled = true;
                return;
            }
        }

        if (_isPanning)
        {
            PanX += screenPt.X - _lastPanPoint.X;
            PanY += screenPt.Y - _lastPanPoint.Y;
            _lastPanPoint = screenPt;
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        // Smooth probabilistic hover handling (evaluates in screen space to prevent edge flicker)
        bool hoverChanged = false;
        if (Nodes != null)
        {
            NodeViewModel? topHoverNode = null;
            double topProb = 0.35;

            foreach (var n in Nodes)
            {
                double p = ComputeNodeProbability(n, screenPt);
                if (p > topProb)
                {
                    topProb = p;
                    topHoverNode = n;
                }
            }

            foreach (var n in Nodes)
            {
                bool shouldHover = (n == topHoverNode);
                if (n.IsHovered != shouldHover)
                {
                    n.IsHovered = shouldHover;
                    hoverChanged = true;
                }
            }
        }

        if (hoverChanged) InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        if (_potentialDragNode != null || _isPanning)
        {
            _potentialDragNode = null;
            _isDraggingNode = false;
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
            11,
            node.IsSelected ? Brushes.White : new SolidColorBrush(Color.FromRgb(203, 213, 225))
        );

        double textX = node.X - (nameText.Width / 2.0);
        double textY = y + size + 7.0;
        context.DrawText(nameText, new Point(textX, textY));
    }
}
