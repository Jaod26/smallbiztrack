using SmallBizTrackG4.Models;
using SmallBizTrackG4.Services;

namespace SmallBizTrackG4.UI
{
    /// <summary>Add / edit / delete / restock products and see stock levels.</summary>
    public class ProductsForm : Form
    {
        private readonly StoreService _svc;
        private readonly DataGridView _grid = Ui.MakeGrid();
        private readonly TextBox _txtSearch = new() { Dock = DockStyle.Fill, PlaceholderText = "Search name, category or ID..." };
        private readonly Label _lblCount = new() { AutoSize = true, Font = Ui.BoldFont, Margin = new Padding(10, 8, 3, 3) };

        public ProductsForm(StoreService svc)
        {
            _svc = svc;
            Text = "Products & Stocks";
            Font = Ui.BaseFont;
            Size = new Size(1000, 640);
            MinimumSize = new Size(860, 500);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(243, 244, 246);

            _grid.Columns.Add(Ui.Col("ID", null, 0.5f));
            _grid.Columns.Add(Ui.Col("Name", null, 2.2f));
            _grid.Columns.Add(Ui.Col("Category", null, 1.4f));
            _grid.Columns.Add(Ui.Col("Buy Price", null, 0.9f, true));
            _grid.Columns.Add(Ui.Col("Sell Price", null, 0.9f, true));
            _grid.Columns.Add(Ui.Col("Stock", null, 0.7f, true));
            _grid.Columns.Add(Ui.Col("Low-Stock Level", null, 0.9f, true));
            _grid.Columns.Add(Ui.Col("Status", null, 0.9f));
            _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditSelected(); };

            _txtSearch.TextChanged += (_, _) => LoadData();

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            buttons.Controls.Add(Ui.MakeButton("Add Product", (_, _) => AddProduct(), 120, primary: true));
            buttons.Controls.Add(Ui.MakeButton("Edit", (_, _) => EditSelected(), 90));
            buttons.Controls.Add(Ui.MakeButton("Restock", (_, _) => RestockSelected(), 100));
            buttons.Controls.Add(Ui.MakeButton("Delete", (_, _) => DeleteSelected(), 90, danger: true));
            buttons.Controls.Add(_lblCount);

            var close = Ui.MakeButton("Close", (_, _) => Close(), 90);
            close.Anchor = AnchorStyles.Right;

            var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.Controls.Add(buttons, 0, 0);
            bottom.Controls.Add(close, 1, 0);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(10) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(_txtSearch, 0, 0);
            root.Controls.Add(_grid, 0, 1);
            root.Controls.Add(bottom, 0, 2);
            Controls.Add(root);

            Load += (_, _) => LoadData();
        }

        private void LoadData(int? selectId = null)
        {
            Ui.Guard(() =>
            {
                int? keep = selectId ?? (_grid.CurrentRow?.Tag as int?);
                _grid.Rows.Clear();
                List<Product> list = _svc.GetProducts(_txtSearch.Text);
                foreach (Product p in list)
                {
                    string status = p.Stock == 0 ? "OUT OF STOCK" : p.IsLowStock ? "LOW STOCK" : "OK";
                    int i = _grid.Rows.Add(p.Id, p.Name, p.Category, p.BuyPrice.ToString("N2"),
                                           p.SellPrice.ToString("N2"), p.Stock, p.ReorderLevel, status);
                    DataGridViewRow row = _grid.Rows[i];
                    row.Tag = p.Id;
                    if (p.Stock == 0) { row.DefaultCellStyle.BackColor = Color.FromArgb(229, 231, 235); row.DefaultCellStyle.ForeColor = Color.DimGray; }
                    else if (p.IsLowStock) row.DefaultCellStyle.BackColor = Ui.LowStockBack;
                    if (keep == p.Id) { row.Selected = true; _grid.CurrentCell = row.Cells[1]; }
                }
                _lblCount.Text = $"{list.Count} product(s), {list.Count(p => p.IsLowStock)} low/out of stock";
            });
        }

        private int? SelectedId() => _grid.CurrentRow?.Tag as int?;

        private bool RequireSelection(out int id)
        {
            int? sel = SelectedId();
            id = sel ?? 0;
            if (sel == null) Ui.Info("Please select a product first.");
            return sel != null;
        }

        private void AddProduct()
        {
            using var dlg = new ProductEditDialog(_svc, null);
            if (dlg.ShowDialog(this) == DialogResult.OK) LoadData(dlg.SavedProductId);
        }

