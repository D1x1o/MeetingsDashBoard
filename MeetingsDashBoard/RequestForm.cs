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
    //  Выпадающий список в такой же скруглённой рамке, как у RoundedInput
    // ============================================================
    class RoundedCombo : Panel
    {
        public ComboBox Combo { get; private set; }
        bool _focused;

        public RoundedCombo()
        {
            DoubleBuffered = true;
            BackColor = Theme.Bg;   // цвет фона за скруглениями

            Combo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,   // выбирать можно только из списка
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Card,
                ForeColor = Theme.TextMain,
                Font = new Font("Segoe UI", 11f)
            };
            Controls.Add(Combo);

            Combo.Enter += (s, e) => { _focused = true; Invalidate(); };
            Combo.Leave += (s, e) => { _focused = false; Invalidate(); };

            Height = 46;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Combo == null) return;
            Combo.Left = 10;
            Combo.Width = Width - 20;
            Combo.Top = (Height - Combo.Height) / 2;
            Invalidate();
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
        RoundedInput inDate;        // дата:      inDate.Box.Text
        RoundedInput inTime;        // время:     inTime.Box.Text
        RoundedInput inDesc;        // описание:  inDesc.Box.Text
        CheckBox chkSecret;         // секретная заявка
        RoundedButton btnCreate;
        Label lblError;

        // session: результат входа (LoginResponse), нужен для токена. Автор заявки определяется на сервере по токену
        public RequestForm(LoginResponse session)
        {
            api.SetToken(session.Token);

            Text = "Новая заявка";
            ClientSize = new Size(480, 690);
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
            Controls.Add(category);

            // Название
            Controls.Add(Caption("НАЗВАНИЕ", X, 196));
            inName = new RoundedInput(false) { Location = new Point(X, 218), Size = new Size(W, 46) };
            inName.Box.MaxLength = 150;
            Controls.Add(inName);

            // Дата и время (по умолчанию: ближайший час)
            Controls.Add(Caption("ДАТА (ДД.ММ.ГГГГ)", X, 282));
            Controls.Add(Caption("ВРЕМЯ (ЧЧ:ММ)", X + 270, 282));
            inDate = new RoundedInput(false) { Location = new Point(X, 304), Size = new Size(250, 46) };
            inTime = new RoundedInput(false) { Location = new Point(X + 270, 304), Size = new Size(150, 46) };
            DateTime start = DateTime.Now.AddHours(1);
            inDate.Box.Text = start.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
            inTime.Box.Text = start.ToString("HH", CultureInfo.InvariantCulture) + ":00";
            Controls.Add(inDate);
            Controls.Add(inTime);

            // Описание (необязательно, несколько строк)
            Controls.Add(Caption("ОПИСАНИЕ (НЕОБЯЗАТЕЛЬНО)", X, 368));
            inDesc = new RoundedInput(false);
            inDesc.Box.Multiline = true;
            inDesc.Box.AcceptsReturn = true;   // Enter в описании делает новую строку
            inDesc.Box.MaxLength = 255;
            inDesc.Box.Height = 66;
            inDesc.SetBounds(X, 390, W, 90);   // размер задаём после настройки поля, чтобы оно встало по центру
            Controls.Add(inDesc);

            // Секретная заявка
            chkSecret = new CheckBox
            {
                Text = "Секретная заявка",
                ForeColor = Theme.TextMuted,
                AutoSize = true,
                Cursor = Cursors.Hand,
                Location = new Point(X, 500)
            };
            Controls.Add(chkSecret);

            // Кнопка «Создать заявку»
            btnCreate = new RoundedButton
            {
                Text = "Создать заявку",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 11.5f),
                Location = new Point(X, 540),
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
                Location = new Point(X, 598),
                TextAlign = ContentAlignment.MiddleCenter
            };
            Controls.Add(lblError);

            // Отмена
            var cancel = new LinkLabel
            {
                Text = "Отмена",
                AutoSize = false,
                Size = new Size(W, 24),
                Location = new Point(X, 650),
                TextAlign = ContentAlignment.MiddleCenter,
                LinkColor = Theme.TextMuted,
                ActiveLinkColor = Color.White,
                VisitedLinkColor = Theme.TextMuted,
                LinkBehavior = LinkBehavior.HoverUnderline
            };
            cancel.LinkClicked += (s, e) => DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);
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
            }
            catch (Exception ex)
            {
                ShowError(ErrorText(ex));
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

            DateTime date;
            DateTime time;
            if (!DateTime.TryParseExact(inDate.Box.Text.Trim(), "dd.MM.yyyy",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            {
                ShowError("Дата в формате дд.мм.гггг, например 15.12.2026");
                return;
            }
            if (!DateTime.TryParseExact(inTime.Box.Text.Trim(), "H:mm",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
            {
                ShowError("Время в формате чч:мм, например 14:30");
                return;
            }
            DateTime when = date.Date + time.TimeOfDay;

            // 3. Отправляем на сервер
            btnCreate.Enabled = false;
            btnCreate.Text = "Создаём...";
            try
            {
                await api.CreateRequestAsync(cat.Id, name, when, description, chkSecret.Checked);

                ThemedMessageBox.Show("Заявка создана.", "Планёр директора",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;   // форма закроется
            }
            catch (Exception ex)
            {
                ShowError(ErrorText(ex));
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

        static string ErrorText(Exception ex)
        {
            return ex is System.Net.Http.HttpRequestException
                ? "Не удалось связаться с сервером"
                : ex.Message;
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