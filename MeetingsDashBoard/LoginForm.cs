using MeetingsDashBoard;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

// ============================================================
//  Палитра и общие хелперы
// ============================================================
static class Theme
{
    public static readonly Color Bg = ColorTranslator.FromHtml("#150D2B");
    public static readonly Color Card = ColorTranslator.FromHtml("#1F1440");
    public static readonly Color Line = ColorTranslator.FromHtml("#3B2A6B");
    public static readonly Color Accent = ColorTranslator.FromHtml("#7C3AED");
    public static readonly Color AccentHi = ColorTranslator.FromHtml("#9F67FF");
    public static readonly Color AccentDn = ColorTranslator.FromHtml("#6D28D9");
    public static readonly Color TextMain = ColorTranslator.FromHtml("#F3EEFF");
    public static readonly Color TextMuted = ColorTranslator.FromHtml("#9A8BC4");
    public static readonly Color Error = ColorTranslator.FromHtml("#FB7185");

    // Прямоугольник со скруглёнными углами
    public static GraphicsPath RoundRect(Rectangle r, int radius)
    {
        int d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

// ============================================================
//  Левый баннер: градиент, круги и карточки расписания
// ============================================================
class BannerPanel : Panel
{
    public BannerPanel()
    {
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        // Градиентный фон
        using (var br = new LinearGradientBrush(ClientRectangle,
            ColorTranslator.FromHtml("#6D28D9"), ColorTranslator.FromHtml("#240E52"), 60f))
            g.FillRectangle(br, ClientRectangle);

        // Декоративные полупрозрачные круги
        using (var c1 = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
        using (var c2 = new SolidBrush(Color.FromArgb(16, 255, 255, 255)))
        {
            g.FillEllipse(c1, -90, -90, 280, 280);
            g.FillEllipse(c2, Width - 170, 40, 220, 220);
            g.FillEllipse(c1, Width - 140, Height - 170, 260, 260);
        }

        // Логотип: скруглённая плашка со значком
        var logoRect = new Rectangle(40, 50, 52, 52);
        using (var path = Theme.RoundRect(logoRect, 14))
        using (var fill = new SolidBrush(Color.FromArgb(55, 255, 255, 255)))
        using (var f = new Font("Segoe UI Symbol", 20f, FontStyle.Bold))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.FillPath(fill, path);
            g.DrawString("✦", f, Brushes.White, logoRect, sf);
        }

        // Карточки «расписания дня»
        string[,] items =
        {
            { "09:00", "Планёрка с руководителями отделов" },
            { "11:30", "Встреча с партнёрами" },
            { "15:00", "Подписание документов" }
        };
        Color[] bars =
        {
            ColorTranslator.FromHtml("#C4B5FD"),
            ColorTranslator.FromHtml("#6EE7B7"),
            ColorTranslator.FromHtml("#F9A8D4")
        };

        int y = 300;
        using (var fTime = new Font("Segoe UI Semibold", 11f))
        using (var fText = new Font("Segoe UI", 9.5f))
        using (var bText = new SolidBrush(Color.FromArgb(215, 255, 255, 255)))
        using (var bCard = new SolidBrush(Color.FromArgb(34, 255, 255, 255)))
        {
            for (int i = 0; i < items.GetLength(0); i++)
            {
                var rect = new Rectangle(40, y, Width - 80, 56);
                using (var path = Theme.RoundRect(rect, 12))
                    g.FillPath(bCard, path);

                using (var bar = new SolidBrush(bars[i]))
                    g.FillRectangle(bar, rect.X + 14, rect.Y + 12, 4, 32);

                g.DrawString(items[i, 0], fTime, Brushes.White, rect.X + 30, rect.Y + 7);
                g.DrawString(items[i, 1], fText, bText, rect.X + 30, rect.Y + 30);
                y += 68;
            }
        }
    }
}

// ============================================================
//  Поле ввода со скруглёнными углами (внутри обычный TextBox)
// ============================================================
class RoundedInput : Panel
{
    public TextBox Box { get; private set; }
    public int Radius = 10;
    bool _focused;

    public RoundedInput(bool password)
    {
        DoubleBuffered = true;
        BackColor = Theme.Bg; // цвет фона, на котором лежит поле (за скруглениями)

        Box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Card,
            ForeColor = Theme.TextMain,
            Font = new Font("Segoe UI", 11f),
            UseSystemPasswordChar = password
        };
        Controls.Add(Box);

        Box.Enter += (s, e) => { _focused = true; Invalidate(); };
        Box.Leave += (s, e) => { _focused = false; Invalidate(); };
        Click += (s, e) => Box.Focus();

        Height = 46;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Box == null) return;
        Box.Left = 14;
        Box.Width = Width - 28;
        Box.Top = (Height - Box.Height) / 2;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var path = Theme.RoundRect(new Rectangle(1, 1, Width - 3, Height - 3), Radius))
        using (var fill = new SolidBrush(Theme.Card))
        using (var pen = new Pen(_focused ? Theme.AccentHi : Theme.Line, 1.5f))
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }
    }
}

