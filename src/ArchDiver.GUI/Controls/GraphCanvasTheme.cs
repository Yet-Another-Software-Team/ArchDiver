using Avalonia.Media;

namespace ArchDiver.GUI.Controls;

/// <summary>
/// Centralized styling tokens, brushes, pens, and layout constants for <see cref="GraphCanvasControl"/>.
/// Maps directly to the 5 Tailwind color palettes (Slate, Indigo, Red, Amber, Violet).
/// </summary>
public static class GraphCanvasTheme
{
    // ==========================================
    // TAILWIND 5 CORE COLORS (HEX TO RGB)
    // 1. Slate  (#0B0F19, #94A3B8, #CBD5E1)
    // 2. Indigo (#6366F1)
    // 3. Red    (#EF4444)
    // 4. Amber  (#F59E0B)
    // 5. White  (#FFFFFF)
    // ==========================================
    public static readonly Color Slate950 = Color.FromRgb(0x0B, 0x0F, 0x19);
    public static readonly Color Slate400 = Color.FromRgb(0x94, 0xA3, 0xB8);
    public static readonly Color Slate300 = Color.FromRgb(0xCB, 0xD5, 0xE1);
    public static readonly Color Indigo500 = Color.FromRgb(0x63, 0x66, 0xF1);
    public static readonly Color Amber500 = Color.FromRgb(0xF5, 0x9E, 0x0B);
    public static readonly Color Red500 = Color.FromRgb(0xEF, 0x44, 0x44);
    public static readonly Color White = Color.FromRgb(0xFF, 0xFF, 0xFF);

    // Canvas Background & Grid
    public static readonly Color CanvasBackgroundColor = Slate950;
    public static readonly Color GridDotColor = Color.FromArgb(45, Slate400.R, Slate400.G, Slate400.B);

    // Node & Edge palette
    public static readonly Color CleanNodeColor = Indigo500;
    public static readonly Color MediumNodeColor = Amber500;
    public static readonly Color HighNodeColor = Red500;
    public static readonly Color NodeLabelColor = Slate300;
    public static readonly Color SelectionColor = White;

    public static readonly IBrush CanvasBgBrush = new SolidColorBrush(CanvasBackgroundColor);
    public static readonly IBrush GridDotBrush = new SolidColorBrush(GridDotColor);
    public static readonly IBrush CleanNodeBrush = new SolidColorBrush(CleanNodeColor);
    public static readonly IBrush MediumNodeBrush = new SolidColorBrush(MediumNodeColor);
    public static readonly IBrush HighNodeBrush = new SolidColorBrush(HighNodeColor);
    public static readonly IBrush NodeLabelBrush = new SolidColorBrush(NodeLabelColor);
    public static readonly IBrush SelectionBrush = new SolidColorBrush(SelectionColor);

    // Pens
    public const double PenThicknessSelected = 2.8;
    public const double PenThicknessHover = 1.8;
    public const double PenThicknessEdge = 2.2;

    public static readonly IPen SelectedNodeRingPen = new Pen(SelectionBrush, PenThicknessSelected);
    public static readonly IPen HoverNodeRingPen = new Pen(new SolidColorBrush(Color.FromArgb(160, White.R, White.G, White.B)), PenThicknessHover);
    public static readonly IPen CleanEdgePen = new Pen(CleanNodeBrush, PenThicknessEdge);
    public static readonly IPen MediumEdgePen = new Pen(MediumNodeBrush, PenThicknessEdge);
    public static readonly IPen SelectedEdgePen = new Pen(SelectionBrush, PenThicknessSelected);

    // Typography
    public static readonly Typeface MonospaceTypeface = new Typeface("JetBrains Mono, Consolas, Roboto Mono, Courier New, monospace");
    public const double NodeLabelFontSize = 11.0;
    public const double NodeLabelMarginTop = 7.0;

    // ==========================================
    // GEOMETRIC & LAYOUT CONSTANTS
    // ==========================================
    public const double NodeSize = 48.0;
    public const double NodeHalfSize = NodeSize / 2.0;
    public const float NodeCornerRadius = 14f;
    public const double NodeSelectionPadding = 4.0;
    public const double NodeHoverPadding = 3.0;

    public const double EdgeEndNodeMargin = 26.0;
    public const double MinEdgeLength = 10.0;
    public const double ArrowSize = 11.0;
    public const double ArrowWidth = 6.5;

    public const int GridStep = 32;
    public const double GridDotRadius = 1.2;

    // ==========================================
    // INTERACTION & MATH CONSTANTS
    // ==========================================
    public const double MinZoom = 0.25;
    public const double MaxZoom = 3.5;
    public const double ZoomFactor = 1.15;
    public const double ZoomEpsilon = 0.001;

    public const double DragHysteresisDistanceSquared = 16.0;
    public const double SelectionConfidenceCutoff = 0.12;
    public const double HoverConfidenceCutoff = 0.35;

    public const double NodeGaussianSigma = 18.0;
    public const double EdgeGaussianSigma = 10.0;
    public const double EdgeEndPenaltyDistance = 14.0;
    public const double EdgePriorWeight = 0.75;
    public const double NodeMaxConfidence = 1.0;
    public const double NodeBaseConfidence = 0.88;
}
