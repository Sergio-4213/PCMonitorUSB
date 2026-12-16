using System.Drawing;

namespace PCMonitorUSB.UI;

/// <summary>
/// TabControl that paints its whole header strip (the stock control leaves a white band to the right of the tabs).
/// </summary>
internal sealed class DarkTabControl : TabControl
{
    public DarkTabControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SizeMode = TabSizeMode.Fixed;
        ItemSize = new Size(150, 40);
        Padding = new Point(18, 8);
    }

    protected override void OnSelectedIndexChanged(EventArgs e)
    {
        base.OnSelectedIndexChanged(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Smooth(g);
        g.Clear(Theme.Background);
        if (TabCount == 0) return;

        // Frame around the page area.
        var page = DisplayRectangle;
        using (var pen = new Pen(Theme.Border))
            g.DrawRectangle(pen, Rectangle.Inflate(page, 1, 1));
        using (var line = new Pen(Theme.Border))
            g.DrawLine(line, 0, GetTabRect(0).Bottom, Width, GetTabRect(0).Bottom);

        for (var i = 0; i < TabCount; i++)
        {
            var bounds = GetTabRect(i);
            var selected = i == SelectedIndex;
            var hover = bounds.Contains(PointToClient(Cursor.Position));
            using (var fill = new SolidBrush(selected ? Theme.Surface : hover ? Theme.Raised : Theme.Background))
                g.FillRectangle(fill, bounds);
            if (selected)
                using (var accent = new SolidBrush(Theme.Accent))
                    g.FillRectangle(accent, bounds.Left + 14, bounds.Bottom - 3, bounds.Width - 28, 3);
            TextRenderer.DrawText(g, TabPages[i].Text, selected ? Theme.Strong : Theme.Body, bounds,
                selected ? Theme.Foreground : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Invalidate(new Rectangle(0, 0, Width, ItemSize.Height + 4));
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Invalidate();
    }
}