// ============================================================
//  Кнопка с градиентом и скруглениями
// ============================================================
class RoundedButton : Button
{
    public int Radius = 12;
    bool _hover, _down;

    public RoundedButton()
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

        Color c1 = Theme.Accent, c2 = ColorTranslator.FromHtml("#A855F7");
        if (_down) { c1 = Theme.AccentDn; c2 = Theme.Accent; }
        else if (_hover) { c1 = Theme.AccentHi; c2 = ColorTranslator.FromHtml("#C084FC"); }

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Theme.RoundRect(rect, Radius))
        using (var br = new LinearGradientBrush(rect, c1, c2, LinearGradientMode.Horizontal))
        using (var tb = new SolidBrush(ForeColor))
        using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.FillPath(br, path);
            g.DrawString(Text, Font, tb, new RectangleF(0, 0, Width, Height), sf);
        }
    }
}

// ============================================================
//  Сама форма авторизации
// ============================================================
public class LoginForm : Form
{
    logging log = new logging();
    // Перетаскивание окна без рамки
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern int SendMessage(IntPtr h, int msg, int w, int l);

    // Элементы формы (обращайся к ним по этим именам)
    RoundedInput inputEmail;
    RoundedInput inputPass;
    RoundedButton btnLogin;
    CheckBox chkShow;
    LinkLabel linkForgot;
    Label lblError;

    // Удобный доступ снаружи
    public string Email { get { return inputEmail.Box.Text.Trim(); } }
    public string Password { get { return inputPass.Box.Text; } }

    public LoginForm()
    {
        Text = "Планёр директора — вход";
        ClientSize = new Size(900, 560);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        Font = new Font("Segoe UI", 10f);
        DoubleBuffered = true;

        BuildBanner();
        BuildForm();

        // Скруглённые углы окна (уберёшь строку — будут обычные)
        using (var p = Theme.RoundRect(new Rectangle(0, 0, Width, Height), 18))
            Region = new Region(p);

        string startUpPath = Application.StartupPath;
        string icoPath = GetIpAddress.GetIcoPath();
        string fullPath = startUpPath + icoPath;
        this.Icon = new Icon(fullPath);
    }

