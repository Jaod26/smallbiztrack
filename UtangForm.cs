using SmallBizTrackG4.Models;
using SmallBizTrackG4.Services;

namespace SmallBizTrackG4.UI
{
    /// <summary>The utang (credit) list: customers, balances, history, payments.</summary>
    public class UtangForm : Form
    {
        private readonly StoreService _svc;
        private readonly DataGridView _gridCustomers = Ui.MakeGrid();
        private readonly DataGridView _gridHistory = Ui.MakeGrid();
        private readonly TextBox _txtSearch = new() { Dock = DockStyle.Fill, PlaceholderText = "Search customer name or phone..." };
        private readonly Label _lblTotal = new() { AutoSize = true, Font = new Font("Segoe UI", 12F, FontStyle.Bold), ForeColor = Ui.Danger, Margin = new Padding(10, 8, 3, 3) };
        private readonly GroupBox _historyBox = new() { Text = "History", Dock = DockStyle.Fill };

        public UtangForm(StoreService svc)
        {
            _svc = svc;
            Text = "Utang List";
            Font = Ui.BaseFont;
            Size = new Size(1050, 660);
            MinimumSize = new Size(900, 520);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(243, 244, 246);

            _gridCustomers.Columns.Add(Ui.Col("Customer", null, 2f));
            _gridCustomers.Columns.Add(Ui.Col("Phone", null, 1.2f));
            _gridCustomers.Columns.Add(Ui.Col("Balance (Utang)", null, 1.2f, true));
            _gridCustomers.SelectionChanged += (_, _) => LoadHistory();
            _gridCustomers.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) ReceivePayment(); };

            _gridHistory.Columns.Add(Ui.Col("Date", null, 1.4f));
            _gridHistory.Columns.Add(Ui.Col("Description", null, 2.2f));
            _gridHistory.Columns.Add(Ui.Col("Amount", null, 1f, true));
            _gridHistory.Columns.Add(Ui.Col("Balance", null, 1f, true));

