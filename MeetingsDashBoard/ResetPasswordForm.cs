using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Isopoh.Cryptography.Argon2;

namespace MeetingsDashBoard
{
    //  Хеширование пароля на стороне клиента
    static class ClientHasher
    {
        public static string Argon2Hash(string password)
        {
            //        время 3 прохода, память 64 МБ, 1 поток,           длина хеша 32 байта
            return Argon2.Hash(password, 3, 65536, 1, Argon2Type.HybridAddressing, 32);
        }
    }

    class HintInput : RoundedInput
    {
        readonly Label hint;

        public HintInput(bool password, string hintText) : base(password)
        {
            hint = new Label
            {
                Text = hintText,
                ForeColor = ColorTranslator.FromHtml("#7A6DA3"),
                BackColor = Theme.Card,
                Font = Box.Font,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.IBeam
            };
            hint.Click += (s, e) => Box.Focus();   // клик по подсказке ставит курсор в поле
            Controls.Add(hint);
            hint.BringToFront();

            Box.TextChanged += (s, e) => hint.Visible = Box.TextLength == 0;
            PlaceHint();
        }

        void PlaceHint()
        {
            if (hint == null) return;   
            hint.Location = new Point(Box.Left + 2, Box.Top);
            hint.Size = new Size(Math.Max(10, Box.Width - 2), Box.Height);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            PlaceHint();
        }
    }

    public class ResetPasswordForm : Form
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        readonly ApiService api = new ApiService();

        RoundedInput inEmail;     
        RoundedInput inPass;        
        RoundedInput inRepeat;
        HintInput inToken;
        CheckBox chkShow;
        RoundedButton btnSave;
        Label lblError;

        // email: подставляется в поле почты (например, то, что уже введено на форме входа)
        public ResetPasswordForm(string email)
        {
            Text = "Восстановление пароля";
            ClientSize = new Size(480, 640);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 10f);

            BuildUi();
            inEmail.Box.Text = email ?? "";
        }

        // Тёмный заголовок 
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
                Text = "Восстановление пароля",
                ForeColor = Theme.TextMain,
                Font = new Font("Segoe UI Semibold", 20f),
                AutoSize = false,
                Size = new Size(W, 40),
                Location = new Point(X, 24)
            });
            Controls.Add(new Label
            {
                Text = "Введите почту, новый пароль и токен восстановления",
                ForeColor = Theme.TextMuted,
                AutoSize = false,
                Size = new Size(W, 22),
                Location = new Point(X, 66)
            });

            // почта
            Controls.Add(Caption("ПОЧТА", X, 108));
            inEmail = new RoundedInput(false) { Location = new Point(X, 130), Size = new Size(W, 46) };
            inEmail.Box.MaxLength = 255;
            Controls.Add(inEmail);

            //  пароли --------
            Controls.Add(Caption("НОВЫЙ ПАРОЛЬ (МИНИМУМ 8 СИМВОЛОВ)", X, 194));
            inPass = new RoundedInput(true) { Location = new Point(X, 216), Size = new Size(W, 46) };
            inPass.Box.MaxLength = 128;
            Controls.Add(inPass);

            Controls.Add(Caption("ПОВТОРИТЕ НОВЫЙ ПАРОЛЬ", X, 280));
            inRepeat = new RoundedInput(true) { Location = new Point(X, 302), Size = new Size(W, 46) };
            inRepeat.Box.MaxLength = 128;
            Controls.Add(inRepeat);
            // ------
            //токен
            Controls.Add(Caption("ТОКЕН ВОССТАНОВЛЕНИЯ", X, 366));
            inToken = new HintInput(false, "Токен выдаёт разработчик") { Location = new Point(X, 388), Size = new Size(W, 46) };
            inToken.Box.MaxLength = 15;
            Controls.Add(inToken);

            chkShow = new CheckBox
            {
                Text = "Показать пароли",
                ForeColor = Theme.TextMuted,
                AutoSize = true,
                Cursor = Cursors.Hand,
                Location = new Point(X, 450)
            };
            chkShow.CheckedChanged += (s, e) =>
            {
                inPass.Box.UseSystemPasswordChar = !chkShow.Checked;
                inRepeat.Box.UseSystemPasswordChar = !chkShow.Checked;
            };
            Controls.Add(chkShow);

            btnSave = new RoundedButton
            {
                Text = "Восстановить пароль",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 11.5f),
                Location = new Point(X, 488),
                Size = new Size(W, 50)
            };
            btnSave.Click += BtnSave_Click;
            Controls.Add(btnSave);
            AcceptButton = btnSave;
            lblError = new Label
            {
                ForeColor = Theme.Error,
                AutoSize = false,
                Size = new Size(W, 40),
                Location = new Point(X, 548),
                TextAlign = ContentAlignment.MiddleCenter
            };
            Controls.Add(lblError);

            // отмена
            var cancel = new LinkLabel
            {
                Text = "Отмена",
                AutoSize = false,
                Size = new Size(W, 24),
                Location = new Point(X, 598),
                TextAlign = ContentAlignment.MiddleCenter,
                LinkColor = Theme.TextMuted,
                ActiveLinkColor = Color.White,
                VisitedLinkColor = Theme.TextMuted,
                LinkBehavior = LinkBehavior.HoverUnderline
            };
            cancel.LinkClicked += (s, e) => DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);
        }
        // асинхронный обработчик нажатия кнопки сохранить пароль
        async void BtnSave_Click(object sender, EventArgs e)
        {
            ShowError("");
            string email = inEmail.Box.Text.Trim();
            string pass = inPass.Box.Text;
            string repeat = inRepeat.Box.Text;
            string token = inToken.Box.Text.Trim();

            // проверяем на месте (сервер проверит всё ещё раз(на всякий случай))
            if (email.Length == 0) { ShowError("Введите почту"); return; }
            if (!Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) { ShowError("Некорректная почта"); return; }
            if (pass.Length < 8) { ShowError("Пароль должен быть не короче 8 символов"); return; }
            if (pass != repeat) { ShowError("Пароли не совпадают"); return; }
            if (token.Length == 0) { ShowError("Введите токен восстановления"); return; }
            if (!Regex.IsMatch(token, "^[A-Za-z0-9]{15}$")) { ShowError("Токен состоит из 15 латинских букв и цифр"); return; }

            btnSave.Enabled = false;
            try
            {
                btnSave.Text = "Проверяем токен...";
                await api.CheckTokenAsync(token);

                btnSave.Text = "Защищаем пароль...";
                string hash = await Task.Run(() => ClientHasher.Argon2Hash(pass));

                btnSave.Text = "Сохраняем...";
                await api.ChangePasswordAsync(email, token, hash);

                ThemedMessageBox.Show("Пароль изменён. Теперь войдите с новым паролем.", "Планёр",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                ShowError(ApiService.ErrorText(ex));
            }
            finally
            {
                btnSave.Text = "Восстановить пароль";
                btnSave.Enabled = true;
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