    void BuildBanner()
    {
        var banner = new BannerPanel { Location = new Point(0, 0), Size = new Size(400, 560) };
        Controls.Add(banner);

        var title = new Label
        {
            Text = "Планёр",
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI Semibold", 24f),
            AutoSize = false,
            Size = new Size(340, 48),
            Location = new Point(36, 125)
        };
        var sub = new Label
        {
            Text = "Приложение для контроля графика: встречи, задачи и поручения в одном месте.",
            ForeColor = ColorTranslator.FromHtml("#DDD2FF"),
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 11f),
            AutoSize = false,
            Size = new Size(320, 70),
            Location = new Point(40, 180)
        };
        var foot = new Label
        {
            Text = "Только для служебного использования",
            ForeColor = ColorTranslator.FromHtml("#B9A9E8"),
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 8.5f),
            AutoSize = false,
            Size = new Size(320, 20),
            Location = new Point(40, 515)
        };
        banner.Controls.Add(title);
        banner.Controls.Add(sub);
        banner.Controls.Add(foot);

        banner.MouseDown += Drag;
        title.MouseDown += Drag;
        sub.MouseDown += Drag;
        foot.MouseDown += Drag;
    }

    void BuildForm()
    {
        const int X = 470;   // левая граница правой части
        const int W = 360;   // ширина полей

        // Крестик
        var close = new Label
        {
            Text = "✕",
            ForeColor = Theme.TextMuted,
            Font = new Font("Segoe UI", 12f),
            AutoSize = false,
            Size = new Size(40, 36),
            Location = new Point(852, 10),
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand
        };
        close.MouseEnter += (s, e) => close.ForeColor = Color.White;
        close.MouseLeave += (s, e) => close.ForeColor = Theme.TextMuted;
        close.Click += (s, e) => Close();
        Controls.Add(close);

        var title = new Label
        {
            Text = "Вход в систему",
            ForeColor = Theme.TextMain,
            Font = new Font("Segoe UI Semibold", 22f),
            AutoSize = false,
            Size = new Size(W, 44),
            Location = new Point(X, 90)
        };
        var sub = new Label
        {
            Text = "Введите данные для доступа к ежедневнику",
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Size = new Size(W, 24),
            Location = new Point(X, 138)
        };
        Controls.Add(title);
        Controls.Add(sub);

        // Логин
        Controls.Add(MakeCaption("ПОЧТА", X, 196));
        inputEmail = new RoundedInput(false) { Location = new Point(X, 218), Size = new Size(W, 46) };
        Controls.Add(inputEmail);

        // Пароль
        Controls.Add(MakeCaption("ПАРОЛЬ", X, 282));
        inputPass = new RoundedInput(true) { Location = new Point(X, 304), Size = new Size(W, 46) };
        Controls.Add(inputPass);

        // Показать пароль
        chkShow = new CheckBox
        {
            Text = "Показать пароль",
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            Location = new Point(X, 366),
            Cursor = Cursors.Hand
        };
        chkShow.CheckedChanged += (s, e) => inputPass.Box.UseSystemPasswordChar = !chkShow.Checked;
        Controls.Add(chkShow);

        // Забыли пароль
        linkForgot = new LinkLabel
        {
            Text = "Забыли пароль?",
            AutoSize = false,
            Size = new Size(140, 24),
            Location = new Point(X + W - 140, 366),
            TextAlign = ContentAlignment.MiddleRight,
            LinkColor = Theme.AccentHi,
            ActiveLinkColor = Color.White,
            VisitedLinkColor = Theme.AccentHi,
            LinkBehavior = LinkBehavior.HoverUnderline           
        };
        Controls.Add(linkForgot);
        linkForgot.LinkClicked += (s, e) =>
        {
            ResetPasswordForm rpf = new ResetPasswordForm(inputEmail.Box.Text.ToString());
            Hide();
            rpf.ShowDialog();
            Show();
        };

        // Кнопка входа
        btnLogin = new RoundedButton
        {
            Text = "Войти",
            Size = new Size(W, 50),
            Location = new Point(X, 410),
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 11.5f)
        };
        btnLogin.Click += BtnLogin_Click;
        Controls.Add(btnLogin);
        AcceptButton = btnLogin; // Enter = нажать «Войти»

        // Текст ошибки
        lblError = new Label
        {
            Text = "",
            ForeColor = Theme.Error,
            AutoSize = false,
            Size = new Size(W, 22),
            Location = new Point(X, 470),
            TextAlign = ContentAlignment.MiddleCenter
        };
        Controls.Add(lblError);

        // Подсказка внизу
        var hint = new Label
        {
            Text = "Нет доступа? Обратитесь к администратору",
            ForeColor = Theme.TextMuted,
            Font = new Font("Segoe UI", 9f),
            AutoSize = false,
            Size = new Size(W, 22),
            Location = new Point(X, 515),
            TextAlign = ContentAlignment.MiddleCenter
        };
        Controls.Add(hint);
    }

    
    Label MakeCaption(string text, int x, int y)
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

    const int DragZoneHeight = 40;   // высота «заголовка» в пикселях

    void Drag(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        // координаты клика относительно всей формы (а не того контрола, по которому кликнули)
        var c = (Control)sender;
        Point p = PointToClient(c.PointToScreen(e.Location));
        if (p.Y > DragZoneHeight) return;   // ниже верхней полосы не таскаем

        ReleaseCapture();
        SendMessage(Handle, 0xA1, 0x2, 0); // WM_NCLBUTTONDOWN, HTCAPTION
    }

    public void ShowError(string message)
    {
        lblError.Text = message;
    }
    // ---------- Блокировка входа после неверных попыток ----------
    System.Windows.Forms.Timer lockTimer;
    int lockLeft;

    void StartLockout(int seconds)
    {
        lockLeft = seconds;
        btnLogin.Enabled = false;
        ShowLockout();

        if (lockTimer == null)
        {
            lockTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            lockTimer.Tick += (s, e) =>
            {
                lockLeft--;
                if (lockLeft <= 0)
                {
                    lockTimer.Stop();
                    btnLogin.Text = "Войти";
                    btnLogin.Enabled = true;
                    ShowError("");
                }
                else
                {
                    ShowLockout();
                }
            };
        }
        lockTimer.Start();
    }

    void ShowLockout()
    {
        btnLogin.Text = "Подождите " + lockLeft + " с";
        ShowError("Вход заблокирован. Повторите через " + lockLeft + " с");
    }

    // Открыть главную форму пользователя (планёр); после её закрытия возвращаемся к форме входа
    void OpenPlanner(LoginResponse result)
    {
        PlannerForm pf = new PlannerForm(result);
        Hide();
        pf.ShowDialog();
        Show();
        inputPass.Box.Clear();
        inputEmail.Box.Clear();
    }

    public LoginResponse Result { get; private set; }

    async void BtnLogin_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            ShowError("Введите логин и пароль");
            return;
        }

        ShowError("");
        await AuthorizeUser();



    }
    
    private async Task AuthorizeUser()
    {
        // Создаём объект для работы с API
        ApiService api = new ApiService();

        try
        {
            // Отправляем Email и пароль на сервер
            LoginResponse result = await api.LoginAsync(
                Email.Trim(),
                Password
            );

            // Проверяем результат авторизации
            if (result == null || !result.Success)
            {
                if (result != null && result.RetryAfter > 0)
                {
                    StartLockout(result.RetryAfter);   // сервер заблокировал вход: ждём
                    return;
                }

                ThemedMessageBox.Show(
                    result?.Message ?? "Не удалось выполнить вход",
                    "Ошибка авторизации",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );

                return;
            }
            Result = result;
            int role = int.MaxValue;
            try
            {
                role = Convert.ToInt32(result.User.role);
            }
            catch (Exception) { ThemedMessageBox.Show("Ошибка получения роли пользователя!", "Ошибка входа!", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            if (role == 1 || role == 2 || role == 3 || role == 0) //роль существует
            {
                log.makeLog("LoginForm", "Авторизация. Пользователь - " + result.User.id, false);
                // Авторизация успешна
                ThemedMessageBox.Show(
                    $"Добро пожаловать, {result.User.firstName}!",
                    "Планер",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
                if (role == 1) //зам директора
                {
                    OpenPlanner(result);
                }
                else if (role == 2) //секретарь
                {
                    OpenPlanner(result);
                }
                else if (role == 3) //директор
                {
                    OpenPlanner(result);
                }
                else if (role == 0)//админ
                {
                    AdminForm af = new AdminForm(result);   // форма сама берёт из result ФИО, роль и токен входа
                    Hide();
                    af.ShowDialog();
                    Show();
                    inputPass.Box.Clear();
                    inputEmail.Box.Clear();

                }
            }
            else
            {
                ThemedMessageBox.Show("Неизвестная роль пользователя! Обратитесь к Администратору!", "Ошибка входа!", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch (Exception ex)
        {
            ThemedMessageBox.Show(
                ApiService.ErrorText(ex),
                "Ошибка подключения",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            );
        }
    }
}