using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MeetingsDashBoard
{
    // ============================================================
    //  Общие мелочи
    // ============================================================
    static class Ui
    {
        public static readonly CultureInfo Ru = new CultureInfo("ru-RU");
        public static readonly string[] Dow = { "ПН", "ВТ", "СР", "ЧТ", "ПТ", "СБ", "ВС" };

        // Понедельник той недели, в которой лежит дата
        public static DateTime MondayOf(DateTime d)
        {
            int shift = ((int)d.DayOfWeek + 6) % 7;   // пн = 0 ... вс = 6
            return d.Date.AddDays(-shift);
        }

        // Названия ролей: номера как в БД
        public static string RoleName(int role)
        {
            switch (role)
            {
                case 0: return "Администратор";
                case 1: return "Заместитель директора";
                case 2: return "Секретарь";
                case 3: return "Директор";
                default: return "Роль " + role;
            }
        }

        public static string DurationText(int minutes)
        {
            int h = minutes / 60;
            int m = minutes % 60;
            if (h == 0) return m + " мин";
            if (m == 0) return h + " ч";
            return h + " ч " + m + " мин";
        }

        public static string Plural(int n, string one, string few, string many)
        {
            int n10 = n % 10;
            int n100 = n % 100;
            if (n10 == 1 && n100 != 11) return one;
            if (n10 >= 2 && n10 <= 4 && (n100 < 12 || n100 > 14)) return few;
            return many;
        }

        public static string Time(DateTime d)
        {
            return d.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        public static string Capitalize(string s)
        {
            return string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);
        }
        public static string FullText(RequestItem r)
        {
            if (r.IsBusy)
            {
                return "Занято\n" +
                       "Дата: " + r.Date.ToString("dd.MM.yyyy, dddd", Ru) + "\n" +
                       "Время: " + Time(r.Date) + " – " + Time(r.End) + " (" + DurationText(r.Duration) + ")";
            }

            string description = string.IsNullOrWhiteSpace(r.Description)
                ? "—"
                : Regex.Replace(r.Description.Trim(), @"\s*[\r\n]+\s*", " ");

            var sb = new StringBuilder();
            sb.Append("Название: ").Append(r.Name).Append('\n');
            sb.Append("Категория: ").Append(r.CategoryName).Append('\n');
            sb.Append("Дата: ").Append(r.Date.ToString("dd.MM.yyyy, dddd", Ru)).Append('\n');
            sb.Append("Время: ").Append(Time(r.Date)).Append(" – ").Append(Time(r.End))
              .Append(" (").Append(DurationText(r.Duration)).Append(")\n");
            sb.Append("Описание: ").Append(description).Append('\n');
            sb.Append("Статус: ").Append(r.IsApproved ? "согласована" : "на согласовании").Append('\n');
            sb.Append("Секретная: ").Append(r.IsSecret ? "да" : "нет");
            return sb.ToString();
        }
    }

    // ============================================================
    //  Тёмная всплывающая подсказка: строки «Название: значение» столбиком
    // ============================================================
    class DarkTip : ToolTip
    {
        static readonly Font LabelFont = new Font("Segoe UI Semibold", 9.5f);
        static readonly Font ValueFont = new Font("Segoe UI", 9.5f);
        const TextFormatFlags Flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.Left | TextFormatFlags.Top;
        const int MaxWidth = 380;
        const int Pad = 12;
        const int Gap = 4;
        const int LabelGap = 8;

        class Row
        {
            public string Label;
            public string Value;
            public int Height;
        }

        string pending;    // текст для подсказки, показанной вручную через ShowAt

        public DarkTip()
        {
            OwnerDraw = true;
            InitialDelay = 250;
            ReshowDelay = 100;
            AutoPopDelay = 30000;

            Popup += (s, e) =>
            {
                string text = pending ?? GetToolTip(e.AssociatedControl);
                pending = null;
                e.ToolTipSize = Measure(text);
            };
            Draw += (s, e) => DrawAll(e.Graphics, e.Bounds, e.ToolTipText);
        }

        // Показать подсказку с нужным текстом в точке p элемента c
        public void ShowAt(string text, Control c, Point p)
        {
            pending = text;
            Show(text, c, p.X, p.Y);
        }

        static List<Row> BuildRows(string text, out int labelW, out int valueW)
        {
            var rows = new List<Row>();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0) continue;
                int i = line.IndexOf(": ", StringComparison.Ordinal);
                rows.Add(i < 0
                    ? new Row { Label = "", Value = line }
                    : new Row { Label = line.Substring(0, i + 1), Value = line.Substring(i + 2) });
            }

            labelW = 0;
            foreach (Row r in rows)
                labelW = Math.Max(labelW, TextRenderer.MeasureText(r.Label, LabelFont, new Size(1000, 0), Flags).Width);

            int avail = Math.Max(120, MaxWidth - labelW - LabelGap);
            valueW = 0;
            foreach (Row r in rows)
            {
                Size v = TextRenderer.MeasureText(r.Value, ValueFont, new Size(avail, 0), Flags | TextFormatFlags.WordBreak);
                Size l = TextRenderer.MeasureText(r.Label.Length == 0 ? "A" : r.Label, LabelFont, new Size(1000, 0), Flags);
                r.Height = Math.Max(v.Height, l.Height);
                valueW = Math.Max(valueW, v.Width);
            }
            return rows;
        }

        static Size Measure(string text)
        {
            int labelW, valueW;
            List<Row> rows = BuildRows(text, out labelW, out valueW);
            int h = rows.Sum(r => r.Height) + Gap * Math.Max(0, rows.Count - 1);
            return new Size(Pad * 2 + labelW + LabelGap + valueW, Pad * 2 + h);
        }

        static void DrawAll(Graphics g, Rectangle b, string text)
        {
            using (var bg = new SolidBrush(ColorTranslator.FromHtml("#2A1B55")))
                g.FillRectangle(bg, b);
            using (var pen = new Pen(Theme.AccentHi))
                g.DrawRectangle(pen, b.X, b.Y, b.Width - 1, b.Height - 1);

            int labelW, valueW;
            List<Row> rows = BuildRows(text, out labelW, out valueW);
            int avail = Math.Max(120, MaxWidth - labelW - LabelGap);

            int y = b.Y + Pad;
            foreach (Row r in rows)
            {
                TextRenderer.DrawText(g, r.Label, LabelFont,
                    new Rectangle(b.X + Pad, y, labelW, r.Height), Theme.TextMuted, Flags);
                TextRenderer.DrawText(g, r.Value, ValueFont,
                    new Rectangle(b.X + Pad + labelW + LabelGap, y, avail, r.Height), Theme.TextMain,
                    Flags | TextFormatFlags.WordBreak);
                y += r.Height + Gap;
            }
        }
    }

    // ============================================================
    //  Карточка заявки в левом столбце (рисуем сами, чтобы подсказка была на всю карточку)
    // ============================================================
    class RequestCard : Control
    {
        static readonly Font TitleFont = new Font("Segoe UI Semibold", 10.5f);
        static readonly Font LineFont = new Font("Segoe UI", 9.5f);
        const TextFormatFlags Flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
                                      TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;

        public readonly RequestItem Item;
        bool hover;

        public RequestCard(RequestItem item)
        {
            Item = item;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Cursor = Cursors.Hand;
            Height = 88;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            bool past = Item.Date.Date < DateTime.Today;    // прошедшие темнее
            Color fill = hover ? ColorTranslator.FromHtml("#2A1B55")
                               : (past ? ColorTranslator.FromHtml("#170E2E") : Theme.Card);
            Color main = past ? Theme.TextMuted : Theme.TextMain;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Theme.RoundRect(rect, 12))
            using (var br = new SolidBrush(fill))
            using (var pen = new Pen(hover ? Theme.AccentHi : Theme.Line, 1.2f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            // полоска статуса: согласована / на согласовании
            Color status = Item.IsApproved ? ColorTranslator.FromHtml("#34D399") : ColorTranslator.FromHtml("#F59E0B");
            using (var br = new SolidBrush(status))
                g.FillRectangle(br, 11, 16, 4, Height - 32);

            int x = 26;
            int w = Width - x - 14;

            TextRenderer.DrawText(g, Item.Name, TitleFont, new Rectangle(x, 10, w, 22), main, Flags);

            string when = Item.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) + "  ·  " +
                          Ui.Time(Item.Date) + "  ·  " + Ui.DurationText(Item.Duration);
            TextRenderer.DrawText(g, when, LineFont, new Rectangle(x, 35, w, 20),
                past ? Theme.TextMuted : ColorTranslator.FromHtml("#D8CCFF"), Flags);

            string category = Item.CategoryName + (Item.IsSecret ? "  ·  секретная" : "");
            TextRenderer.DrawText(g, category, LineFont, new Rectangle(x, 58, w, 20),
                past ? Theme.TextMuted : Theme.AccentHi, Flags);
        }
    }

    // ============================================================
    //  Плитки дней недели: ПН–ПТ нажимаются, СБ и ВС просто для вида
    // ============================================================
    class WeekStrip : Control
    {
        static readonly Font DowFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        static readonly Font NumFont = new Font("Segoe UI Semibold", 24f);
        static readonly Font SmallFont = new Font("Segoe UI", 9f);
        const TextFormatFlags Flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
                                      TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        const int Gap = 12;
        const int SmallW = 76;

        public event EventHandler SelectedChanged;

        DateTime weekStart = Ui.MondayOf(DateTime.Today);
        DateTime selected = DateTime.Today;
        int hot = -1;

        // Количество заявок по датам (для подписи на плитке)
        public Dictionary<DateTime, int> Counts = new Dictionary<DateTime, int>();

        public DateTime WeekStart
        {
            get { return weekStart; }
            set { weekStart = value.Date; Invalidate(); }
        }

        public DateTime Selected
        {
            get { return selected; }
            set { selected = value.Date; Invalidate(); }
        }

        public WeekStrip()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        Rectangle Tile(int i)
        {
            int bigW = (Width - 5 * Gap - SmallW) / 5;
            if (i < 5)
                return new Rectangle(i * (bigW + Gap), 0, bigW, Height);

            int smallH = (Height - Gap) / 2;
            return new Rectangle(5 * (bigW + Gap), (i - 5) * (smallH + Gap), SmallW, smallH);
        }

        int HitTest(Point p)
        {
            for (int i = 0; i < 7; i++)
                if (Tile(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitTest(e.Location);
            int h = (idx >= 0 && idx < 5) ? idx : -1;      // выходные не нажимаются
            Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
            if (h != hot) { hot = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hot != -1) { hot = -1; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int idx = HitTest(e.Location);
            if (e.Button != MouseButtons.Left || idx < 0 || idx >= 5) return;

            selected = weekStart.AddDays(idx);
            Invalidate();
            if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < 7; i++) DrawTile(e.Graphics, i);
        }

        void DrawTile(Graphics g, int i)
        {
            DateTime d = weekStart.AddDays(i);
            bool isToday = d == DateTime.Today;
            bool isPast = d < DateTime.Today;
            bool weekend = i >= 5;
            bool isSelected = !weekend && d == selected;
            bool isHot = !weekend && i == hot;

            Rectangle r = Tile(i);
            r.Width -= 1;
            r.Height -= 1;
            if (r.Width < 4 || r.Height < 4) return;

            Color border, main, sub;
            Brush fill;

            if (isToday)         // сегодня: яркий
            {
                fill = new LinearGradientBrush(r,
                    isHot ? Theme.AccentHi : Theme.Accent,
                    isHot ? ColorTranslator.FromHtml("#C084FC") : ColorTranslator.FromHtml("#A855F7"),
                    LinearGradientMode.ForwardDiagonal);
                border = Color.Transparent;
                main = Color.White;
                sub = ColorTranslator.FromHtml("#EBDDFF");
            }
            else if (isPast)     // прошедшие: темнее
            {
                fill = new SolidBrush(isHot ? ColorTranslator.FromHtml("#1A1235") : ColorTranslator.FromHtml("#100A20"));
                border = ColorTranslator.FromHtml("#251A45");
                main = ColorTranslator.FromHtml("#8B7FB0");
                sub = ColorTranslator.FromHtml("#6A5E8F");
            }
            else                 // будущие: обычный цвет
            {
                fill = new SolidBrush(isHot ? ColorTranslator.FromHtml("#2A1B55") : Theme.Card);
                border = Theme.Line;
                main = Theme.TextMain;
                sub = Theme.TextMuted;
            }

            using (fill)
            using (var path = Theme.RoundRect(r, weekend ? 10 : 14))
            {
                g.FillPath(fill, path);

                if (isSelected)
                {
                    using (var pen = new Pen(isToday ? Color.White : Theme.AccentHi, 2.5f))
                        g.DrawPath(pen, path);
                }
                else if (border != Color.Transparent)
                {
                    using (var pen = new Pen(border, 1.2f))
                        g.DrawPath(pen, path);
                }
            }

            if (weekend)
            {
                // маленькая плитка: «СБ  20», только для вида
                TextRenderer.DrawText(g, Ui.Dow[i] + "  " + d.Day, DowFont, r, sub,
                    TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            string month = d.ToString("MMM", Ui.Ru).TrimEnd('.');
            TextRenderer.DrawText(g, Ui.Dow[i] + "  ·  " + month, DowFont,
                new Rectangle(r.X + 14, r.Y + 10, r.Width - 20, 18), sub, Flags);
            TextRenderer.DrawText(g, d.Day.ToString(), NumFont,
                new Rectangle(r.X + 14, r.Y + 30, r.Width - 20, 40), main, Flags);

            int n;
            if (Counts != null && Counts.TryGetValue(d.Date, out n) && n > 0)
            {
                TextRenderer.DrawText(g, n + " " + Ui.Plural(n, "заявка", "заявки", "заявок"), SmallFont,
                    new Rectangle(r.X + 14, r.Bottom - 28, r.Width - 20, 18),
                    isToday ? Color.White : Theme.AccentHi, Flags);
            }
        }
    }

    // ============================================================
    //  Развёртка дня: сетка с 08:00 до 17:00, поверх неё прямоугольники мероприятий
    // ============================================================
    class DayTimeline : Control
    {
        const int FirstHour = 8;
        const int LastHour = 17;

        static readonly Font TitleFont = new Font("Segoe UI Semibold", 13f);
        static readonly Font SubFont = new Font("Segoe UI", 9.5f);
        static readonly Font HourFont = new Font("Segoe UI", 9f);
        static readonly Font EventTitleFont = new Font("Segoe UI Semibold", 10.5f);
        static readonly Font EventTextFont = new Font("Segoe UI", 9.5f);
        const TextFormatFlags LineFlags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
                                          TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;

        class Placed
        {
            public RequestItem Item;
            public int Col;
            public Rectangle Rect;
        }

        readonly DarkTip tip;
        DateTime day = DateTime.Today;
        List<RequestItem> items = new List<RequestItem>();
        readonly List<Placed> placed = new List<Placed>();
        Placed hot;

        public DayTimeline(DarkTip tip)
        {
            this.tip = tip;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        // Показать расписание выбранного дня
        public void SetDay(DateTime d, IEnumerable<RequestItem> dayItems)
        {
            day = d.Date;
            items = dayItems.OrderBy(i => i.Date).ThenByDescending(i => i.End).ToList();
            hot = null;
            tip.Hide(this);
            Relayout();
            Invalidate();
        }

        Rectangle Grid()
        {
            return new Rectangle(24, 66, Width - 24 - 86, Height - 66 - 30);
        }

        int YOf(DateTime t, Rectangle grid)
        {
            DateTime from = day.AddHours(FirstHour);
            DateTime to = day.AddHours(LastHour);
            if (t < from) t = from;
            if (t > to) t = to;
            return grid.Top + (int)((t - from).TotalHours / (LastHour - FirstHour) * grid.Height);
        }

        // Раскладываем прямоугольники; пересекающиеся мероприятия встают рядом друг с другом
        void Relayout()
        {
            placed.Clear();
            Rectangle grid = Grid();
            if (grid.Width < 60 || grid.Height < 60) return;

            var group = new List<Placed>();
            DateTime groupEnd = DateTime.MinValue;

            foreach (RequestItem it in items)
            {
                if (group.Count > 0 && it.Date >= groupEnd)
                {
                    Commit(group, grid);
                    group = new List<Placed>();
                    groupEnd = DateTime.MinValue;
                }

                int col = 0;
                while (group.Any(p => p.Col == col && p.Item.End > it.Date)) col++;

                group.Add(new Placed { Item = it, Col = col });
                if (it.End > groupEnd) groupEnd = it.End;
            }
            Commit(group, grid);
        }

        void Commit(List<Placed> group, Rectangle grid)
        {
            if (group.Count == 0) return;

            int cols = group.Max(p => p.Col) + 1;
            int colW = grid.Width / cols;

            foreach (Placed p in group)
            {
                int y1 = YOf(p.Item.Date, grid);
                int y2 = YOf(p.Item.End, grid);
                int h = Math.Max(28, y2 - y1 - 3);
                if (y1 + h > grid.Bottom) y1 = grid.Bottom - h;

                p.Rect = new Rectangle(grid.X + p.Col * colW + 2, y1 + 1, colW - 6, h);
                placed.Add(p);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Relayout();
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            Placed under = null;
            for (int i = placed.Count - 1; i >= 0; i--)
                if (placed[i].Rect.Contains(e.Location)) { under = placed[i]; break; }

            if (under == hot) return;

            hot = under;
            Invalidate();
            if (hot == null) tip.Hide(this);
            else tip.ShowAt(Ui.FullText(hot.Item), this, new Point(e.X + 16, e.Y + 20));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hot != null) { hot = null; Invalidate(); }
            tip.Hide(this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // карточка-подложка
            using (var path = Theme.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 16))
            using (var fill = new SolidBrush(Theme.Card))
            using (var pen = new Pen(Theme.Line, 1.2f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            // заголовок дня
            string title = Ui.Capitalize(day.ToString("dddd, d MMMM", Ui.Ru));
            TextRenderer.DrawText(g, title, TitleFont, new Rectangle(24, 14, Width - 48, 26),
                Theme.TextMain, LineFlags);

            string sub = items.Count == 0
                ? "Заявок на этот день нет"
                : items.Count + " " + Ui.Plural(items.Count, "заявка", "заявки", "заявок");
            if (day == DateTime.Today) sub += "  ·  сегодня";
            TextRenderer.DrawText(g, sub, SubFont, new Rectangle(24, 40, Width - 48, 18),
                Theme.TextMuted, LineFlags);

            // сетка по часам
            Rectangle grid = Grid();
            if (grid.Width < 60 || grid.Height < 60) return;

            using (var line = new Pen(Theme.Line, 1f))
            {
                for (int h = FirstHour; h <= LastHour; h++)
                {
                    int y = grid.Top + (h - FirstHour) * grid.Height / (LastHour - FirstHour);
                    g.DrawLine(line, grid.Left, y, grid.Right, y);
                    TextRenderer.DrawText(g, h + ":00", HourFont, new Rectangle(grid.Right + 10, y - 9, 70, 18),
                        Theme.TextMuted, LineFlags);
                }
            }

            // мероприятия
            foreach (Placed p in placed) DrawEvent(g, p);
        }

        void DrawEvent(Graphics g, Placed p)
        {
            RequestItem it = p.Item;
            Rectangle r = p.Rect;
            if (r.Width < 20 || r.Height < 10) return;

            int radius = Math.Min(14, Math.Max(4, r.Height / 2 - 2));
            bool isHot = p == hot;

            using (var path = Theme.RoundRect(r, radius))
            {
                if (it.IsBusy)
                {
                    // чужая секретная: серая плитка «Занято»
                    using (var br = new LinearGradientBrush(r, ColorTranslator.FromHtml("#4A4566"), ColorTranslator.FromHtml("#332F4D"), LinearGradientMode.Vertical))
                        g.FillPath(br, path);
                    using (var pen = new Pen(isHot ? Color.White : ColorTranslator.FromHtml("#5E5880"), 1.4f))
                        g.DrawPath(pen, path);
                }
                else if (!it.IsMine)
                {
                    // чужая согласованная: синеватая плитка, чтобы отличать от своих
                    using (var br = new LinearGradientBrush(r, ColorTranslator.FromHtml("#3B5BA9"), ColorTranslator.FromHtml("#2A3F78"), LinearGradientMode.Vertical))
                        g.FillPath(br, path);
                    if (isHot)
                        using (var pen = new Pen(Color.White, 1.6f)) g.DrawPath(pen, path);
                }
                else if (it.IsApproved)
                {
                    using (var br = new LinearGradientBrush(r, Theme.Accent, ColorTranslator.FromHtml("#5B21B6"), LinearGradientMode.Vertical))
                        g.FillPath(br, path);
                    if (isHot)
                        using (var pen = new Pen(Color.White, 1.6f)) g.DrawPath(pen, path);
                }
                else
                {
                    // на согласовании: полупрозрачная заливка и пунктирная рамка
                    using (var br = new SolidBrush(Color.FromArgb(70, Theme.Accent)))
                        g.FillPath(br, path);
                    using (var pen = new Pen(isHot ? Color.White : Theme.AccentHi, 1.6f))
                    {
                        pen.DashStyle = DashStyle.Dash;
                        g.DrawPath(pen, path);
                    }
                }

                // текст не должен вылезать за прямоугольник
                g.SetClip(new Rectangle(r.X + 12, r.Y + 3, r.Width - 24, r.Height - 6));

                int x = r.X + 14;
                int w = r.Width - 28;
                string time = Ui.Time(it.Date) + " – " + Ui.Time(it.End);

                if (r.Height < 52)
                {
                    // тонкое мероприятие: всё в одну строку
                    TextRenderer.DrawText(g, it.Name + "   " + time, EventTitleFont,
                        new Rectangle(x, r.Y, w, r.Height), Color.White, LineFlags);
                }
                else
                {
                    TextRenderer.DrawText(g, it.Name, EventTitleFont,
                        new Rectangle(x, r.Y + 8, w, 20), Color.White, LineFlags);
                    string second = it.IsBusy ? time : time + "  ·  " + it.CategoryName;
                    TextRenderer.DrawText(g, second, EventTextFont,
                        new Rectangle(x, r.Y + 28, w, 18), ColorTranslator.FromHtml("#E4D9FF"), LineFlags);

                    if (!it.IsBusy && !string.IsNullOrWhiteSpace(it.Description) && r.Height >= 78)
                    {
                        TextRenderer.DrawText(g, it.Description.Trim(), EventTextFont,
                            new Rectangle(x, r.Y + 52, w, r.Height - 58), ColorTranslator.FromHtml("#E4D9FF"),
                            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.Left |
                            TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
                    }
                }
                g.ResetClip();
            }
        }
    }

    // ============================================================
    //  Главная форма пользователя (планёр)
    // ============================================================
    public class PlannerForm : Form
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        readonly ApiService api = new ApiService();
        readonly LoginResponse session;
        readonly UserInfo me;
        readonly DarkTip tip = new DarkTip();

        CustomScrollPanel leftList;
        Label lblCount;
        Label lblEmpty;
        WeekStrip week;
        DayTimeline timeline;
        RoundedButton btnPrev, btnNext, btnNew;

        List<RequestItem> all = new List<RequestItem>();

        public PlannerForm(LoginResponse session)
        {
            string startUpPath = Application.StartupPath;
            string icoPath = GetIpAddress.GetIcoPath();
            string fullPath = startUpPath + icoPath;
            this.Icon = new Icon(fullPath);
            this.session = session;
            me = session.User;
            api.SetToken(session.Token);

            Text = "Планер";
            ClientSize = new Size(1280, 760);
            MinimumSize = new Size(1100, 680);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 10f);

            BuildHeader();
            BuildLeft();
            BuildRight();

            // стартовый день: сегодня, а в выходные следующий понедельник
            DateTime start = DateTime.Today;
            if (start.DayOfWeek == DayOfWeek.Saturday || start.DayOfWeek == DayOfWeek.Sunday)
                start = Ui.MondayOf(start).AddDays(7);
            week.WeekStart = Ui.MondayOf(start);
            week.Selected = start;
            UpdateDay();

            Shown += async (s, e) => await LoadRequestsAsync();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1;
            DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int));   // тёмный заголовок окна
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tip.Dispose();
            base.Dispose(disposing);
        }

        // ---------- Шапка: ФИО и роль ----------
        void BuildHeader()
        {
            var anchorTop = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            var header = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(ClientSize.Width, 76),
                BackColor = Theme.Card,
                Anchor = anchorTop
            };
            Controls.Add(header);

            Controls.Add(new Panel
            {
                Location = new Point(0, 76),
                Size = new Size(ClientSize.Width, 1),
                BackColor = Theme.Line,
                Anchor = anchorTop
            });

            string fullName = string.Join(" ", new[] { me.middleName, me.firstName, me.lastName }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            string initials = Initial(me.firstName) + Initial(me.lastName);
            int roleNum;
            int.TryParse(me.role, out roleNum);

            var avatar = new Panel { Location = new Point(28, 16), Size = new Size(44, 44), BackColor = Theme.Card };
            avatar.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                var r = new Rectangle(0, 0, avatar.Width - 1, avatar.Height - 1);
                using (var br = new LinearGradientBrush(r, Theme.Accent, ColorTranslator.FromHtml("#A855F7"), 45f))
                    g.FillEllipse(br, r);
                using (var f = new Font("Segoe UI Semibold", 12f))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(initials, f, Brushes.White, r, sf);
            };
            header.Controls.Add(avatar);

            header.Controls.Add(new Label
            {
                Text = fullName,
                ForeColor = Theme.TextMain,
                Font = new Font("Segoe UI Semibold", 13f),
                AutoSize = true,
                Location = new Point(86, 11)
            });

            header.Controls.Add(new Label
            {
                Text = Ui.RoleName(roleNum),
                ForeColor = ColorTranslator.FromHtml("#D8CCFF"),
                BackColor = ColorTranslator.FromHtml("#34236B"),
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Padding = new Padding(8, 2, 8, 2),
                Location = new Point(86, 43)
            });

            // Кнопка создания заявки
            btnNew = new RoundedButton
            {
                Text = "+  Новая заявка",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 10.5f),
                Size = new Size(176, 42),
                Location = new Point(ClientSize.Width - 28 - 176, 17),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnNew.Click += BtnNew_Click;
            header.Controls.Add(btnNew);
        }

        // ---------- Левый столбец: заявки пользователя ----------
        void BuildLeft()
        {
            Controls.Add(Caption("МОИ ЗАЯВКИ", 28, 100));

            lblCount = new Label
            {
                ForeColor = Theme.TextMuted,
                Font = new Font("Segoe UI", 9f),
                AutoSize = false,
                Size = new Size(160, 18),
                Location = new Point(244, 99),
                TextAlign = ContentAlignment.MiddleRight
            };
            Controls.Add(lblCount);

            leftList = new CustomScrollPanel
            {
                Location = new Point(28, 126),
                Size = new Size(376, ClientSize.Height - 126 - 28),
                BackColor = Theme.Bg,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left
            };
            leftList.MouseEnter += (s, e) => leftList.Focus();   // чтобы работало колесо мыши
            Controls.Add(leftList);

            lblEmpty = new Label
            {
                Text = "Заявок пока нет.\r\nНажмите «Новая заявка».",
                ForeColor = Theme.TextMuted,
                AutoSize = false,
                Size = new Size(352, 54),
                Location = new Point(0, 8),
                Visible = false
            };
            leftList.Controls.Add(lblEmpty);

            Controls.Add(new Panel
            {
                Location = new Point(420, 100),
                Size = new Size(1, ClientSize.Height - 100 - 28),
                BackColor = Theme.Line,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left
            });
        }

        // ---------- Правая часть: дни недели и развёртка дня ----------
        void BuildRight()
        {
            const int X = 444;
            int rightW = ClientSize.Width - X - 28;

            week = new WeekStrip
            {
                Location = new Point(X, 100),
                Size = new Size(rightW - 166, 110),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            week.SelectedChanged += (s, e) => UpdateDay();
            Controls.Add(week);

            btnNext = new RoundedButton
            {
                Text = "След. неделя  ›",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 10f),
                Size = new Size(150, 47),
                Location = new Point(ClientSize.Width - 28 - 150, 100),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnNext.Click += (s, e) => ShiftWeek(1);
            Controls.Add(btnNext);

            btnPrev = new RoundedButton
            {
                Text = "‹  Пред. неделя",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 10f),
                Size = new Size(150, 47),
                Location = new Point(ClientSize.Width - 28 - 150, 163),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnPrev.Click += (s, e) => ShiftWeek(-1);
            Controls.Add(btnPrev);

            timeline = new DayTimeline(tip)
            {
                Location = new Point(X, 230),
                Size = new Size(rightW, ClientSize.Height - 230 - 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            Controls.Add(timeline);
        }

        // ---------- Действия ----------
        // Переключение недели: выбранный день сдвигается на ту же позицию
        void ShiftWeek(int direction)
        {
            week.WeekStart = week.WeekStart.AddDays(7 * direction);
            week.Selected = week.Selected.AddDays(7 * direction);
            UpdateDay();
        }

        // Перейти на дату (по клику на карточку заявки)
        void SelectDate(DateTime d)
        {
            week.WeekStart = Ui.MondayOf(d);
            week.Selected = d;
            UpdateDay();
        }

        // Заполнить развёртку расписанием выбранного дня
        void UpdateDay()
        {
            timeline.SetDay(week.Selected, all.Where(r => r.Date.Date == week.Selected));
        }

        async void BtnNew_Click(object sender, EventArgs e)
        {
            using (var f = new RequestForm(session))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                    await LoadRequestsAsync();
            }
        }

        // ---------- Загрузка заявок пользователя ----------
        async Task LoadRequestsAsync()
        {
            List<RequestItem> loaded;
            try
            {
                loaded = await api.GetVisibleRequestsAsync();
            }
            catch (Exception ex)
            {
                ThemedMessageBox.Show(ApiService.ErrorText(ex), "Не удалось загрузить заявки",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            all = loaded ?? new List<RequestItem>();
            RebuildCards();
            week.Counts = all.GroupBy(r => r.Date.Date).ToDictionary(g => g.Key, g => g.Count());
            week.Invalidate();
            UpdateDay();
        }

        // Карточки слева: сначала предстоящие (ближайшие сверху), потом прошедшие
        void RebuildCards()
        {
            leftList.SuspendLayout();

            tip.RemoveAll();
            foreach (RequestCard old in leftList.Controls.OfType<RequestCard>().ToList())
            {
                leftList.Controls.Remove(old);
                old.Dispose();
            }

            DateTime today = DateTime.Today;
            List<RequestItem> mine = all.Where(r => r.IsMine).ToList();   // слева только свои заявки
            List<RequestItem> ordered = mine.Where(r => r.Date.Date >= today).OrderBy(r => r.Date)
                .Concat(mine.Where(r => r.Date.Date < today).OrderByDescending(r => r.Date))
                .ToList();

            int y = 0;
            foreach (RequestItem r in ordered)
            {
                var card = new RequestCard(r) { Location = new Point(0, y), Width = 352 };
                RequestItem item = r;
                card.Click += (s, e) => SelectDate(item.Date.Date);
                card.MouseEnter += (s, e) => leftList.Focus();
                tip.SetToolTip(card, Ui.FullText(r));
                leftList.Controls.Add(card);
                y += card.Height + 10;
            }

            lblEmpty.Visible = ordered.Count == 0;
            lblCount.Text = ordered.Count == 0
                ? ""
                : ordered.Count + " " + Ui.Plural(ordered.Count, "заявка", "заявки", "заявок");

            leftList.ResumeLayout();
        }

        static Label Caption(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                ForeColor = Theme.TextMuted,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(x, y)
            };
        }

        static string Initial(string s)
        {
            return string.IsNullOrWhiteSpace(s) ? "" : s.Trim().Substring(0, 1).ToUpper();
        }
    }
}