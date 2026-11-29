
using SmallBizTrackG4.Models;
using SmallBizTrackG4.Services;

namespace SmallBizTrackG4.UI
{
    /// <summary>Daily sales (pick a date) or monthly sales (pick a month range).</summary>
    public class ReportsForm : Form
    {
        private readonly StoreService _svc;
        private readonly bool _monthly;

        private readonly DateTimePicker _dtFrom = new() { Width = 140 };
        private readonly DateTimePicker _dtTo = new() { Width = 140 };
        private readonly DataGridView _grid = Ui.MakeGrid();
        private readonly Label _lblSummary = new() { Dock = DockStyle.Fill, Font = Ui.BaseFont, AutoSize = false };
        private readonly Button _btnExport;
        private readonly Label _lblExport = new() { AutoSize = true, Margin = new Padding(8, 10, 3, 3), ForeColor = Ui.Success };

        private List<ReportRow> _rows = new();
        private SalesSummary _summary = new(0, 0, 0, 0, 0, 0, 0);

        public ReportsForm(StoreService svc, bool monthly)
        {
            _svc = svc;
            _monthly = monthly;

            Text = monthly ? "Monthly Sales Report" : "Daily Sales Report";
            Font = Ui.BaseFont;
            Size = new Size(1000, 660);
            MinimumSize = new Size(860, 520);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(243, 244, 246);

            // ---- filter bar
            var filter = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
            if (monthly)
            {
                foreach (var dt in new[] { _dtFrom, _dtTo })
                {
                    dt.Format = DateTimePickerFormat.Custom;
                    dt.CustomFormat = "MMMM yyyy";
                    dt.ShowUpDown = true;
                }
                filter.Controls.Add(Ui.MakeLabel("From month:", true));
                filter.Controls.Add(_dtFrom);
                filter.Controls.Add(Ui.MakeLabel("To month:", true));
                filter.Controls.Add(_dtTo);
            }
            else
            {
                _dtFrom.Format = DateTimePickerFormat.Long;
                _dtFrom.Width = 230;
                filter.Controls.Add(Ui.MakeLabel("Date:", true));
                filter.Controls.Add(_dtFrom);
            }
            filter.Controls.Add(Ui.MakeButton("Show Report", (_, _) => LoadReport(), 120, primary: true));
            if (!monthly) filter.Controls.Add(Ui.MakeButton("Today", (_, _) => { _dtFrom.Value = DateTime.Today; LoadReport(); }, 80));

            // ---- grid
            _grid.Columns.Add(Ui.Col(monthly ? "Month" : "Date", null, 1f));
            _grid.Columns.Add(Ui.Col("Product ID", null, 0.8f));
            _grid.Columns.Add(Ui.Col("Product Name", null, 2f));
            _grid.Columns.Add(Ui.Col("Qty Sold", null, 0.8f, true));
            _grid.Columns.Add(Ui.Col("Total Sales", null, 1f, true));
            _grid.Columns.Add(Ui.Col("Total Cost", null, 1f, true));
            _grid.Columns.Add(Ui.Col("Profit", null, 1f, true));

            // ---- bottom
            _btnExport = Ui.MakeButton("Export CSV", (_, _) => ExportCsv(), 120);
            var close = Ui.MakeButton("Close", (_, _) => Close(), 90);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
            buttons.Controls.Add(_btnExport);
            buttons.Controls.Add(_lblExport);
            close.Anchor = AnchorStyles.Right;
            var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.Controls.Add(buttons, 0, 0);
            bottom.Controls.Add(close, 1, 0);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(10) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(filter, 0, 0);
            root.Controls.Add(_grid, 0, 1);
            root.Controls.Add(_lblSummary, 0, 2);
            root.Controls.Add(bottom, 0, 3);
            Controls.Add(root);

            Load += (_, _) => LoadReport();
        }