            _txtSearch.TextChanged += (_, _) => LoadCustomers();

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(6) };
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.Controls.Add(_txtSearch, 0, 0);
            left.Controls.Add(_gridCustomers, 0, 1);
            var leftBox = new GroupBox { Text = "Customers (double-click to receive payment)", Dock = DockStyle.Fill };
            leftBox.Controls.Add(left);

            var historyInner = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6) };
            historyInner.Controls.Add(_gridHistory);
            _historyBox.Controls.Add(historyInner);

            var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            split.Controls.Add(leftBox, 0, 0);
            split.Controls.Add(_historyBox, 1, 0);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            buttons.Controls.Add(Ui.MakeButton("Add Customer", (_, _) => AddCustomer(), 130, primary: true));
            buttons.Controls.Add(Ui.MakeButton("Edit", (_, _) => EditCustomer(), 80));
            buttons.Controls.Add(Ui.MakeButton("Delete", (_, _) => DeleteCustomer(), 80, danger: true));
            buttons.Controls.Add(Ui.MakeButton("Receive Payment", (_, _) => ReceivePayment(), 150));
            buttons.Controls.Add(Ui.MakeButton("Add Utang", (_, _) => AddUtang(), 100));
            buttons.Controls.Add(_lblTotal);

            var close = Ui.MakeButton("Close", (_, _) => Close(), 90);
            close.Anchor = AnchorStyles.Right;
            var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.Controls.Add(buttons, 0, 0);
            bottom.Controls.Add(close, 1, 0);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(10) };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(split, 0, 0);
            root.Controls.Add(bottom, 0, 1);
            Controls.Add(root);

            Load += (_, _) => LoadCustomers();
        }

        // ------------------------------------------------------------------ data
        private void LoadCustomers(int? selectId = null)
        {
            Ui.Guard(() =>
            {
                int? keep = selectId ?? (_gridCustomers.CurrentRow?.Tag as int?);
                _gridCustomers.Rows.Clear();
                foreach (Customer c in _svc.GetCustomers(_txtSearch.Text)
                                           .OrderByDescending(x => x.Balance).ThenBy(x => x.Name))
                {
                    int i = _gridCustomers.Rows.Add(c.Name, c.Phone, c.Balance.ToString("N2"));
                    DataGridViewRow row = _gridCustomers.Rows[i];
                    row.Tag = c.Id;
                    if (c.Balance > 0) row.Cells[2].Style.ForeColor = Ui.Danger;
                    else row.Cells[2].Style.ForeColor = Ui.Success;
                    if (keep == c.Id) { row.Selected = true; _gridCustomers.CurrentCell = row.Cells[0]; }
                }
                _lblTotal.Text = "Total utang: " + Ui.Peso(_svc.GetTotalUtang());
                LoadHistory();
            });
        }

        private void LoadHistory()
        {
            _gridHistory.Rows.Clear();
            int? id = SelectedId();
            if (id == null) { _historyBox.Text = "History"; return; }

            try
            {
                Customer c = _svc.GetCustomer(id.Value);
                _historyBox.Text = $"History - {c.Name}  (balance {c.Balance:N2})";
                decimal running = 0;
                foreach (DebtEntry e in c.Entries.OrderBy(x => x.Date))
                {
                    running += e.Amount;
                    int i = _gridHistory.Rows.Add(e.Date.ToString("yyyy-MM-dd HH:mm"), e.Description,
                        (e.Amount > 0 ? "+" : "") + e.Amount.ToString("N2"), running.ToString("N2"));
                    _gridHistory.Rows[i].Cells[2].Style.ForeColor = e.Amount > 0 ? Ui.Danger : Ui.Success;
                }
                if (_gridHistory.Rows.Count > 0)
                    _gridHistory.FirstDisplayedScrollingRowIndex = _gridHistory.Rows.Count - 1;
            }
            catch (SmallBizException) { /* customer vanished; list will refresh */ }
        }

        private int? SelectedId() => _gridCustomers.CurrentRow?.Tag as int?;

        private bool RequireSelection(out int id)
        {
            int? sel = SelectedId();
            id = sel ?? 0;
            if (sel == null) Ui.Info("Please select a customer first.");
            return sel != null;
        }

        // ------------------------------------------------------------------ actions
        private void AddCustomer()
        {
            using var dlg = new CustomerEditDialog(_svc, null);
            if (dlg.ShowDialog(this) == DialogResult.OK) LoadCustomers(dlg.SavedCustomerId);
        }

        private void EditCustomer()
        {
            if (!RequireSelection(out int id)) return;
            try
            {
                Customer c = _svc.GetCustomer(id);
                using var dlg = new CustomerEditDialog(_svc, c);
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadCustomers(id);
            }
            catch (SmallBizException ex) { Ui.Error(ex.Message); LoadCustomers(); }
        }

        private void DeleteCustomer()
        {
            if (!RequireSelection(out int id)) return;
            try
            {
                Customer c = _svc.GetCustomer(id);
                if (c.Balance > 0)
                {
                    Ui.Warn($"{c.Name} still owes {Ui.Peso(c.Balance)}.\n\nReceive the payment first, then delete the customer.");
                    return;
                }
                if (!Ui.Confirm($"Delete customer \"{c.Name}\"?", "Delete customer")) return;
                _svc.DeleteCustomer(id);
                LoadCustomers();
            }
            catch (SmallBizException ex) { Ui.Error(ex.Message); LoadCustomers(); }
        }

        private void ReceivePayment()
        {
            if (!RequireSelection(out int id)) return;
            try
            {
                Customer c = _svc.GetCustomer(id);
                if (c.Balance <= 0) { Ui.Info($"{c.Name} has no utang. Nothing to collect."); return; }

                string? input = Ui.Prompt(this, "Receive Payment",
                    $"{c.Name} owes {Ui.Peso(c.Balance)}.\nHow much is being paid?", c.Balance.ToString("0.00"));
                if (input == null) return;

                if (!Ui.TryParseMoney(input, out decimal amount))
                    throw new InvalidPaymentException("Please enter a valid amount.");

                _svc.ReceivePayment(id, amount);
                LoadCustomers(id);
                Customer after = _svc.GetCustomer(id);
                Ui.Info(after.Balance == 0
                    ? $"{c.Name} is now fully paid. Salamat!"
                    : $"Payment received. Remaining balance: {Ui.Peso(after.Balance)}");
            }
            catch (SmallBizException ex) { Ui.Error(ex.Message); LoadCustomers(); }
        }

        private void AddUtang()
        {
            if (!RequireSelection(out int id)) return;
            try
            {
                Customer c = _svc.GetCustomer(id);
                string? amountText = Ui.Prompt(this, "Add Utang", $"Amount to add to {c.Name}'s utang:");
                if (amountText == null) return;
                if (!Ui.TryParseMoney(amountText, out decimal amount))
                    throw new ValidationException("Please enter a valid amount.");

                string? note = Ui.Prompt(this, "Add Utang", "Note (optional, e.g. \"old notebook balance\"):");
                if (note == null) return;

                _svc.AddManualUtang(id, amount, note);
                LoadCustomers(id);
            }
            catch (SmallBizException ex) { Ui.Error(ex.Message); LoadCustomers(); }
        }
    }

    /// <summary>Add or edit a customer (name + phone).</summary>
    internal class CustomerEditDialog : Form
    {
        private readonly StoreService _svc;
        private readonly Customer? _existing;
        private readonly TextBox _txtName = new() { Left = 15, Top = 38, Width = 330 };
        private readonly TextBox _txtPhone = new() { Left = 15, Top = 98, Width = 330 };

        public int SavedCustomerId { get; private set; }

        public CustomerEditDialog(StoreService svc, Customer? existing)
        {
            _svc = svc;
            _existing = existing;

            Text = existing == null ? "Add Customer" : "Edit Customer";
            Font = Ui.BaseFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(365, 215);
            BackColor = Color.White;

            var ok = new Button { Text = "Save", Left = 160, Top = 150, Width = 90, Height = 36 };
            var cancel = new Button { Text = "Cancel", Left = 255, Top = 150, Width = 90, Height = 36, DialogResult = DialogResult.Cancel };
            ok.Click += (_, _) => Save();

            Controls.Add(new Label { Text = "Customer name:", Left = 15, Top = 14, AutoSize = true, Font = Ui.BoldFont });
            Controls.Add(new Label { Text = "Phone (optional):", Left = 15, Top = 74, AutoSize = true, Font = Ui.BoldFont });
            Controls.AddRange(new Control[] { _txtName, _txtPhone, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;

            if (existing != null) { _txtName.Text = existing.Name; _txtPhone.Text = existing.Phone; }
            Shown += (_, _) => { _txtName.Focus(); _txtName.SelectAll(); };
        }

        private void Save()
        {
            try
            {
                if (_existing == null)
                    SavedCustomerId = _svc.AddCustomer(_txtName.Text, _txtPhone.Text).Id;
                else
                {
                    _svc.UpdateCustomer(_existing.Id, _txtName.Text, _txtPhone.Text);
                    SavedCustomerId = _existing.Id;
                }
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (SmallBizException ex) { Ui.Error(ex.Message); }
        }
    }
}