        private void EditSelected()
        {
            if (!RequireSelection(out int id)) return;
            try
            {
                Product p = _svc.GetProduct(id);
                using var dlg = new ProductEditDialog(_svc, p);
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadData(id);
            }
            catch (SmallBizException ex) { Ui.Error(ex.Message); LoadData(); }
        }

        private void RestockSelected()
        {
            if (!RequireSelection(out int id)) return;
            try
            {
                Product p = _svc.GetProduct(id);
                using var dlg = new RestockDialog(_svc, p);
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadData(id);
            }
            catch (SmallBizException ex) { Ui.Error(ex.Message); LoadData(); }
        }

        private void DeleteSelected()
        {
            if (!RequireSelection(out int id)) return;
            try
            {
                Product p = _svc.GetProduct(id);
                if (!Ui.Confirm($"Delete \"{p.Name}\" ({p.Stock} in stock)?\n\nPast sales reports will keep their history.",
                                "Delete product"))
                    return;
                _svc.DeleteProduct(id);
                LoadData();
            }
            catch (SmallBizException ex) { Ui.Error(ex.Message); LoadData(); }
        }
    }

    /// <summary>Add a new product, or edit an existing one when 'existing' is given.</summary>
    internal class ProductEditDialog : Form
    {
        private readonly StoreService _svc;
        private readonly Product? _existing;

        private readonly TextBox _txtName = new() { Width = 260 };
        private readonly ComboBox _cboCategory = new() { Width = 260, DropDownStyle = ComboBoxStyle.DropDown };
        private readonly TextBox _txtBuy = new() { Width = 110, TextAlign = HorizontalAlignment.Right };
        private readonly TextBox _txtSell = new() { Width = 110, TextAlign = HorizontalAlignment.Right };
        private readonly NumericUpDown _nudStock = new() { Width = 110, Maximum = 1000000 };
        private readonly NumericUpDown _nudReorder = new() { Width = 110, Maximum = 100000, Value = 10 };

        public int SavedProductId { get; private set; }

        public ProductEditDialog(StoreService svc, Product? existing)
        {
            _svc = svc;
            _existing = existing;

            Text = existing == null ? "Add Product" : "Edit Product";
            Font = Ui.BaseFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(440, 400);
            BackColor = Color.White;

            _cboCategory.Items.AddRange(_svc.GetCategories().Cast<object>().ToArray());

            var table = new TableLayoutPanel { Left = 15, Top = 15, Width = 410, AutoSize = true, ColumnCount = 2 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            void Row(string label, Control c)
            {
                int r = table.RowCount++;
                table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                table.Controls.Add(Ui.MakeLabel(label, true), 0, r);
                c.Margin = new Padding(3, 5, 3, 5);
                table.Controls.Add(c, 1, r);
            }

            Row("Product name:", _txtName);
            Row("Category:", _cboCategory);
            Row("Buying price (₱):", _txtBuy);

            var sellPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            sellPanel.Controls.Add(_txtSell);
            sellPanel.Controls.Add(Ui.MakeButton("+20%", (_, _) => SuggestSellPrice(), 60));
            Row("Selling price (₱):", sellPanel);

            Row("Stock on hand:", _nudStock);
            Row("Low-stock warning at:", _nudReorder);

            var hint = new Label
            {
                Text = "Tip: click \"+20%\" to set the selling price to buying price + 20%.",
                ForeColor = Color.Gray, AutoSize = false, Left = 15, Top = 300, Width = 410, Height = 36
            };

            var ok = new Button { Text = "Save", Left = 240, Top = 345, Width = 90, Height = 36 };
            var cancel = new Button { Text = "Cancel", Left = 335, Top = 345, Width = 90, Height = 36, DialogResult = DialogResult.Cancel };
            ok.Click += (_, _) => Save();
            Controls.AddRange(new Control[] { table, hint, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;

            if (existing != null)
            {
                _txtName.Text = existing.Name;
                _cboCategory.Text = existing.Category;
                _txtBuy.Text = existing.BuyPrice.ToString("0.00");
                _txtSell.Text = existing.SellPrice.ToString("0.00");
                _nudStock.Value = Math.Min(existing.Stock, (int)_nudStock.Maximum);
                _nudReorder.Value = Math.Min(existing.ReorderLevel, (int)_nudReorder.Maximum);
            }
            else if (_cboCategory.Items.Count > 0) _cboCategory.SelectedIndex = 0;

            Shown += (_, _) => _txtName.Focus();
        }

        private void SuggestSellPrice()
        {
            if (!Ui.TryParseMoney(_txtBuy.Text, out decimal buy) || buy < 0)
            {
                Ui.Warn("Enter a valid buying price first.");
                return;
            }
            _txtSell.Text = Math.Round(buy * 1.2m, 2).ToString("0.00");
        }

        private void Save()
        {
            if (!Ui.TryParseMoney(_txtBuy.Text, out decimal buy))
            {
                Ui.Error("Buying price is not a valid number.");
                _txtBuy.Focus();
                return;
            }
            if (!Ui.TryParseMoney(_txtSell.Text, out decimal sell))
            {
                Ui.Error("Selling price is not a valid number.");
                _txtSell.Focus();
                return;
            }
            if (sell < buy && !Ui.Confirm("The selling price is LOWER than the buying price (you will lose money).\n\nSave anyway?"))
                return;

            try
            {
                string name = _txtName.Text, category = _cboCategory.Text;
                int stock = (int)_nudStock.Value, reorder = (int)_nudReorder.Value;

                if (_existing == null)
                    SavedProductId = _svc.AddProduct(name, category, buy, sell, stock, reorder).Id;
                else
                {
                    _svc.UpdateProduct(_existing.Id, name, category, buy, sell, stock, reorder);
                    SavedProductId = _existing.Id;
                }
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (SmallBizException ex) { Ui.Error(ex.Message); }
            catch (Exception ex) { Ui.Error("Unexpected error:\n" + ex.Message); }
        }
    }

    /// <summary>Add stock to a product; optionally update the buying/selling price.</summary>
    internal class RestockDialog : Form
    {
        private readonly StoreService _svc;
        private readonly Product _product;
        private readonly NumericUpDown _nudQty = new() { Minimum = 1, Maximum = 1000000, Value = 1, Width = 110 };
        private readonly TextBox _txtBuy = new() { Width = 110, TextAlign = HorizontalAlignment.Right };
        private readonly TextBox _txtSell = new() { Width = 110, TextAlign = HorizontalAlignment.Right };

        public RestockDialog(StoreService svc, Product product)
        {
            _svc = svc;
            _product = product;

            Text = "Restock - " + product.Name;
            Font = Ui.BaseFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(420, 290);
            BackColor = Color.White;

            var info = new Label
            {
                Text = $"{product.Name}\nCurrent stock: {product.Stock}",
                Left = 15, Top = 12, Width = 390, Height = 48, Font = Ui.BoldFont
            };

            var table = new TableLayoutPanel { Left = 15, Top = 65, Width = 390, AutoSize = true, ColumnCount = 2 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            void Row(string label, Control c)
            {
                int r = table.RowCount++;
                table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                table.Controls.Add(Ui.MakeLabel(label, true), 0, r);
                c.Margin = new Padding(3, 5, 3, 5);
                table.Controls.Add(c, 1, r);
            }
            Row("Quantity to add:", _nudQty);
            Row("Buying price (₱):", _txtBuy);
            Row("Selling price (₱):", _txtSell);
            _txtBuy.Text = product.BuyPrice.ToString("0.00");
            _txtSell.Text = product.SellPrice.ToString("0.00");

            var hint = new Label
            {
                Text = "Change the prices only if the supplier price changed.",
                ForeColor = Color.Gray, Left = 15, Top = 195, Width = 390, Height = 22
            };
            var ok = new Button { Text = "Add Stock", Left = 215, Top = 235, Width = 90, Height = 36 };
            var cancel = new Button { Text = "Cancel", Left = 315, Top = 235, Width = 90, Height = 36, DialogResult = DialogResult.Cancel };
            ok.Click += (_, _) => Save();
            Controls.AddRange(new Control[] { info, table, hint, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
            Shown += (_, _) => { _nudQty.Select(0, _nudQty.Text.Length); _nudQty.Focus(); };
        }

        private void Save()
        {
            if (!Ui.TryParseMoney(_txtBuy.Text, out decimal buy) || !Ui.TryParseMoney(_txtSell.Text, out decimal sell))
            {
                Ui.Error("Prices must be valid numbers.");
                return;
            }
            try
            {
                _svc.Restock(_product.Id, (int)_nudQty.Value,
                    buy != _product.BuyPrice ? (decimal?)buy : null,
                    sell != _product.SellPrice ? (decimal?)sell : null);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (SmallBizException ex) { Ui.Error(ex.Message); }
            catch (OverflowException) { Ui.Error("That quantity is too large."); }
        }
    }
}
