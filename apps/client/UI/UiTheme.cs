// =========================================================================
// [UI THEME] apps/client/UI/UiTheme.cs — QUY CHUAN MAU, FONT & CHONG TREO UI
// LUONG CHINH: ApplyFormBase, StyleButton/Grid/Log, RunActionAsync va RunOnUi.
// =========================================================================
using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Warehouse.Client.UI
{
    public enum StatusKind { Idle, Loading, Success, Error, Warning }

    public static class UiTheme
    {
        public static readonly Color PageBg = Color.FromArgb(247, 247, 248);       // #F7F7F8
        public static readonly Color CardBg = Color.White;                          // #FFFFFF
        public static readonly Color LogBg = Color.FromArgb(250, 250, 250);        // #FAFAFA
        public static readonly Color CardBorder = Color.FromArgb(230, 226, 228);    // #E6E2E4
        public static readonly Color InputBorder = Color.FromArgb(208, 203, 208);   // #D0CBD0

        public static readonly Color Accent = Color.FromArgb(122, 31, 61);          // #7A1F3D
        public static readonly Color AccentHover = Color.FromArgb(146, 39, 74);     // #92274A
        public static readonly Color AccentSoft = Color.FromArgb(248, 236, 240);    // #F8ECF0

        public static readonly Color TextPrimary = Color.FromArgb(31, 31, 35);      // #1F1F23
        public static readonly Color TextSecondary = Color.FromArgb(104, 104, 112); // #686870

        public static readonly Color Success = Color.FromArgb(27, 122, 67);         // #1B7A43
        public static readonly Color SuccessSoft = Color.FromArgb(232, 245, 237);
        public static readonly Color Error = Color.FromArgb(198, 40, 40);           // #C62828
        public static readonly Color ErrorSoft = Color.FromArgb(253, 236, 234);
        public static readonly Color Warning = Color.FromArgb(180, 83, 9);          // #B45309
        public static readonly Color WarningSoft = Color.FromArgb(254, 243, 199);

        public static readonly Font FontTitle = new("Segoe UI", 15.5f, FontStyle.Bold);
        public static readonly Font FontHeading = new("Segoe UI", 11f, FontStyle.Bold);
        public static readonly Font FontBody = new("Segoe UI", 9.5f, FontStyle.Regular);
        public static readonly Font FontButton = new("Segoe UI", 9.5f, FontStyle.Bold);
        public static readonly Font FontSmall = new("Segoe UI", 8.5f, FontStyle.Regular);
        public static readonly Font FontMono = new("Consolas", 9.5f, FontStyle.Regular);

        public static void ApplyFormBase(Form form, Size? minSize = null)
        {
            form.Font = FontBody;
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.BackColor = PageBg;
            form.ForeColor = TextPrimary;
            form.StartPosition = FormStartPosition.CenterScreen;
            if (minSize.HasValue) form.MinimumSize = minSize.Value;
        }

        public static void StyleCard(Panel panel, int padding = 16)
        {
            panel.BackColor = CardBg;
            panel.Padding = new Padding(padding);
            panel.Paint -= DrawCardBorder;
            panel.Paint += DrawCardBorder;
        }

        private static void DrawCardBorder(object? sender, PaintEventArgs e)
        {
            if (sender is not Control c) return;
            ControlPaint.DrawBorder(e.Graphics, c.ClientRectangle, CardBorder, ButtonBorderStyle.Solid);
        }

        public static void StylePrimaryButton(Button btn, int minWidth = 104, int height = 36, bool fillCell = false)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = AccentHover;
            btn.BackColor = Accent;
            btn.ForeColor = Color.White;
            ApplyButtonCommon(btn, minWidth, height, fillCell);
        }

        public static void StyleSecondaryButton(Button btn, int minWidth = 96, int height = 36, bool fillCell = false)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = InputBorder;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(242, 239, 241);
            btn.BackColor = CardBg;
            btn.ForeColor = TextPrimary;
            ApplyButtonCommon(btn, minWidth, height, fillCell);
        }

        public static void StyleDangerButton(Button btn, int minWidth = 96, int height = 36, bool fillCell = false)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Error;
            btn.FlatAppearance.MouseOverBackColor = ErrorSoft;
            btn.BackColor = CardBg;
            btn.ForeColor = Error;
            ApplyButtonCommon(btn, minWidth, height, fillCell);
        }

        private static void ApplyButtonCommon(Button btn, int minWidth, int height, bool fillCell)
        {
            btn.Font = FontButton;
            btn.UseMnemonic = false;
            btn.AutoEllipsis = false;
            btn.TextAlign = ContentAlignment.MiddleCenter;
            btn.MinimumSize = new Size(minWidth, height);
            btn.Cursor = Cursors.Hand;
            if (fillCell)
            {
                btn.AutoSize = false;
                btn.Dock = DockStyle.Fill;
                btn.Padding = new Padding(8, 0, 8, 0);
            }
            else
            {
                btn.AutoSize = true;
                btn.Padding = new Padding(14, 0, 14, 0);
            }
        }

        public static void StyleInput(Control ctrl)
        {
            ctrl.Font = FontBody;
            ctrl.ForeColor = TextPrimary;
            ctrl.BackColor = CardBg;
            if (ctrl is TextBox tb) tb.BorderStyle = BorderStyle.FixedSingle;
            else if (ctrl is NumericUpDown nud) nud.BorderStyle = BorderStyle.FixedSingle;
            else if (ctrl is ComboBox cb) cb.FlatStyle = FlatStyle.Flat;
        }

        public static void StyleLogBox(TextBoxBase logBox)
        {
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.BorderStyle = BorderStyle.FixedSingle;
            logBox.BackColor = LogBg;
            logBox.ForeColor = TextPrimary;
            logBox.Font = FontMono;
            if (logBox is TextBox tb) tb.ScrollBars = ScrollBars.Vertical;
            else if (logBox is RichTextBox rtb) rtb.ScrollBars = RichTextBoxScrollBars.Vertical;
        }

        public static void AppendLog(TextBoxBase logBox, string line)
        {
            RunOnUi(logBox, () =>
            {
                if (logBox.IsDisposed) return;
                if (logBox.TextLength > 0) logBox.AppendText(Environment.NewLine);
                logBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}");
                logBox.SelectionStart = logBox.TextLength;
                logBox.ScrollToCaret();
            });
        }

        public static void SetStatus(Label lbl, string message, StatusKind kind)
        {
            lbl.AutoSize = true;
            lbl.UseMnemonic = false;
            lbl.Font = FontSmall;
            lbl.Text = message;
            lbl.ForeColor = kind switch
            {
                StatusKind.Success => Success,
                StatusKind.Error => Error,
                StatusKind.Warning => Warning,
                StatusKind.Loading => Warning,
                _ => TextSecondary
            };
        }

        public static void StyleGrid(DataGridView dgv, bool allowEdit = false)
        {
            dgv.BackgroundColor = CardBg;
            dgv.BorderStyle = BorderStyle.None;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.GridColor = CardBorder;
            dgv.EnableHeadersVisualStyles = false;
            dgv.RowHeadersVisible = false;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.ReadOnly = !allowEdit;
            dgv.MultiSelect = false;
            dgv.SelectionMode = allowEdit
                ? DataGridViewSelectionMode.CellSelect
                : DataGridViewSelectionMode.FullRowSelect;
            if (allowEdit) dgv.EditMode = DataGridViewEditMode.EditOnEnter;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgv.RowTemplate.Height = 32;
            dgv.ColumnHeadersHeight = 36;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(242, 239, 241);
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = TextPrimary;
            dgv.ColumnHeadersDefaultCellStyle.Font = FontButton;
            dgv.DefaultCellStyle.Font = FontBody;
            dgv.DefaultCellStyle.ForeColor = TextPrimary;
            dgv.DefaultCellStyle.SelectionBackColor = AccentSoft;
            dgv.DefaultCellStyle.SelectionForeColor = TextPrimary;
        }

        public static async Task RunActionAsync(
            Button btn,
            string busyText,
            Label? statusLabel,
            Func<Task> work)
        {
            string originalText = btn.Text;
            btn.Enabled = false;
            btn.Text = busyText;
            if (statusLabel != null) SetStatus(statusLabel, busyText, StatusKind.Loading);

            try
            {
                await work();
            }
            catch (Exception ex)
            {
                if (statusLabel != null) SetStatus(statusLabel, $"Lỗi: {ex.Message}", StatusKind.Error);
            }
            finally
            {
                if (!btn.IsDisposed)
                {
                    btn.Text = originalText;
                    btn.Enabled = true;
                }
            }
        }

        private static readonly ConcurrentDictionary<Control, ConcurrentQueue<Action>> PendingQueues = new();

        public static void RunOnUi(Control host, Action action)
        {
            if (host.IsDisposed) return;

            if (!host.IsHandleCreated)
            {
                var queue = PendingQueues.GetOrAdd(host, h =>
                {
                    var q = new ConcurrentQueue<Action>();
                    h.HandleCreated += (_, _) => FlushQueue(h);
                    h.Disposed += (_, _) => PendingQueues.TryRemove(h, out _);
                    return q;
                });
                queue.Enqueue(action);
                return;
            }

            if (host.InvokeRequired)
                host.BeginInvoke(action);
            else
                action();
        }

        private static void FlushQueue(Control host)
        {
            if (!PendingQueues.TryRemove(host, out var queue)) return;
            while (queue.TryDequeue(out var act))
            {
                if (host.IsDisposed) break;
                host.BeginInvoke(act);
            }
        }
    }
}