        private void LoadReport()
        {
            DateTime from, toExclusive;
            if (_monthly)
            {
                from = new DateTime(_dtFrom.Value.Year, _dtFrom.Value.Month, 1);
                DateTime lastMonth = new(_dtTo.Value.Year, _dtTo.Value.Month, 1);
                if (lastMonth < from)
                {
                    Ui.Warn("The END month is earlier than the START month.");
                    return;
                }
                // first moment AFTER the last day of the end month, so sales made any time on the last day are included
                toExclusive = lastMonth.AddMonths(1);
            }
            else
            {
                from = _dtFrom.Value.Date;
                toExclusive = from.AddDays(1);
            }

            Ui.Guard(() =>
            {
                _rows = _svc.GetSalesReport(from, toExclusive, _monthly);
                _summary = _svc.GetSummary(from, toExclusive);

                _grid.Rows.Clear();
                foreach (ReportRow r in _rows)
                    _grid.Rows.Add(r.Period, r.ProductId, r.ProductName, r.Quantity,
                                   r.Sales.ToString("N2"), r.Cost.ToString("N2"), r.Profit.ToString("N2"));

                int total = _grid.Rows.Add("TOTAL", "", "", _rows.Sum(r => r.Quantity),
                    _summary.TotalSales.ToString("N2"), _summary.TotalCost.ToString("N2"), _summary.Profit.ToString("N2"));
                _grid.Rows[total].DefaultCellStyle.Font = Ui.BoldFont;
                _grid.Rows[total].DefaultCellStyle.BackColor = Ui.PrimaryLight;

                Text = _monthly
                    ? $"Monthly Sales Report ({from:MMM yyyy} - {toExclusive.AddDays(-1):MMM yyyy})"
                    : $"Daily Sales Report ({from:MMMM d, yyyy})";

                _lblSummary.Text =
                    $"Transactions: {_summary.Transactions}      Total sales: {Ui.Peso(_summary.TotalSales)}      " +
                    $"Profit: {Ui.Peso(_summary.Profit)}\n" +
                    $"Cash sales: {Ui.Peso(_summary.CashSales)}      " +
                    $"Sold on utang (not yet collected): {Ui.Peso(_summary.UtangSales)}      " +
                    $"Utang payments received: {Ui.Peso(_summary.UtangCollected)}\n" +
                    $"Cash in hand from this period = cash sales + utang payments = " +
                    Ui.Peso(_summary.CashSales + _summary.UtangCollected);
                _lblExport.Text = "";
            });
        }

        // Runs the file writing on its own thread so the window never freezes.
        private void ExportCsv()
        {
            if (_rows.Count == 0) { Ui.Info("There is nothing to export for this period."); return; }

            using var dlg = new SaveFileDialog
            {
                Filter = "CSV file (*.csv)|*.csv",
                FileName = _monthly ? $"monthly-sales-{DateTime.Now:yyyyMMdd}.csv" : $"daily-sales-{_dtFrom.Value:yyyyMMdd}.csv"
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            string path = dlg.FileName;
            List<ReportRow> rows = _rows;           // immutable records, safe to hand to the thread
            SalesSummary summary = _summary;

            _btnExport.Enabled = false;
            _lblExport.ForeColor = Color.Gray;
            _lblExport.Text = "Exporting...";

            var worker = new Thread(() =>
            {
                string? error = null;
                try { ReportExporter.ExportCsv(path, rows, summary); }
                catch (SmallBizException ex) { error = ex.Message; }
                catch (Exception ex) { error = ex.Message; }

                try
                {
                    if (IsDisposed || !IsHandleCreated) return;
                    BeginInvoke(() =>
                    {
                        _btnExport.Enabled = true;
                        if (error == null) { _lblExport.ForeColor = Ui.Success; _lblExport.Text = "Saved: " + path; }
                        else { _lblExport.Text = ""; Ui.Error("Export failed:\n" + error); }
                    });
                }
                catch (InvalidOperationException) { /* window closed while exporting */ }

            })
            { IsBackground = true, Name = "CsvExport" };
            worker.Start();
        }
    }
}
