using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MeetingsDashBoard
{
    // ============================================================
    //  Скруглённая рамка вокруг любого поля (список, дата, время).
    //  Внутри лежит обычный элемент (Child), рамка подсвечивается при фокусе.
    // ============================================================
    class RoundedField : Panel
    {
        protected readonly Control Child;
        protected int RightReserve;          // место справа под значок
        bool _focused;

        public RoundedField(Control child)
        {
            Child = child;
            DoubleBuffered = true;
            BackColor = Theme.Bg;            // цвет фона за скруглениями
            Controls.Add(child);

            child.Enter += (s, e) => SetFocused(true);
            child.Leave += (s, e) => SetFocused(false);

            Height = 46;
        }

        protected void SetFocused(bool value)
        {
            _focused = value;
            Invalidate();
        }

        protected void LayoutChild()
        {
            if (Child == null) return;
            Child.Left = 12;
            Child.Width = Width - 24 - RightReserve;
            Child.Top = (Height - Child.Height) / 2;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChild();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var path = Theme.RoundRect(new Rectangle(1, 1, Width - 3, Height - 3), 10))
            using (var fill = new SolidBrush(Theme.Card))
            using (var pen = new Pen(_focused ? Theme.AccentHi : Theme.Line, 1.5f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
        }
    }

    // ============================================================
    //  Выпадающий список. Элементы рисуем сами, чтобы цвета были как в приложении
    // ============================================================
    class RoundedCombo : RoundedField
    {
        public ComboBox Combo { get; private set; }

        public RoundedCombo() : base(MakeCombo())
        {
            Combo = (ComboBox)Child;
            LayoutChild();
        }

        static ComboBox MakeCombo()
        {
            var cb = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,   // выбирать можно только из списка
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Card,
                ForeColor = Theme.TextMain,
                Font = new Font("Segoe UI", 11f),
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 26
            };

            cb.DrawItem += (s, e) =>
            {
                if (e.Index < 0)
                {
                    using (var empty = new SolidBrush(Theme.Card))
                        e.Graphics.FillRectangle(empty, e.Bounds);
                    return;
                }

                // подсвечиваем пункт под мышкой только в раскрытом списке, не в самом поле
                bool hot = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;

                using (var bg = new SolidBrush(hot ? Theme.Accent : Theme.Card))
                    e.Graphics.FillRectangle(bg, e.Bounds);

                string text = cb.GetItemText(cb.Items[e.Index]);
                var rect = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 4, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, text, cb.Font, rect,
                    hot ? Color.White : Theme.TextMain,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            };
            return cb;
        }
    }

    // ============================================================
    //  Поле даты: по клику раскрывается календарь. Выходные выбрать нельзя
    // ============================================================
    class DateBox : RoundedField
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        static readonly CultureInfo Ru = new CultureInfo("ru-RU");

        readonly TextBox text;
        readonly Label icon;
        ToolStripDropDown drop;
        ToolStripLabel hint;
        MonthCalendar cal;
        DateTime _value = DateTime.Today;

        public DateBox() : base(MakeText())
        {
            text = (TextBox)Child;
            RightReserve = 30;

            icon = new Label
            {
                Text = "▾",
                ForeColor = Theme.TextMuted,
                BackColor = Theme.Card,
                Font = new Font("Segoe UI", 11f),
                AutoSize = false,
                Size = new Size(28, 28),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand
            };
            Controls.Add(icon);

            text.Click += (s, e) => ShowCalendar();
            icon.Click += (s, e) => ShowCalendar();
            Click += (s, e) => ShowCalendar();

            Value = DateTime.Today;
            LayoutChild();
        }

        static TextBox MakeText()
        {
            return new TextBox
            {
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Card,
                ForeColor = Theme.TextMain,
                Font = new Font("Segoe UI", 11f),
                Cursor = Cursors.Hand
            };
        }

        // Выбранная дата
        public DateTime Value
        {
            get { return _value; }
            set
            {
                _value = value.Date;
                if (text != null)
                    text.Text = _value.ToString("dd.MM.yyyy · ddd", Ru);   // например: 15.12.2026 · вт
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (icon == null) return;
            icon.Location = new Point(Width - icon.Width - 8, (Height - icon.Height) / 2);
        }

        void BuildDrop()
        {
            cal = new MonthCalendar
            {
                MaxSelectionCount = 1,
                FirstDayOfWeek = Day.Monday,
                ShowToday = false,
                ShowTodayCircle = true,
                BackColor = Theme.Card,
                ForeColor = Theme.TextMain,
                TitleBackColor = Theme.Accent,
                TitleForeColor = Color.White,
                TrailingForeColor = Theme.TextMuted
            };

            // отключаем системную тему у календаря, иначе он игнорирует наши цвета
            cal.HandleCreated += (s, e) =>
            {
                try { SetWindowTheme(cal.Handle, "", ""); }
                catch { }
            };
            cal.DateSelected += Cal_DateSelected;

            hint = new ToolStripLabel("Выходные выбрать нельзя")
            {
                ForeColor = Theme.TextMuted,
                BackColor = Theme.Card,
                Font = new Font("Segoe UI", 9f),
                Margin = new Padding(8, 4, 8, 6)
            };

            drop = new ToolStripDropDown { Padding = Padding.Empty, BackColor = Theme.Card };
            drop.Items.Add(new ToolStripControlHost(cal) { Margin = Padding.Empty, Padding = Padding.Empty });
            drop.Items.Add(hint);
            drop.Closed += (s, e) => SetFocused(false);
        }

        void ShowCalendar()
        {
            if (drop == null) BuildDrop();

            hint.ForeColor = Theme.TextMuted;
            cal.SetDate(_value);
            SetFocused(true);
            drop.Show(this, new Point(0, Height + 4));
        }

        void Cal_DateSelected(object sender, DateRangeEventArgs e)
        {
            DateTime d = e.Start.Date;

            if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday)
            {
                cal.SetDate(_value);                 // возвращаем прежнюю дату, календарь остаётся открытым
                hint.ForeColor = Theme.Error;        // подсказка краснеет
                return;
            }

            Value = d;
            drop.Close();
        }
    }

    // ============================================================
    //  Поле времени с маской ЧЧ:ММ. Только цифры, только с 08:00 до 17:00
    // ============================================================
    class TimeBox : RoundedField
    {
        readonly TextBox text;
        string digits = "";                      // введённые цифры, до 4 штук
        public event Action ValueChanged;

        public TimeBox() : base(MakeText())
        {
            text = (TextBox)Child;

            text.KeyPress += Text_KeyPress;
            text.KeyDown += Text_KeyDown;
            text.Enter += (s, e) => MoveCaretToEnd();
            text.MouseUp += (s, e) => MoveCaretToEnd();
            text.TextChanged += (s, e) =>
            {
                if (text.Text != Display()) Render();   // если текст изменили в обход (например, перетаскиванием), возвращаем
            };

            Render();
            LayoutChild();
        }

        static TextBox MakeText()
        {
            return new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Card,
                ForeColor = Theme.TextMain,
                Font = new Font("Consolas", 13f, FontStyle.Bold),
                ShortcutsEnabled = false,                 // без вставки из буфера
                ContextMenuStrip = new ContextMenuStrip() // без контекстного меню
            };
        }

        // Время введено полностью (4 цифры)
        public bool IsComplete { get { return digits.Length == 4; } }

        // Введённое время (использовать, когда IsComplete = true)
        public TimeSpan Value
        {
            get
            {
                return new TimeSpan(int.Parse(digits.Substring(0, 2)), int.Parse(digits.Substring(2, 2)), 0);
            }
        }

        public void SetTime(int hour, int minute)
        {
            digits = hour.ToString("00") + minute.ToString("00");
            Render();
            ValueChanged?.Invoke();
        }

        string Display()
        {
            string d = digits.PadRight(4, '_');
            return d.Substring(0, 2) + ":" + d.Substring(2);     // например: 09:3_
        }

        void Render()
        {
            text.Text = Display();
            MoveCaretToEnd();
        }

        void MoveCaretToEnd()
        {
            text.SelectionStart = text.TextLength;
            text.SelectionLength = 0;
        }

        // Допустимо ли такое начало времени: часы 08–17, минуты 00–59, а в 17 часов только 17:00
        static bool PrefixOk(string d)
        {
            if (d.Length >= 1 && d[0] > '1') return false;               // первая цифра часов: 0 или 1

            if (d.Length >= 2)
            {
                int h = (d[0] - '0') * 10 + (d[1] - '0');
                if (h < 8 || h > 17) return false;                       // часы только с 8 до 17
            }

            if (d.Length >= 3 && d[2] > '5') return false;               // первая цифра минут: 0–5

            if (d.Length >= 3 && d.Substring(0, 2) == "17" && d[2] != '0') return false;   // после 17:00 нельзя
            if (d.Length >= 4 && d.Substring(0, 2) == "17" && d[3] != '0') return false;

            return true;
        }

        void Text_KeyPress(object sender, KeyPressEventArgs e)
        {
            e.Handled = true;    // что показывать в поле, решаем сами

            if (e.KeyChar == (char)Keys.Back)
            {
                if (digits.Length > 0) digits = digits.Substring(0, digits.Length - 1);
            }
            else if (e.KeyChar >= '0' && e.KeyChar <= '9' && digits.Length < 4)
            {
                string next = digits;
                if (next.Length == 0 && (e.KeyChar == '8' || e.KeyChar == '9'))
                    next = "0";                                          // «8» значит «08»
                next += e.KeyChar;

                if (!PrefixOk(next)) return;                             // недопустимую цифру не пускаем
                digits = next;
            }

            Render();
            ValueChanged?.Invoke();
        }

        void Text_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete)                                // Delete очищает всё поле
            {
                digits = "";
                Render();
                ValueChanged?.Invoke();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }
    }

    // ============================================================
    //  Вариант продолжительности в выпадающем списке
    // ============================================================
    class DurationItem
    {
        public int Minutes { get; set; }
        public string Name { get; set; }

        // от 30 минут до 9 часов с шагом 30 минут
        public static List<DurationItem> All()
        {
            var list = new List<DurationItem>();
            for (int m = 30; m <= 540; m += 30)
                list.Add(new DurationItem { Minutes = m, Name = Ui.DurationText(m) });
            return list;
        }
    }

    // ============================================================
    //  Форма создания заявки
    // ============================================================
    public class RequestForm : Form
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        readonly ApiService api = new ApiService();

        // Элементы формы (обращайся к ним по этим именам)
        RoundedCombo category;      // категория: category.Combo
        RoundedInput inName;        // название:  inName.Box.Text
        DateBox dateBox;            // дата:      dateBox.Value
        TimeBox timeBox;            // время:     timeBox.Value
        RoundedCombo duration;      // продолжительность: duration.Combo
        RoundedInput inDesc;        // описание:  inDesc.Box.Text
        CheckBox chkSecret;         // секретная заявка
        RoundedButton btnCreate;
        Label lblError;

        // session: результат входа (LoginResponse), нужен для токена. Автор заявки определяется на сервере по токену
        public RequestForm(LoginResponse session)
        {
            string startUpPath = Application.StartupPath;
            string icoPath = GetIpAddress.GetIcoPath();
            string fullPath = startUpPath + icoPath;
            this.Icon = new Icon(fullPath);
            api.SetToken(session.Token);

            Text = "Новая заявка";
            ClientSize = new Size(480, 716);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 10f);

            BuildUi();

            Shown += async (s, e) => await LoadCategoriesAsync();
        }

        // Тёмный заголовок окна (Windows 10 20H1+ и Windows 11)
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1;
            DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int));
        }

        void BuildUi()
        {
            const int X = 30;    // левый отступ
            const int W = 420;   // ширина полей

            Controls.Add(new Panel { Dock = DockStyle.Top, Height = 4, BackColor = Theme.Accent });

            Controls.Add(new Label
            {
                Text = "Новая заявка",
                ForeColor = Theme.TextMain,
                Font = new Font("Segoe UI Semibold", 20f),
                AutoSize = false,
                Size = new Size(W, 40),
                Location = new Point(X, 24)
            });
            Controls.Add(new Label
            {
                Text = "Заполните данные и нажмите «Создать заявку»",
                ForeColor = Theme.TextMuted,
                AutoSize = false,
                Size = new Size(W, 22),
                Location = new Point(X, 66)
            });

            // Категория
            Controls.Add(Caption("КАТЕГОРИЯ", X, 110));
            category = new RoundedCombo { Location = new Point(X, 132), Size = new Size(W, 46) };
            // если список не загрузился, при открытии пробуем загрузить ещё раз
            category.Combo.DropDown += async (s, e) =>
            {
                if (category.Combo.Items.Count == 0) await LoadCategoriesAsync();
            };
            Controls.Add(category);

            // Название
            Controls.Add(Caption("НАЗВАНИЕ", X, 196));
            inName = new RoundedInput(false) { Location = new Point(X, 218), Size = new Size(W, 46) };
            inName.Box.MaxLength = 150;
            Controls.Add(inName);

            // Дата (календарь) и время (маска)
            Controls.Add(Caption("ДАТА", X, 282));
            Controls.Add(Caption("ВРЕМЯ (С 08:00 ДО 17:00)", X + 270, 282));
            dateBox = new DateBox { Location = new Point(X, 304), Size = new Size(250, 46) };
            timeBox = new TimeBox { Location = new Point(X + 270, 304), Size = new Size(150, 46) };
            DateTime slot = NextSlot();
            dateBox.Value = slot;
            timeBox.SetTime(slot.Hour, slot.Minute);
            Controls.Add(dateBox);
            Controls.Add(timeBox);
            timeBox.Leave += (s, e) => UpdateDurations();
            timeBox.KeyUp += (s, e) => UpdateDurations();

            // Продолжительность (слева) и признак секретной заявки (справа)
            Controls.Add(Caption("ПРОДОЛЖИТЕЛЬНОСТЬ", X, 368));
            duration = new RoundedCombo { Location = new Point(X, 390), Size = new Size(250, 46) };
            Controls.Add(duration);
            UpdateDurations();

            // Описание (необязательно, несколько строк)
            Controls.Add(Caption("ОПИСАНИЕ (НЕОБЯЗАТЕЛЬНО)", X, 454));
            inDesc = new RoundedInput(false);
            inDesc.Box.Multiline = true;
            inDesc.Box.AcceptsReturn = true;   // Enter в описании делает новую строку
            inDesc.Box.MaxLength = 255;
            inDesc.Box.Height = 56;
            inDesc.SetBounds(X, 476, W, 80);   // размер задаём после настройки поля, чтобы оно встало по центру
            Controls.Add(inDesc);

            // Секретная заявка
            chkSecret = new CheckBox
            {
                Text = "Секретная заявка",
                ForeColor = Theme.TextMuted,
                AutoSize = true,
                Cursor = Cursors.Hand,
                Location = new Point(X + 270, 402)
            };
            Controls.Add(chkSecret);

            // Кнопка «Создать заявку»
            btnCreate = new RoundedButton
            {
                Text = "Создать заявку",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 11.5f),
                Location = new Point(X, 576),
                Size = new Size(W, 50)
            };
            btnCreate.Click += BtnCreate_Click;
            Controls.Add(btnCreate);
            AcceptButton = btnCreate;

            // Текст ошибки
            lblError = new Label
            {
                ForeColor = Theme.Error,
                AutoSize = false,
                Size = new Size(W, 40),
                Location = new Point(X, 634),
                TextAlign = ContentAlignment.MiddleCenter
            };
            Controls.Add(lblError);

            // Отмена
            var cancel = new LinkLabel
            {
                Text = "Отмена",
                AutoSize = false,
                Size = new Size(W, 24),
                Location = new Point(X, 680),
                TextAlign = ContentAlignment.MiddleCenter,
                LinkColor = Theme.TextMuted,
                ActiveLinkColor = Color.White,
                VisitedLinkColor = Theme.TextMuted,
                LinkBehavior = LinkBehavior.HoverUnderline
            };
            cancel.LinkClicked += (s, e) => DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);
        }

        // Ближайшее рабочее время для значения по умолчанию: будний день, с 08:00 до 17:00
        static DateTime NextSlot()
        {
            DateTime d = DateTime.Now.AddHours(1);
            d = new DateTime(d.Year, d.Month, d.Day, d.Hour, 0, 0);

            if (d.Hour < 8) d = d.Date.AddHours(8);
            else if (d.Hour > 17) d = d.Date.AddDays(1).AddHours(9);

            while (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday)
                d = d.Date.AddDays(1).AddHours(9);

            return d;
        }
        // Обновляем список продолжительности в зависимости от времени начала
        void UpdateDurations()
        {
            if (timeBox == null || duration == null || !timeBox.IsComplete)
                return;

            int startMinutes = (int)timeBox.Value.TotalMinutes;
            int availableMinutes = 17 * 60 - startMinutes;

            var items = new List<DurationItem>();

            for (int m = 30; m <= availableMinutes; m += 30)
            {
                items.Add(new DurationItem
                {
                    Minutes = m,
                    Name = Ui.DurationText(m)
                });
            }

            duration.Combo.DataSource = null;
            duration.Combo.DataSource = items;
            duration.Combo.DisplayMember = "Name";
            duration.Combo.ValueMember = "Minutes";

            if (items.Count == 0)
                duration.Combo.SelectedIndex = -1;
        }

        // Список категорий берём с сервера
        async Task LoadCategoriesAsync()
        {
            try
            {
                List<CategoryItem> items = await api.GetCategoriesAsync();
                category.Combo.DataSource = items;
                category.Combo.DisplayMember = "Name";
                category.Combo.ValueMember = "Id";

                if (items == null || items.Count == 0)
                    ShowError("Список категорий пуст. Добавьте категории в базу данных");
                else
                    ShowError("");
            }
            catch (Exception ex)
            {
                ShowError("Не удалось загрузить категории. " + ApiService.ErrorText(ex));
            }
        }

        // Кнопка «Создать заявку»
        async void BtnCreate_Click(object sender, EventArgs e)
        {
            ShowError("");

            // 1. Читаем поля
            var cat = category.Combo.SelectedItem as CategoryItem;
            string name = inName.Box.Text.Trim();
            string description = inDesc.Box.Text.Trim();

            // 2. Проверяем
            if (cat == null) { ShowError("Выберите категорию"); return; }
            if (name.Length == 0) { ShowError("Введите название заявки"); return; }
            if (!timeBox.IsComplete) { ShowError("Введите время полностью, например 09:30"); return; }

            DateTime when = dateBox.Value.Date + timeBox.Value;
            if (when.DayOfWeek == DayOfWeek.Saturday || when.DayOfWeek == DayOfWeek.Sunday)
            {
                ShowError("Выходные выбрать нельзя");
                return;
            }

            var dur = duration.Combo.SelectedItem as DurationItem;
            if (dur == null) { ShowError("Выберите продолжительность"); return; }
            if (when.AddMinutes(dur.Minutes) > when.Date.AddHours(17))
            {
                ShowError("Мероприятие должно закончиться не позже 17:00. Начните раньше или сократите продолжительность");
                return;
            }

            // 3. Отправляем на сервер
            btnCreate.Enabled = false;
            btnCreate.Text = "Создаём...";
            try
            {
                await api.CreateRequestAsync(cat.Id, name, when, dur.Minutes, description, chkSecret.Checked);

                ThemedMessageBox.Show("Заявка создана.", "Планёр директора",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;   // форма закроется
            }
            catch (Exception ex)
            {
                ShowError(ApiService.ErrorText(ex));
            }
            finally
            {
                btnCreate.Text = "Создать заявку";
                btnCreate.Enabled = true;
            }
        }

        // ---------- Мелкие помощники ----------
        void ShowError(string text)
        {
            lblError.Text = text;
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
    }
}