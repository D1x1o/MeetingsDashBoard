
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
using System.Windows.Forms;

class CustomScrollPanel : Panel
{
    private readonly Dictionary<Control, Point> originalPositions =
        new Dictionary<Control, Point>();

    private int scrollOffset = 0;
    private int contentHeight = 0;

    private bool dragging = false;
    private bool thumbHover = false;

    private int dragStartY;
    private int dragStartOffset;

    private const int ScrollWidth = 14;
    private const int ThumbMinHeight = 35;

    private readonly Color trackColor =
        ColorTranslator.FromHtml("#170E2E");

    private readonly Color thumbColor =
        ColorTranslator.FromHtml("#7C3AED");

    private readonly Color thumbHoverColor =
        ColorTranslator.FromHtml("#A855F7");

    public CustomScrollPanel()
    {
        DoubleBuffered = true;
        AutoScroll = false;
        BackColor = Theme.Bg;
        TabStop = true;

        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);

        ControlAdded += (s, e) =>
        {
            originalPositions[e.Control] = e.Control.Location;

            e.Control.MouseWheel += Child_MouseWheel;

            UpdateScroll();
        };

        ControlRemoved += (s, e) =>
        {
            originalPositions.Remove(e.Control);

            e.Control.MouseWheel -= Child_MouseWheel;

            UpdateScroll();
        };
    }

    private void Child_MouseWheel(object sender, MouseEventArgs e)
    {
        ScrollBy(-e.Delta / 3);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        ScrollBy(-e.Delta / 3);
    }

    private void ScrollBy(int amount)
    {
        SetScrollOffset(scrollOffset + amount);
    }

    private void SetScrollOffset(int value)
    {
        int maxOffset = Math.Max(0, contentHeight - Height);

        scrollOffset = Math.Max(0, Math.Min(value, maxOffset));

        foreach (var item in originalPositions)
        {
            if (!item.Key.IsDisposed)
            {
                item.Key.Location = new Point(
                    item.Value.X,
                    item.Value.Y - scrollOffset);
            }
        }

        Invalidate();
    }

    private void UpdateScroll()
    {
        contentHeight = 0;

        foreach (var item in originalPositions)
        {
            contentHeight = Math.Max(
                contentHeight,
                item.Value.Y + item.Key.Height);
        }

        SetScrollOffset(scrollOffset);
    }

    private Rectangle GetThumbRect()
    {
        int trackHeight = Height - 8;

        if (contentHeight <= Height || trackHeight <= 0)
            return Rectangle.Empty;

        int thumbHeight = Math.Max(
            ThumbMinHeight,
            trackHeight * Height / contentHeight);

        thumbHeight = Math.Min(thumbHeight, trackHeight);

        int maxOffset = contentHeight - Height;
        int maxThumbY = trackHeight - thumbHeight;

        int thumbY = 4;

        if (maxOffset > 0)
        {
            thumbY += scrollOffset * maxThumbY / maxOffset;
        }

        return new Rectangle(
            Width - ScrollWidth + 4,
            thumbY,
            6,
            thumbHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        if (contentHeight <= Height)
            return;

        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Rectangle track = new Rectangle(
            Width - ScrollWidth + 2,
            4,
            10,
            Height - 8);

        using (var brush = new SolidBrush(trackColor))
        using (var path = Theme.RoundRect(track, 5))
        {
            g.FillPath(brush, path);
        }

        Rectangle thumb = GetThumbRect();

        using (var brush = new SolidBrush(
            thumbHover || dragging ? thumbHoverColor : thumbColor))
        using (var path = Theme.RoundRect(thumb, 5))
        {
            g.FillPath(brush, path);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (e.Button != MouseButtons.Left ||
            contentHeight <= Height)
            return;

        Rectangle thumb = GetThumbRect();

        if (thumb.Contains(e.Location))
        {
            dragging = true;
            dragStartY = e.Y;
            dragStartOffset = scrollOffset;
            Capture = true;
        }
        else if (e.X >= Width - ScrollWidth)
        {
            ScrollBy(e.Y < thumb.Top ? -Height : Height);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        Rectangle thumb = GetThumbRect();

        if (dragging)
        {
            int trackHeight = Height - 8;
            int maxThumbY = trackHeight - thumb.Height;
            int maxOffset = contentHeight - Height;

            if (maxThumbY > 0)
            {
                int delta = e.Y - dragStartY;

                int offsetDelta =
                    delta * maxOffset / maxThumbY;

                SetScrollOffset(dragStartOffset + offsetDelta);
            }

            return;
        }

        bool hover = thumb.Contains(e.Location);

        if (hover != thumbHover)
        {
            thumbHover = hover;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);

        dragging = false;
        Capture = false;

        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);

        if (!dragging)
        {
            thumbHover = false;
            Invalidate();
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateScroll();
    }
}
