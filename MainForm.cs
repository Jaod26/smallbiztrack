using SmallBizTrackG4.Models;
using SmallBizTrackG4.Services;

namespace SmallBizTrackG4.UI
{
    public class MainForm : Form
    {
        private readonly StoreService _svc;
        private readonly AutoSaveWorker _autoSave;
        private readonly LowStockMonitor _monitor;

        private readonly Label _lblSales = new(), _lblProfit = new(), _lblUtang = new(), _lblLow = new();
        private readonly ListBox _lstActivity = new();
        private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 5000 };

        public MainForm(StoreService svc, AutoSaveWorker autoSave, LowStockMonitor monitor)
        {
            _svc = svc;
            _autoSave = autoSave;
            _monitor = monitor;

            Text = "SmallBizTrack - Sari-Sari Store";
            Font = Ui.BaseFont;
            MinimumSize = new Size(820, 640);
            Size = new Size(900, 700);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(243, 244, 246);

            BuildLayout();

            _svc.DataChanged += OnDataChanged;
            _monitor.LowStockChanged += OnLowStockChanged;      // raised on a worker thread!
            _autoSave.SaveFailed += OnSaveFailed;                // raised on a worker thread!
            _refreshTimer.Tick += (_, _) => RefreshDashboard();
            _refreshTimer.Start();
            Load += (_, _) => RefreshDashboard();
        }

        private void BuildLayout()
        {
            // ---------- header
            var header = new Panel { Dock = DockStyle.Top, Height = 84, BackColor = Ui.Primary };
            header.Controls.Add(new Label
            {
                Text = "SmallBizTrack",
                Font = new Font("Segoe UI", 22F, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(20, 8)
            });
            header.Controls.Add(new Label
            {
                Text = "Cashier, inventory and utang list for your sari-sari store",
                Font = new Font("Segoe UI", 10F, FontStyle.Italic),
                ForeColor = Ui.PrimaryLight,
                AutoSize = true,
                Location = new Point(24, 54)
            });

            // ---------- status bar
            var strip = new StatusStrip();
            strip.Items.Add(_status);
            _status.Text = "Ready";

            // ---------- dashboard cards
            var cards = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Padding = new Padding(10, 10, 10, 0)
            };
            for (int i = 0; i < 4; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            cards.Controls.Add(MakeCard("Today's Sales", _lblSales), 0, 0);
            cards.Controls.Add(MakeCard("Today's Profit", _lblProfit), 1, 0);
            cards.Controls.Add(MakeCard("Total Utang", _lblUtang), 2, 0);
            cards.Controls.Add(MakeCard("Low Stock Items", _lblLow), 3, 0);

            // ---------- navigation buttons
            var nav = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Padding = new Padding(10)
            };
            for (int i = 0; i < 3; i++) nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            for (int i = 0; i < 2; i++) nav.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

            nav.Controls.Add(NavButton("Cashier / New Sale", (_, _) => Open(new PosForm(_svc)), true), 0, 0);
            nav.Controls.Add(NavButton("Products && Stocks", (_, _) => Open(new ProductsForm(_svc))), 1, 0);
            nav.Controls.Add(NavButton("Utang List", (_, _) => Open(new UtangForm(_svc))), 2, 0);
            nav.Controls.Add(NavButton("Daily Sales", (_, _) => Open(new ReportsForm(_svc, monthly: false))), 0, 1);
            nav.Controls.Add(NavButton("Monthly Sales", (_, _) => Open(new ReportsForm(_svc, monthly: true))), 1, 1);
            nav.Controls.Add(NavButton("Exit", (_, _) => Close()), 2, 1);

            // ---------- recent activity
            _lstActivity.Dock = DockStyle.Fill;
            _lstActivity.Font = new Font("Consolas", 9F);
            _lstActivity.IntegralHeight = false;
            var activityBox = new GroupBox { Text = "Recent activity", Dock = DockStyle.Fill, Padding = new Padding(8) };
            activityBox.Controls.Add(_lstActivity);

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
            body.Controls.Add(cards, 0, 0);
            body.Controls.Add(nav, 0, 1);
            body.Controls.Add(activityBox, 0, 2);

            // body first (Fill), then header/strip (edges)
            Controls.Add(body);
            Controls.Add(strip);
            Controls.Add(header);
        }

