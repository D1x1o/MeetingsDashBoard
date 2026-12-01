using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MeetingsDashBoard
{
    class ClearableInput : RoundedInput
    {
        readonly System.Windows.Forms.Label clear;

        public ClearableInput() : base(false)
        {
            clear = new System.Windows.Forms.Label
            {
                Text = "✕",
                ForeColor = Theme.TextMuted,
                BackColor = Theme.Card,
                Font = new Font("Segoe UI", 11f),
                AutoSize = false,
                Size = new Size(32, 32),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
                Visible = false
            };
            clear.MouseEnter += (s, e) => clear.ForeColor = Color.White;
            clear.MouseLeave += (s, e) => clear.ForeColor = Theme.TextMuted;
            clear.Click += (s, e) => Box.Clear();
            Controls.Add(clear);
            clear.BringToFront();

            // крестик виден только когда в поле что-то есть
            Box.TextChanged += (s, e) => clear.Visible = Box.TextLength > 0;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (clear == null) return;   // базовый конструктор вызывает OnResize раньше, чем создан крестик

            clear.Location = new Point(Width - clear.Width - 8, (Height - clear.Height) / 2);
            Box.Width = Width - 28 - clear.Width - 4;
        }
    }

    // Таблица без мерцания
    class BufferedGrid : DataGridView
    {
        public BufferedGrid()
        {
            DoubleBuffered = true;
        }
    }

    // Демо-строка таблицы (потом заменим данными из БД)
    class DemoUser
    {
        public string Fio;
        public string Email;
        public string Role;
        public bool Active;
    }

    public class AdminForm : Form
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        readonly string fullName;
        readonly string roleName;
        readonly ApiService api = new ApiService();

        BufferedGrid grid;
        DataGridViewCheckBoxColumn colActive;
        ClearableInput tokenInput;
        RoundedButton btnGen;
            

        public AdminForm(string fullName, string roleName)
        {
            this.fullName = fullName;
            this.roleName = roleName;

            Text = "Планер — администрирование";
            ClientSize = new Size(1040, 680);
            MinimumSize = new Size(900, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 10f);

            BuildHeader();
            BuildTokenSection();
            BuildUsersSection();
            LoadDemoUsers();
        }

        // Тёмный заголовок окна (Windows 10 20H1+ и Windows 11)
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1;
            DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int));
        }

        // ---------- Шапка: ФИО и роль слева сверху ----------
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

            // инициалы: первые буквы первых двух слов ФИО
            string[] parts = fullName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string initials = string.Concat(parts.Take(2).Select(p => p.Substring(0, 1).ToUpper()));

            // Аватар с инициалами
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

            header.Controls.Add(new System.Windows.Forms.Label
            {
                Text = fullName,
                ForeColor = Theme.TextMain,
                Font = new Font("Segoe UI Semibold", 13f),
                AutoSize = true,
                Location = new Point(86, 11)
            });

            header.Controls.Add(new System.Windows.Forms.Label
            {
                Text = roleName,
                ForeColor = ColorTranslator.FromHtml("#D8CCFF"),
                BackColor = ColorTranslator.FromHtml("#34236B"),
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Padding = new Padding(8, 2, 8, 2),
                Location = new Point(86, 43)
            });
        }

        // ---------- Генератор токена ----------
        void BuildTokenSection()
        {
            Controls.Add(Caption("ТОКЕН ДЛЯ СМЕНЫ ПАРОЛЯ", 28, 104));

            tokenInput = new ClearableInput();
            tokenInput.Box.ReadOnly = true;                       // токен можно выделить и скопировать, но не печатать
            tokenInput.Box.BackColor = Theme.Card;
            tokenInput.Box.Font = new Font("Consolas", 13f, FontStyle.Bold);
            tokenInput.SetBounds(28, 128, 420, 46);
            Controls.Add(tokenInput);

            btnGen = new RoundedButton
            {
                Text = "Сгенерировать токен",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 11f),
                Location = new Point(464, 128),
                Size = new Size(230, 46)
            };
            btnGen.Click += BtnGen_Click;
            Controls.Add(btnGen);

            Controls.Add(new System.Windows.Forms.Label
            {
                Text = "Токен одноразовый. Передайте его сотруднику лично: он понадобится в окне «Забыли пароль?».",
                ForeColor = Theme.TextMuted,
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(28, 184)
            });
        }

        static string GenerateToken()
        {
            const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            var bytes = new byte[15];
            using (var rng = new System.Security.Cryptography.RNGCryptoServiceProvider())
                rng.GetBytes(bytes);
            return new string(bytes.Select(b => alphabet[b % alphabet.Length]).ToArray());
        }

        async void BtnGen_Click(object sender, EventArgs e)
        {
            btnGen.Enabled = false;
            btnGen.Text = "Создаём...";
            try
            {
                string token = GenerateToken();
                await api.SaveTokenAsync(token);   
                tokenInput.Box.Text = token;       // в поле показываем, только если успешно токен попал в бд
            }
            catch (Exception ex)
            {
                string text = ex is System.Net.Http.HttpRequestException
                    ? "Не удалось связаться с сервером"
                    : ex.Message;
                ThemedMessageBox.Show(text, "Не удалось создать токен", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnGen.Text = "Сгенерировать токен";
                btnGen.Enabled = true;
            }
        }

        // ---------- Таблица пользователей ----------
        void BuildUsersSection()
        {
            Controls.Add(Caption("ПОЛЬЗОВАТЕЛИ", 28, 232));

            var refresh = new LinkLabel
            {
                Text = "Обновить",
                AutoSize = false,
                Size = new Size(80, 22),
                Location = new Point(ClientSize.Width - 28 - 80, 230),
                TextAlign = ContentAlignment.MiddleRight,
                LinkColor = Theme.AccentHi,
                ActiveLinkColor = Color.White,
                VisitedLinkColor = Theme.AccentHi,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            refresh.LinkClicked += (s, e) => LoadDemoUsers();
            Controls.Add(refresh);

            grid = new BufferedGrid
            {
                Location = new Point(28, 258),
                Size = new Size(ClientSize.Width - 56, ClientSize.Height - 258 - 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,

                BackgroundColor = Theme.Bg,
                BorderStyle = BorderStyle.None,
                GridColor = Theme.Line,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                EnableHeadersVisualStyles = false,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 42,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                ReadOnly = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            grid.RowTemplate.Height = 46;

            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Card;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.TextMuted;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Card;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.TextMuted;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 10, 0);

            grid.DefaultCellStyle.BackColor = Theme.Bg;
            grid.DefaultCellStyle.ForeColor = Theme.TextMain;
            grid.DefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#2A1B55");
            grid.DefaultCellStyle.SelectionForeColor = Color.White;
            grid.DefaultCellStyle.Font = new Font("Segoe UI", 10f);
            grid.DefaultCellStyle.Padding = new Padding(10, 0, 10, 0);
            grid.AlternatingRowsDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#1A1036");

            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ФИО", FillWeight = 38 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "EMAIL", FillWeight = 36 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "РОЛЬ", FillWeight = 20 });

            colActive = new DataGridViewCheckBoxColumn
            {
                HeaderText = "АКТИВНА",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 110,
                Resizable = DataGridViewTriState.False,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colActive.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.Columns.Add(colActive);

            grid.CellPainting += Grid_CellPainting;
            grid.CellFormatting += Grid_CellFormatting;
            grid.CellMouseClick += Grid_CellMouseClick;
            grid.CellMouseEnter += (s, e) =>
                grid.Cursor = (e.RowIndex >= 0 && e.ColumnIndex == colActive.Index) ? Cursors.Hand : Cursors.Default;
            grid.CellMouseLeave += (s, e) => grid.Cursor = Cursors.Default;

            Controls.Add(grid);
        }

        // Рисуем свой скруглённый чекбокс вместо стандартного
        void Grid_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != colActive.Index) return;

            // фон, границы и выделение строки рисуем как обычно, без стандартной галочки
            e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);

            bool on = Convert.ToBoolean(e.Value);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var box = new Rectangle(
                e.CellBounds.X + (e.CellBounds.Width - 22) / 2,
                e.CellBounds.Y + (e.CellBounds.Height - 22) / 2,
                22, 22);

            using (var path = Theme.RoundRect(box, 6))
            {
                if (on)
                {
                    using (var br = new SolidBrush(Theme.Accent))
                        g.FillPath(br, path);
                    using (var pen = new Pen(Color.White, 2.2f))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        pen.LineJoin = LineJoin.Round;
                        g.DrawLines(pen, new[]
                        {
                            new PointF(box.X + 6f,    box.Y + 11.5f),
                            new PointF(box.X + 10f,   box.Y + 15.5f),
                            new PointF(box.X + 16.5f, box.Y + 7f)
                        });
                    }
                }
                else
                {
                    using (var pen = new Pen(Theme.Line, 1.8f))
                        g.DrawPath(pen, path);
                }
            }
            e.Handled = true;
        }

        // Отключённые пользователи серым
        void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var user = grid.Rows[e.RowIndex].Tag as DemoUser;
            if (user != null && !user.Active)
                e.CellStyle.ForeColor = Theme.TextMuted;
        }

        // Клик по чекбоксу: пока переключается только на экране
        void Grid_CellMouseClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.RowIndex < 0 || e.ColumnIndex != colActive.Index) return;

            var row = grid.Rows[e.RowIndex];
            var user = row.Tag as DemoUser;
            if (user == null) return;

            // TODO: позже здесь запрос на сервер, который меняет isActive в БД
            user.Active = !user.Active;
            row.Cells[colActive.Index].Value = user.Active;
            grid.InvalidateRow(row.Index);
        }

        // Демонстрационные данные
        void LoadDemoUsers()
        {
            var users = new List<DemoUser>
            {
                new DemoUser { Fio = "Иванов Иван Иванович (вы)",  Email = "ivanov@company.ru",   Role = "Администратор", Active = true  },
                new DemoUser { Fio = "Петрова Анна Сергеевна",     Email = "petrova@company.ru",  Role = "Директор",      Active = true  },
                new DemoUser { Fio = "Сидоров Пётр Алексеевич",    Email = "sidorov@company.ru",  Role = "Сотрудник",     Active = true  },
                new DemoUser { Fio = "Кузнецова Мария Олеговна",   Email = "kuznecova@company.ru",Role = "Сотрудник",     Active = false },
                new DemoUser { Fio = "Смирнов Дмитрий Павлович",   Email = "smirnov@company.ru",  Role = "Сотрудник",     Active = true  },
                new DemoUser { Fio = "Орлова Елена Викторовна",    Email = "orlova@company.ru",   Role = "Сотрудник",     Active = true  },
                new DemoUser { Fio = "Васильев Николай Андреевич", Email = "vasilev@company.ru",  Role = "Сотрудник",     Active = false },
                new DemoUser { Fio = "Морозова Ольга Игоревна",    Email = "morozova@company.ru", Role = "Сотрудник",     Active = true  }
            };

            grid.Rows.Clear();
            foreach (var u in users)
            {
                int i = grid.Rows.Add(u.Fio, u.Email, u.Role, u.Active);
                grid.Rows[i].Tag = u;
            }
        }

        static System.Windows.Forms.Label Caption(string text, int x, int y)
        {
            return new System.Windows.Forms.Label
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