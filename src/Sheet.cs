using System.Windows;
using System.Windows.Media;

namespace PlainLeaf;

/// <summary>The sheet of a copybook behind a note: its shadow on the panel beside, the red margin and the ruled lines. Empty with the other themes.</summary>
public sealed class Sheet : FrameworkElement
{
    const double MarginGap = 13, Shade = 9;

    NoteEditor? _editor;

    public Sheet()
    {
        IsHitTestVisible = false;
        // Subscribed only while on screen: a static event would keep a closed window alive.
        Loaded += (_, _) => { Theme.Changed -= InvalidateVisual; Theme.Changed += InvalidateVisual; };
        Unloaded += (_, _) => Theme.Changed -= InvalidateVisual;
    }

    /// <summary>The text whose lines are ruled.</summary>
    public void Attach(NoteEditor editor)
    {
        _editor = editor;
        var view = editor.TextArea.TextView;
        void Again() { if (Theme.Paper) InvalidateVisual(); }
        view.VisualLinesChanged += (_, _) => Again();
        view.ScrollOffsetChanged += (_, _) => Again();
        editor.IsVisibleChanged += (_, _) => Again();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (!Theme.Paper || _editor is not { IsVisible: true } editor) return;
        var at = editor.TranslatePoint(new Point(), this);
        double pixel = 1 / VisualTreeHelper.GetDpi(this).DpiScaleY;
        double Snap(double v) => Math.Round(v / pixel) * pixel;

        if (App.Settings?.Ruled != false)
            foreach (double y in editor.RuledLines(ActualHeight - at.Y))
                if (y >= 0) dc.DrawRectangle(Theme.Get("Rule"), null, new Rect(0, Snap(at.Y + y), ActualWidth, pixel));
        if (at.X < MarginGap * 2) return; // a small window has no room for the margin
        dc.DrawRectangle(Theme.Get("Margin"), null, new Rect(Snap(at.X - MarginGap), 0, pixel, ActualHeight));
        dc.DrawRectangle(Shadow, null, new Rect(-Shade, 0, Shade, ActualHeight));
    }

    static readonly Brush Shadow = MakeShadow();
    static LinearGradientBrush MakeShadow()
    {
        var b = new LinearGradientBrush(Color.FromArgb(0, 70, 50, 20), Color.FromArgb(46, 70, 50, 20), 0);
        b.Freeze();
        return b;
    }
}
