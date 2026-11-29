using System.Globalization;
using SmallBizTrackG4.Models;

namespace SmallBizTrackG4.UI
{
    /// <summary>Small helpers so every form looks and behaves the same.</summary>
    internal static class Ui
    {
        public static readonly Color Primary = Color.FromArgb(67, 56, 202);
        public static readonly Color PrimaryLight = Color.FromArgb(220, 220, 255);
        public static readonly Color Danger = Color.FromArgb(185, 28, 28);
        public static readonly Color Success = Color.FromArgb(21, 128, 61);
        public static readonly Color LowStockBack = Color.FromArgb(254, 226, 226);
        public static readonly Font BaseFont = new("Segoe UI", 10F);
        public static readonly Font BoldFont = new("Segoe UI", 10F, FontStyle.Bold);

        public static string Peso(decimal d) => "₱" + d.ToString("N2", CultureInfo.CurrentCulture);

        public static bool TryParseMoney(string? text, out decimal value)
        {
            text = (text ?? "").Replace("₱", "").Trim();
            return decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out value)
                   || decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
        }

        // ---- message boxes
        public static void Info(string msg, string title = "SmallBizTrack") =>
            MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Information);

        public static void Warn(string msg, string title = "SmallBizTrack") =>
            MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);

        public static void Error(string msg, string title = "Error") =>
            MessageBox.Show(msg, title, MessageBoxButtons.OK, MessageBoxIcon.Error);

        public static bool Confirm(string msg, string title = "Please confirm") =>
            MessageBox.Show(msg, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

        // ---- controls
        public static Label MakeLabel(string text, bool bold = false, ContentAlignment align = ContentAlignment.MiddleLeft) =>
            new()
            {
                Text = text,
                AutoSize = true,
                Font = bold ? BoldFont : BaseFont,
                TextAlign = align,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(3, 6, 3, 6)
            };

        public static Button MakeButton(string text, EventHandler onClick, int width = 120, bool primary = false, bool danger = false)
        {
            var b = new Button
            {
                Text = text,
                Width = width,
                Height = 36,
                Font = BaseFont,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(3),
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.LightGray;
            if (primary) { b.BackColor = Primary; b.ForeColor = Color.White; b.FlatAppearance.BorderColor = Primary; }
            else if (danger) { b.BackColor = Danger; b.ForeColor = Color.White; b.FlatAppearance.BorderColor = Danger; }
            else { b.BackColor = Color.White; b.ForeColor = Color.Black; }
            b.Click += onClick;
            return b;
        }

        public static DataGridView MakeGrid()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = BaseFont,
                EnableHeadersVisualStyles = false
            };
            g.ColumnHeadersDefaultCellStyle.BackColor = Primary;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.Font = BoldFont;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Primary;
            g.ColumnHeadersHeight = 34;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.RowTemplate.Height = 28;
            g.DefaultCellStyle.SelectionBackColor = PrimaryLight;
            g.DefaultCellStyle.SelectionForeColor = Color.Black;
            return g;
        }

        public static DataGridViewTextBoxColumn Col(string header, string? dataProperty = null,
                                                    float weight = 1f, bool rightAlign = false, string? format = null)
        {
            var c = new DataGridViewTextBoxColumn
            {
                HeaderText = header,
                DataPropertyName = dataProperty ?? "",
                FillWeight = weight * 100f,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            if (rightAlign) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            if (format != null) c.DefaultCellStyle.Format = format;
            return c;
        }

        /// <summary>Base for small pop-up dialogs.</summary>
        public static Form MakeDialog(string title, int width, int height)
        {
            return new Form
            {
                Text = title,
                Width = width,
                Height = height,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                Font = BaseFont,
                BackColor = Color.White
            };
        }

        /// <summary>One-line text prompt. Returns null if cancelled.</summary>
        public static string? Prompt(IWin32Window? owner, string title, string label, string defaultText = "")
        {
            using Form f = MakeDialog(title, 400, 175);
            var lbl = new Label { Text = label, Left = 15, Top = 15, Width = 355, Height = 40 };
            var txt = new TextBox { Left = 15, Top = 58, Width = 355, Text = defaultText };
            var ok = new Button { Text = "OK", Left = 195, Top = 95, Width = 85, Height = 32, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "Cancel", Left = 285, Top = 95, Width = 85, Height = 32, DialogResult = DialogResult.Cancel };
            f.Controls.AddRange(new Control[] { lbl, txt, ok, cancel });
            f.AcceptButton = ok;
            f.CancelButton = cancel;
            f.Shown += (_, _) => { txt.SelectAll(); txt.Focus(); };
            return f.ShowDialog(owner) == DialogResult.OK ? txt.Text : null;
        }

        /// <summary>Runs an action; any app error is shown to the user instead of crashing.</summary>
        public static void Guard(Action action)
        {
            try { action(); }
            catch (SmallBizException ex) { Error(ex.Message); }
            catch (Exception ex) { Error("Something unexpected went wrong:\n" + ex.Message); }
        }
    }

    /// <summary>Item for combo boxes (shows Text, remembers Id).</summary>
    internal sealed class Choice
    {
        public int Id { get; }
        public string Text { get; }
        public Choice(int id, string text) { Id = id; Text = text; }
        public override string ToString() => Text;
    }
}
