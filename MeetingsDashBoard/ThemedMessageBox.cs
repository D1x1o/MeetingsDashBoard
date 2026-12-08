using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// ============================================================
//  Замена MessageBox в стиле приложения.
//  Использование:
//    ThemedMessageBox.Show("Сохранено");
//    ThemedMessageBox.Show("Удалить встречу?", "Подтверждение",
//        MessageBoxButtons.YesNo, MessageBoxIcon.Question);
//  Просто замени MessageBox.Show на ThemedMessageBox.Show.
//  Использует твои Theme.* (Bg, Card, Line, TextMain, TextMuted,
//  Accent, AccentHi, Error, RoundRect) и RoundedButton.
// ============================================================
public static class ThemedMessageBox
{
    public static DialogResult Show(string text)
    
    {
        return Show(null, text, "", MessageBoxButtons.OK, MessageBoxIcon.None);
    }

    public static DialogResult Show(string text, string caption)
    {
        return Show(null, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None);
    }

    public static DialogResult Show(string text, string caption,
        MessageBoxButtons buttons, MessageBoxIcon icon)
    {
        return Show(null, text, caption, buttons, icon);
    }

    public static DialogResult Show(IWin32Window owner, string text, string caption,
        MessageBoxButtons buttons, MessageBoxIcon icon)
    {
        using (var f = new MsgForm(text, caption, buttons, icon))
            return owner == null ? f.ShowDialog() : f.ShowDialog(owner);
    }
}

// ============================================================
//  Второстепенная кнопка (тёмная, с обводкой)
// ============================================================
class SoftButton : Button
{
    public int Radius = 12;
    bool _hover, _down;

    public SoftButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        if (Width < 2 || Height < 2) return;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var rect = new Rectangle(1, 1, Width - 3, Height - 3);
        Color border = _hover || _down ? Theme.AccentHi : Theme.Line;

        using (var path = Theme.RoundRect(rect, Radius))
        using (var fill = new SolidBrush(_down ? Theme.Bg : Theme.Card))
        using (var pen = new Pen(border, 1.5f))
        using (var tb = new SolidBrush(Theme.TextMain))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
            g.DrawString(Text, Font, tb, new RectangleF(0, 0, Width, Height), sf);
        }
    }
}

// ============================================================
//  Само окно сообщения
// ============================================================
class MsgForm : Form
{
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern int SendMessage(IntPtr h, int msg, int w, int l);

    const int FormW = 460;
    const int Pad = 28;

    readonly MessageBoxIcon _icon;
    Color _iconColor;
    string _glyph;

