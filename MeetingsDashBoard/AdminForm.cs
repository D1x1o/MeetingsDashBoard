using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MeetingsDashBoard
{
    // ============================================================
    //  Поле ввода (RoundedInput) с крестиком на правом краю
    // ============================================================
    class ClearableInput : RoundedInput
    {
        readonly Label clear;

        public ClearableInput() : base(false)
        {
            clear = new Label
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

    // Элемент выпадающего списка ролей
    class RoleItem
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    // ============================================================
    //  Форма администратора
    // ============================================================
    public class AdminForm : Form
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        // Роли. Номера должны совпадать с ALLOWED_ROLES и ADMIN_ROLE в main.py
        static readonly List<RoleItem> Roles = new List<RoleItem>
        {
            new RoleItem { Id = 0, Name = "Администратор" },
            new RoleItem { Id = 1, Name = "Заместитель директора" },
            new RoleItem { Id = 2, Name = "Секретарь" },
            new RoleItem { Id = 3, Name = "Директор" }
        };

        static string RoleName(int role)
        {
            var r = Roles.FirstOrDefault(x => x.Id == role);
            return r != null ? r.Name : "Роль " + role;
        }

        readonly ApiService api = new ApiService();
        readonly UserInfo me;                                              // кто вошёл
        readonly HashSet<DataGridViewRow> saving = new HashSet<DataGridViewRow>();
        bool suppress;                                                     // true, когда ячейки меняет код, а не пользователь

        BufferedGrid grid;
        DataGridViewTextBoxColumn colLast, colFirst, colMiddle, colEmail;
        DataGridViewComboBoxColumn colRole;
        DataGridViewCheckBoxColumn colActive;
        ClearableInput tokenInput;
        RoundedButton btnGen;

        // session: результат входа (LoginResponse) из формы входа
        public AdminForm(LoginResponse session)
        {
            string startUpPath = Application.StartupPath;
            string icoPath = GetIpAddress.GetIcoPath();
            string fullPath = startUpPath + icoPath;
            this.Icon = new Icon(fullPath);
            me = session.User;
            api.SetToken(session.Token);   // дальше токен входа прикладывается ко всем запросам

            Text = "Планер — администрирование";
            ClientSize = new Size(1040, 680);
            MinimumSize = new Size(900, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 10f);

            BuildHeader();
            BuildTokenSection();
            BuildUsersSection();

            Shown += async (s, e) => await LoadUsersAsync();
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

            string fullName = string.Join(" ", new[] { me.firstName, me.lastName, me.middleName }
                .Where(s => !string.IsNullOrWhiteSpace(s)));
            string initials = Initial(me.firstName) + Initial(me.lastName);
            int roleNum;
            int.TryParse(me.role, out roleNum);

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
                Text = RoleName(roleNum),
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

            Controls.Add(new Label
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
                await api.SaveTokenAsync(token);   // сначала запись в БД
                tokenInput.Box.Text = token;       // в поле показываем, только если запись прошла
            }
            catch (Exception ex)
            {
                ShowError("Не удалось создать токен", ex);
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
            Controls.Add(new Label
            {
                Text = "Нажмите на ячейку, чтобы изменить. Enter сохраняет, Esc отменяет.",
                ForeColor = Theme.TextMuted,
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(130, 231)
            });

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
            refresh.LinkClicked += async (s, e) => await LoadUsersAsync();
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

            // ФИО разбито на три колонки: в БД это три отдельных поля
            colLast = new DataGridViewTextBoxColumn { HeaderText = "ФАМИЛИЯ", FillWeight = 17, MaxInputLength = 100 };
            colFirst = new DataGridViewTextBoxColumn { HeaderText = "ИМЯ", FillWeight = 15, MaxInputLength = 100 };
            colMiddle = new DataGridViewTextBoxColumn { HeaderText = "ОТЧЕСТВО", FillWeight = 17, MaxInputLength = 100 };
            colEmail = new DataGridViewTextBoxColumn { HeaderText = "EMAIL", FillWeight = 26, MaxInputLength = 255 };

            colRole = new DataGridViewComboBoxColumn
            {
                HeaderText = "РОЛЬ",
                FillWeight = 16,
                DataSource = Roles,
                ValueMember = "Id",
                DisplayMember = "Name",
                ValueType = typeof(int),
                DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing,   // в покое обычный текст, список только при редактировании
                FlatStyle = FlatStyle.Flat
            };

            colActive = new DataGridViewCheckBoxColumn
            {
                HeaderText = "АКТИВНА",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 110,
                Resizable = DataGridViewTriState.False,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                ReadOnly = true      // галочку переключаем сами, по клику (см. Grid_CellMouseClick)
            };
            colActive.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;

            grid.Columns.AddRange(colLast, colFirst, colMiddle, colEmail, colRole, colActive);

            grid.CellPainting += Grid_CellPainting;
            grid.CellFormatting += Grid_CellFormatting;
            grid.CellClick += Grid_CellClick;
            grid.CellMouseClick += Grid_CellMouseClick;
            grid.CurrentCellDirtyStateChanged += Grid_CurrentCellDirtyStateChanged;
            grid.CellValueChanged += Grid_CellValueChanged;
            grid.EditingControlShowing += Grid_EditingControlShowing;
            grid.DataError += (s, e) => e.ThrowException = false;   // например, если у пользователя роль, которой нет в списке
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
            var user = grid.Rows[e.RowIndex].Tag as AdminUser;
            if (user != null && !user.IsActive)
                e.CellStyle.ForeColor = Theme.TextMuted;
        }

        // Тёмные поля редактирования
        void Grid_EditingControlShowing(object sender, DataGridViewEditingControlShowingEventArgs e)
        {
            e.CellStyle.BackColor = Theme.Card;
            e.CellStyle.ForeColor = Theme.TextMain;

            var cb = e.Control as ComboBox;
            if (cb != null)
            {
                cb.FlatStyle = FlatStyle.Flat;
                cb.BackColor = Theme.Card;
                cb.ForeColor = Theme.TextMain;
            }
        }

        // Один клик по ячейке начинает редактирование; у роли сразу раскрывается список
        void Grid_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.ColumnIndex == colActive.Index) return;

            grid.CurrentCell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            if (grid.BeginEdit(true))
            {
                var cb = grid.EditingControl as ComboBox;
                if (cb != null) cb.DroppedDown = true;
            }
        }

        // Выбор в списке ролей применяем сразу, а не при уходе из ячейки
        void Grid_CurrentCellDirtyStateChanged(object sender, EventArgs e)
        {
            if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewComboBoxCell)
                BeginInvoke(new Action(() => grid.EndEdit()));
        }

        // Значение ячейки изменилось (пользователь закончил редактирование): сохраняем строку
        async void Grid_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (suppress || e.RowIndex < 0) return;
            await SaveRowAsync(grid.Rows[e.RowIndex]);
        }

        // Клик по чекбоксу «Активна»
        async void Grid_CellMouseClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.RowIndex < 0 || e.ColumnIndex != colActive.Index) return;

            grid.EndEdit();   // если в этой строке что-то редактировалось, фиксируем

            var row = grid.Rows[e.RowIndex];
            var cell = row.Cells[colActive.Index];

            suppress = true;
            try { cell.Value = !Convert.ToBoolean(cell.Value); }
            finally { suppress = false; }

            await SaveRowAsync(row);
        }

        // ---------- Сохранение изменений строки на сервер ----------
        async Task SaveRowAsync(DataGridViewRow row)
        {
            // если по этой строке уже идёт сохранение, оно после завершения перепроверит строку само
            if (saving.Contains(row)) return;
            saving.Add(row);

            try
            {
                while (true)
                {
                    var saved = row.Tag as AdminUser;           // что сейчас в БД
                    if (saved == null || row.Index < 0) return;

                    try
                    {
                        AdminUser edited = ReadRow(row, saved); // что сейчас в таблице
                        if (SameData(saved, edited)) return;    // менять нечего

                        await api.UpdateUserAsync(edited);

                        row.Tag = edited;
                        if (row.Index >= 0) grid.InvalidateRow(row.Index);
                    }
                    catch (Exception ex)
                    {
                        if (row.Index >= 0) RevertRow(row, saved);   // возвращаем прежние значения
                        ShowError("Не удалось сохранить изменения", ex);
                        return;
                    }
                }
            }
            finally
            {
                saving.Remove(row);
            }
        }

        AdminUser ReadRow(DataGridViewRow row, AdminUser saved)
        {
            object roleValue = row.Cells[colRole.Index].Value;
            string middle = Clean(row.Cells[colMiddle.Index].Value);

            return new AdminUser
            {
                Id = saved.Id,
                LastName = Clean(row.Cells[colLast.Index].Value),
                FirstName = Clean(row.Cells[colFirst.Index].Value),
                MiddleName = middle.Length == 0 ? null : middle,
                Email = Clean(row.Cells[colEmail.Index].Value),
                Role = roleValue == null ? saved.Role : Convert.ToInt32(roleValue),
                IsActive = Convert.ToBoolean(row.Cells[colActive.Index].Value)
            };
        }

        void RevertRow(DataGridViewRow row, AdminUser saved)
        {
            suppress = true;
            try
            {
                row.Cells[colLast.Index].Value = saved.LastName;
                row.Cells[colFirst.Index].Value = saved.FirstName;
                row.Cells[colMiddle.Index].Value = saved.MiddleName;
                row.Cells[colEmail.Index].Value = saved.Email;
                row.Cells[colRole.Index].Value = saved.Role;
                row.Cells[colActive.Index].Value = saved.IsActive;
            }
            finally
            {
                suppress = false;
            }
            grid.InvalidateRow(row.Index);
        }

        static string Clean(object value)
        {
            return (Convert.ToString(value) ?? "").Trim();
        }

        static bool SameData(AdminUser a, AdminUser b)
        {
            return Clean(a.LastName) == Clean(b.LastName)
                && Clean(a.FirstName) == Clean(b.FirstName)
                && Clean(a.MiddleName) == Clean(b.MiddleName)
                && Clean(a.Email) == Clean(b.Email)
                && a.Role == b.Role
                && a.IsActive == b.IsActive;
        }

        // ---------- Загрузка пользователей с сервера ----------
        async Task LoadUsersAsync()
        {
            try
            {
                List<AdminUser> users = await api.GetAdminUsersAsync();

                grid.CancelEdit();
                grid.CurrentCell = null;

                suppress = true;
                try
                {
                    grid.Rows.Clear();
                    foreach (var u in users)
                    {
                        int i = grid.Rows.Add(u.LastName, u.FirstName, u.MiddleName, u.Email, u.Role, u.IsActive);
                        grid.Rows[i].Tag = u;
                    }
                }
                finally
                {
                    suppress = false;
                }
            }
            catch (Exception ex)
            {
                ShowError("Не удалось загрузить пользователей", ex);
            }
        }

        // ---------- Мелкие помощники ----------
        static void ShowError(string title, Exception ex)
        {
            string text = ex is System.Net.Http.HttpRequestException
                ? "Не удалось связаться с сервером"
                : ex.Message;
            ThemedMessageBox.Show(text, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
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