        private static Panel MakeCard(string title, Label value)
        {
            var p = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(5) };
            var t = new Label
            {
                Text = title, Dock = DockStyle.Top, Height = 30, ForeColor = Color.Gray,
                Font = new Font("Segoe UI", 10F), Padding = new Padding(10, 8, 0, 0)
            };
            value.Dock = DockStyle.Fill;
            value.Font = new Font("Segoe UI", 18F, FontStyle.Bold);
            value.TextAlign = ContentAlignment.MiddleLeft;
            value.Padding = new Padding(10, 0, 0, 0);
            value.Text = "-";
            p.Controls.Add(value);
            p.Controls.Add(t);
            return p;
        }

        private static Button NavButton(string text, EventHandler click, bool primary = false)
        {
            var b = Ui.MakeButton(text, click, 100, primary);   // "&&" is shown as a single "&"
            b.Dock = DockStyle.Fill;
            b.Margin = new Padding(6);
            b.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
            b.Height = 60;
            return b;
        }

        private void Open(Form form)
        {
            using (form) form.ShowDialog(this);
            RefreshDashboard();
        }

        // ---------------------------------------------------------------- dashboard
        private void RefreshDashboard()
        {
            Ui.Guard(() =>
            {
                SalesSummary today = _svc.GetTodaySummary();
                _lblSales.Text = Ui.Peso(today.TotalSales);
                _lblProfit.Text = Ui.Peso(today.Profit);
                _lblUtang.Text = Ui.Peso(_svc.GetTotalUtang());

                _lstActivity.BeginUpdate();
                _lstActivity.Items.Clear();
                foreach (string line in _svc.GetRecentActivity()) _lstActivity.Items.Add(line);
                _lstActivity.EndUpdate();
            });
        }

        private void OnDataChanged()
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired) { SafeBeginInvoke(RefreshDashboard); return; }
            RefreshDashboard();
        }

        // Called from the LowStockMonitor THREAD -> must hop to the UI thread.
        private void OnLowStockChanged(IReadOnlyList<Product> low)
        {
            SafeBeginInvoke(() =>
            {
                _lblLow.Text = low.Count.ToString();
                _lblLow.ForeColor = low.Count > 0 ? Ui.Danger : Color.Black;
                _status.Text = low.Count == 0
                    ? "All products are well stocked."
                    : "Low stock: " + string.Join(", ", low.Take(6).Select(p => $"{p.Name} ({p.Stock})"))
                      + (low.Count > 6 ? $" +{low.Count - 6} more" : "");
            });
        }

        // Called from the AutoSave THREAD.
        private void OnSaveFailed(string message)
        {
            SafeBeginInvoke(() => _status.Text = "WARNING: auto-save failed - " + message.Replace("\n", " "));
        }

        private void SafeBeginInvoke(Action action)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke(action);
            }
            catch (InvalidOperationException) { /* form is closing */ }
        }

        // ---------------------------------------------------------------- closing
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel) return;

            // save first, while the workers are still running, so we can cancel the close if saving fails
            try { _svc.SaveIfDirty(); }
            catch (SmallBizException ex)
            {
                var answer = MessageBox.Show(
                    "Your latest changes could not be saved:\n\n" + ex.Message +
                    "\n\nQuit anyway and lose them?",
                    "Save failed", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (answer == DialogResult.No) { e.Cancel = true; return; }
            }

            _refreshTimer.Stop();
            _svc.DataChanged -= OnDataChanged;
            _monitor.LowStockChanged -= OnLowStockChanged;
            _autoSave.SaveFailed -= OnSaveFailed;
            _monitor.Dispose();
            try { _autoSave.Stop(); } catch (SmallBizException) { /* user already chose to quit */ }
        }
    }
}