    public MsgForm(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
    {
        _icon = icon;
        ResolveIcon();

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        ShowIcon = false;
        BackColor = Theme.Bg;
        Font = new Font("Segoe UI", 10f);
        DoubleBuffered = true;

        bool hasIcon = _glyph != null;
        int left = hasIcon ? Pad + 44 + 18 : Pad;
        int contentW = FormW - left - Pad;

        int y = 34;

        // Заголовок
        var lblCaption = new Label
        {
            Text = string.IsNullOrEmpty(caption) ? "ПЛАНЕР" : caption,
            ForeColor = Theme.TextMain,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI Semibold", 13f),
            AutoSize = false,
            Size = new Size(contentW, 28),
            Location = new Point(left, y)
        };
        Controls.Add(lblCaption);
        y += 34;

        // Текст
        var bodyFont = new Font("Segoe UI", 10f);
        int textH = TextRenderer.MeasureText(text ?? "", bodyFont,
            new Size(contentW, 0), TextFormatFlags.WordBreak).Height + 4;
        if (textH > 320) textH = 320;

        var lblText = new Label
        {
            Text = text,
            ForeColor = Theme.TextMuted,
            BackColor = Color.Transparent,
            Font = bodyFont,
            AutoSize = false,
            Size = new Size(contentW, textH),
            Location = new Point(left, y)
        };
        Controls.Add(lblText);
        y += Math.Max(textH, hasIcon ? 20 : 0) + 28;

        // Кнопки
        BuildButtons(buttons, y);

        ClientSize = new Size(FormW, y + 42 + 24);

        using (var p = Theme.RoundRect(new Rectangle(0, 0, Width, Height), 16))
            Region = new Region(p);

        // Перетаскивание за любое место
        MouseDown += Drag;
        lblCaption.MouseDown += Drag;
        lblText.MouseDown += Drag;

        // Системный звук
        Shown += (s, e) =>
        {
            switch (_icon)
            {
                case MessageBoxIcon.Error: SystemSounds.Hand.Play(); break;
                case MessageBoxIcon.Warning: SystemSounds.Exclamation.Play(); break;
                case MessageBoxIcon.Question: SystemSounds.Question.Play(); break;
                case MessageBoxIcon.Information: SystemSounds.Asterisk.Play(); break;
            }
        };
    }

    void ResolveIcon()
    {
        switch (_icon)
        {
            case MessageBoxIcon.Error:       // = Stop = Hand
                _glyph = "✕"; _iconColor = Theme.Error; break;
            case MessageBoxIcon.Warning:     // = Exclamation
                _glyph = "!"; _iconColor = ColorTranslator.FromHtml("#F59E0B"); break;
            case MessageBoxIcon.Question:
                _glyph = "?"; _iconColor = Theme.AccentHi; break;
            case MessageBoxIcon.Information: // = Asterisk
                _glyph = "i"; _iconColor = ColorTranslator.FromHtml("#6EE7B7"); break;
            default:
                _glyph = null; _iconColor = Theme.Accent; break;
        }
    }

    void BuildButtons(MessageBoxButtons mb, int y)
    {
        DialogResult[] results;
        string[] texts;

        switch (mb)
        {
            case MessageBoxButtons.OKCancel:
                results = new[] { DialogResult.OK, DialogResult.Cancel };
                texts = new[] { "OK", "Отмена" }; break;
            case MessageBoxButtons.YesNo:
                results = new[] { DialogResult.Yes, DialogResult.No };
                texts = new[] { "Да", "Нет" }; break;
            case MessageBoxButtons.YesNoCancel:
                results = new[] { DialogResult.Yes, DialogResult.No, DialogResult.Cancel };
                texts = new[] { "Да", "Нет", "Отмена" }; break;
            case MessageBoxButtons.RetryCancel:
                results = new[] { DialogResult.Retry, DialogResult.Cancel };
                texts = new[] { "Повторить", "Отмена" }; break;
            case MessageBoxButtons.AbortRetryIgnore:
                results = new[] { DialogResult.Abort, DialogResult.Retry, DialogResult.Ignore };
                texts = new[] { "Прервать", "Повторить", "Пропустить" }; break;
            default:
                results = new[] { DialogResult.OK };
                texts = new[] { "OK" }; break;
        }

        const int bw = 118, bh = 42, gap = 10;
        int x = FormW - Pad - bw; // кнопки выстраиваем справа налево

        for (int i = results.Length - 1; i >= 0; i--)
        {
            Button b;
            if (i == 0)
                b = new RoundedButton { ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 10.5f) };
            else
                b = new SoftButton { Font = new Font("Segoe UI Semibold", 10.5f) };

            b.Text = texts[i];
            b.Size = new Size(bw, bh);
            b.Location = new Point(x, y);
            b.DialogResult = results[i];
            Controls.Add(b);

            if (i == 0) AcceptButton = b;                       // Enter
            if (results[i] == DialogResult.Cancel) CancelButton = b;      // Esc
            else if (results.Length == 1) CancelButton = b;

            x -= bw + gap;
        }
    }

    void Drag(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, 0xA1, 0x2, 0);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        // Верхняя градиентная полоса
        var strip = new Rectangle(0, 0, Width, 6);
        using (var br = new LinearGradientBrush(strip,
            ColorTranslator.FromHtml("#6D28D9"), ColorTranslator.FromHtml("#A855F7"),
            LinearGradientMode.Horizontal))
            g.FillRectangle(br, strip);

        // Рамка окна
        using (var path = Theme.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 16))
        using (var pen = new Pen(Theme.Line, 1.5f))
            g.DrawPath(pen, path);

        // Значок
        if (_glyph != null)
        {
            var r = new Rectangle(Pad, 34, 44, 44);
            using (var fill = new SolidBrush(Color.FromArgb(40, _iconColor)))
            using (var pen = new Pen(_iconColor, 1.8f))
            using (var f = new Font("Segoe UI Symbol", 16f, FontStyle.Bold))
            using (var tb = new SolidBrush(_iconColor))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.FillEllipse(fill, r);
                g.DrawEllipse(pen, r);
                g.DrawString(_glyph, f, tb, r, sf);
            }
        }
    }
}