using System.ComponentModel;
using SmallBizTrackG4.Models;
using SmallBizTrackG4.Services;

namespace SmallBizTrackG4.UI
{
    /// <summary>The cashier screen: pick products, build a cart, take cash or put it on utang.</summary>
    public class PosForm : Form
    {
        private readonly StoreService _svc;
        private readonly BindingList<CartLine> _cart = new();      // generic, UI-aware collection

        private readonly TextBox _txtSearch = new() { Dock = DockStyle.Fill, PlaceholderText = "Search product name, category or ID..." };
        private readonly DataGridView _gridProducts = Ui.MakeGrid();
        private readonly NumericUpDown _nudQty = new() { Minimum = 1, Maximum = 9999, Value = 1, Width = 80, Font = Ui.BaseFont };

        private readonly DataGridView _gridCart = Ui.MakeGrid();
        private readonly Label _lblTotal = new()
        {
            Text = "TOTAL: ₱0.00", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight,
            Font = new Font("Segoe UI", 20F, FontStyle.Bold), ForeColor = Ui.Primary
        };

        private readonly ComboBox _cboPayment = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, Font = Ui.BaseFont };
        private readonly FlowLayoutPanel _pnlCash = new() { AutoSize = true, WrapContents = false };
        private readonly FlowLayoutPanel _pnlUtang = new() { AutoSize = true, WrapContents = false, Visible = false };
        private readonly TextBox _txtCash = new() { Width = 100, Font = Ui.BaseFont, TextAlign = HorizontalAlignment.Right };
        private readonly Label _lblChange = Ui.MakeLabel("Change: ₱0.00", true);
        private readonly ComboBox _cboCustomer = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230, Font = Ui.BaseFont };
        private readonly Label _lblStatus = new() { Dock = DockStyle.Fill, ForeColor = Ui.Danger, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };

        public PosForm(StoreService svc)
        {
            _svc = svc;
            Text = "Cashier - New Sale";
            Font = Ui.BaseFont;
            Size = new Size(1100, 700);
            MinimumSize = new Size(960, 620);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(243, 244, 246);

            BuildLayout();
            Load += (_, _) => { LoadProducts(); LoadCustomers(null); _txtSearch.Focus(); };
        }

        // ------------------------------------------------------------------ layout
        private void BuildLayout()
        {
            // ----- left: product picker
            _gridProducts.Columns.Add(Ui.Col("Product", null, 2.2f));
            _gridProducts.Columns.Add(Ui.Col("Category", null, 1.4f));
            _gridProducts.Columns.Add(Ui.Col("Price", null, 0.9f, true));
            _gridProducts.Columns.Add(Ui.Col("Stock", null, 0.7f, true));
            _gridProducts.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) AddSelectedToCart(); };
            _txtSearch.TextChanged += (_, _) => LoadProducts();
            _txtSearch.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter && _txtSearch.Text.Length > 0)
                {
                    AddSelectedToCart();
                    _txtSearch.Clear();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
                else if (e.KeyCode == Keys.Down && _gridProducts.Rows.Count > 0) { _gridProducts.Focus(); }
            };

            var addRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
            addRow.Controls.Add(Ui.MakeLabel("Qty:", true));
            addRow.Controls.Add(_nudQty);
            addRow.Controls.Add(Ui.MakeButton("Add to Cart  >>", (_, _) => AddSelectedToCart(), 150, primary: true));

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(_txtSearch, 0, 0);
            left.Controls.Add(_gridProducts, 0, 1);
            left.Controls.Add(addRow, 0, 2);
            var leftBox = new GroupBox { Text = "Products (double-click to add; type a name + Enter for quick add)", Dock = DockStyle.Fill };
            leftBox.Controls.Add(left);

            // ----- right: cart + payment
            _gridCart.AutoGenerateColumns = false;
            _gridCart.Columns.Add(Ui.Col("Item", nameof(CartLine.ProductName), 2.2f));
            _gridCart.Columns.Add(Ui.Col("Qty", nameof(CartLine.Quantity), 0.6f, true));
            _gridCart.Columns.Add(Ui.Col("Price", nameof(CartLine.UnitPrice), 0.9f, true, "N2"));
            _gridCart.Columns.Add(Ui.Col("Total", nameof(CartLine.LineTotal), 1f, true, "N2"));
            _gridCart.DataSource = _cart;
            _gridCart.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) ChangeQuantity(); };

            var cartButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
            cartButtons.Controls.Add(Ui.MakeButton("Change Qty", (_, _) => ChangeQuantity(), 110));
            cartButtons.Controls.Add(Ui.MakeButton("Remove Item", (_, _) => RemoveSelected(), 110));
            cartButtons.Controls.Add(Ui.MakeButton("Clear Cart", (_, _) => ClearCart(true), 100));

            // payment
            _cboPayment.Items.AddRange(new object[] { "Cash", "Utang" });
            _cboPayment.SelectedIndex = 0;
            _cboPayment.SelectedIndexChanged += (_, _) => UpdatePaymentUi();
            _txtCash.TextChanged += (_, _) => UpdateChange();

            _pnlCash.Controls.Add(Ui.MakeLabel("Cash received:", true));
            _pnlCash.Controls.Add(_txtCash);
            _pnlCash.Controls.Add(Ui.MakeButton("Exact", (_, _) =>
                _txtCash.Text = _cart.Sum(c => c.LineTotal).ToString("0.00"), 70));
            _pnlCash.Controls.Add(_lblChange);

            _pnlUtang.Controls.Add(Ui.MakeLabel("Customer:", true));
            _pnlUtang.Controls.Add(_cboCustomer);
            _pnlUtang.Controls.Add(Ui.MakeButton("+ New", (_, _) => AddCustomerQuick(), 70));

            var payRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            payRow.Controls.Add(Ui.MakeLabel("Payment:", true));
            payRow.Controls.Add(_cboPayment);
            payRow.Controls.Add(_pnlCash);
            payRow.Controls.Add(_pnlUtang);

            var checkout = Ui.MakeButton("CHECKOUT  (F5)", (_, _) => DoCheckout(), 200, primary: true);
            checkout.Height = 48;
            checkout.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            checkout.Dock = DockStyle.Right;
            KeyPreview = true;
            KeyDown += (_, e) => { if (e.KeyCode == Keys.F5) { DoCheckout(); e.Handled = true; } };

            var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, AutoSize = true };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.Controls.Add(_lblStatus, 0, 0);
            bottom.Controls.Add(checkout, 1, 0);

            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(8) };
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.Controls.Add(_gridCart, 0, 0);
            right.Controls.Add(cartButtons, 0, 1);
            right.Controls.Add(_lblTotal, 0, 2);
            right.Controls.Add(payRow, 0, 3);
            right.Controls.Add(bottom, 0, 4);
            var rightBox = new GroupBox { Text = "Cart", Dock = DockStyle.Fill };
            rightBox.Controls.Add(right);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(8) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            root.Controls.Add(leftBox, 0, 0);
            root.Controls.Add(rightBox, 1, 0);
            Controls.Add(root);
        }

        // ------------------------------------------------------------------ data
        private void LoadProducts()
        {
            Ui.Guard(() =>
            {
                int? keepId = _gridProducts.CurrentRow?.Tag as int?;
                _gridProducts.Rows.Clear();
                foreach (Product p in _svc.GetProducts(_txtSearch.Text))
                {
                    int i = _gridProducts.Rows.Add(p.Name, p.Category, p.SellPrice.ToString("N2"), p.Stock);
                    DataGridViewRow row = _gridProducts.Rows[i];
                    row.Tag = p.Id;
                    if (p.Stock == 0) row.DefaultCellStyle.ForeColor = Color.Gray;
                    else if (p.IsLowStock) row.DefaultCellStyle.BackColor = Ui.LowStockBack;
                    if (keepId == p.Id) row.Selected = true;
                }
            });
        }

        private void LoadCustomers(int? selectId)
        {
            Ui.Guard(() =>
            {
                _cboCustomer.Items.Clear();
                foreach (Customer c in _svc.GetCustomers())
                {
                    int idx = _cboCustomer.Items.Add(new Choice(c.Id, $"{c.Name}  (owes {c.Balance:N2})"));
                    if (selectId == c.Id) _cboCustomer.SelectedIndex = idx;
                }
            });
        }

        // ------------------------------------------------------------------ cart actions
        private void AddSelectedToCart()
        {
            if (_gridProducts.CurrentRow?.Tag is not int productId)
            {
                _lblStatus.Text = "Select a product first.";
                return;
            }

            try
            {
                int qty = (int)_nudQty.Value;
                Product p = _svc.GetProduct(productId);
                CartLine? existing = _cart.FirstOrDefault(c => c.ProductId == productId);
                int newQty = (existing?.Quantity ?? 0) + qty;

                _svc.EnsureStock(productId, newQty);        // throws InsufficientStockException

                if (existing == null)
                    _cart.Add(new CartLine { ProductId = p.Id, ProductName = p.Name, Quantity = qty, UnitPrice = p.SellPrice });
                else
                {
                    existing.Quantity = newQty;
                    _cart.ResetItem(_cart.IndexOf(existing));
                }

                _nudQty.Value = 1;
                _lblStatus.Text = "";
                UpdateTotals();
            }
            catch (InsufficientStockException ex) { _lblStatus.Text = ex.Message; }
            catch (SmallBizException ex) { Ui.Error(ex.Message); LoadProducts(); }
        }

        private CartLine? SelectedCartLine()
        {
            int i = _gridCart.CurrentRow?.Index ?? -1;
            return i >= 0 && i < _cart.Count ? _cart[i] : null;
        }

        private void ChangeQuantity()
        {
            CartLine? line = SelectedCartLine();
            if (line == null) return;

            string? input = Ui.Prompt(this, "Change Quantity", $"New quantity for {line.ProductName}:", line.Quantity.ToString());
            if (input == null) return;

            try
            {
                if (!int.TryParse(input, out int qty) || qty <= 0)
                    throw new ValidationException("Please enter a whole number of 1 or more.");
                _svc.EnsureStock(line.ProductId, qty);
                line.Quantity = qty;
                _cart.ResetItem(_cart.IndexOf(line));
                UpdateTotals();
            }
            catch (SmallBizException ex) { Ui.Error(ex.Message); }
        }

        private void RemoveSelected()
        {
            CartLine? line = SelectedCartLine();
            if (line == null) return;
            _cart.Remove(line);
            UpdateTotals();
        }

        private void ClearCart(bool ask)
        {
            if (_cart.Count == 0) return;
            if (ask && !Ui.Confirm("Remove all items from the cart?")) return;
            _cart.Clear();
            _txtCash.Clear();
            UpdateTotals();
        }

        // ------------------------------------------------------------------ totals / payment ui
        private decimal CartTotal() => _cart.Sum(c => c.LineTotal);

        private void UpdateTotals()
        {
            _lblTotal.Text = "TOTAL: " + Ui.Peso(CartTotal());
            UpdateChange();
        }

        private void UpdatePaymentUi()
        {
            bool cash = _cboPayment.SelectedIndex == 0;
            _pnlCash.Visible = cash;
            _pnlUtang.Visible = !cash;
            if (!cash) LoadCustomers((_cboCustomer.SelectedItem as Choice)?.Id);
        }

        private void UpdateChange()
        {
            if (Ui.TryParseMoney(_txtCash.Text, out decimal cash))
            {
                decimal change = cash - CartTotal();
                _lblChange.Text = change >= 0 ? "Change: " + Ui.Peso(change) : "Short: " + Ui.Peso(-change);
                _lblChange.ForeColor = change >= 0 ? Ui.Success : Ui.Danger;
            }
            else
            {
                _lblChange.Text = "Change: " + Ui.Peso(0);
                _lblChange.ForeColor = Color.Black;
            }
        }

        private void AddCustomerQuick()
        {
            using var dlg = new CustomerEditDialog(_svc, null);
            if (dlg.ShowDialog(this) == DialogResult.OK) LoadCustomers(dlg.SavedCustomerId);
        }

        // ------------------------------------------------------------------ checkout
        private void DoCheckout()
        {
            if (_cart.Count == 0) { _lblStatus.Text = "The cart is empty."; return; }

            PaymentType type = _cboPayment.SelectedIndex == 0 ? PaymentType.Cash : PaymentType.Utang;
            decimal tendered = 0;
            int? customerId = null;

            if (type == PaymentType.Cash)
            {
                if (!Ui.TryParseMoney(_txtCash.Text, out tendered))
                {
                    _lblStatus.Text = "Enter the cash received (numbers only).";
                    _txtCash.Focus();
                    return;
                }
            }
            else
            {
                customerId = (_cboCustomer.SelectedItem as Choice)?.Id;
                if (customerId == null)
                {
                    _lblStatus.Text = "Choose a customer for utang (or click + New).";
                    return;
                }
            }

            try
            {
                Sale sale = _svc.Checkout(_cart.ToList(), type, tendered, customerId);

                using (var receipt = new ReceiptForm(_svc.BuildReceipt(sale)))
                    receipt.ShowDialog(this);

                ClearCart(false);
                _lblStatus.Text = "";
                LoadProducts();
                LoadCustomers(null);
                _cboPayment.SelectedIndex = 0;
                _txtSearch.Clear();
                _txtSearch.Focus();
            }
            catch (InsufficientStockException ex)
            {
                _lblStatus.Text = ex.Message;
                Ui.Error(ex.Message + "\n\nPlease adjust the quantity in the cart.");
                LoadProducts();
            }
            catch (SmallBizException ex)
            {
                _lblStatus.Text = ex.Message;
                Ui.Error(ex.Message);
                LoadProducts();
            }
            catch (Exception ex)
            {
                Ui.Error("Unexpected error. The sale was NOT recorded.\n\n" + ex.Message);
            }
        }
    }

    /// <summary>Shows the receipt text in a monospace box.</summary>
    internal class ReceiptForm : Form
    {
        public ReceiptForm(string text)
        {
            Text = "Receipt";
            Size = new Size(430, 560);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;

            var box = new TextBox
            {
                Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, Text = text,
                Font = new Font("Consolas", 10F), BackColor = Color.White, ScrollBars = ScrollBars.Vertical
            };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            var close = new Button { Text = "Done (Enter)", Width = 130, Height = 34, DialogResult = DialogResult.OK };
            var copy = new Button { Text = "Copy", Width = 90, Height = 34 };
            copy.Click += (_, _) => { try { Clipboard.SetText(text); } catch (Exception) { /* clipboard busy */ } };
            buttons.Controls.Add(close);
            buttons.Controls.Add(copy);
            Controls.Add(box);
            Controls.Add(buttons);
            AcceptButton = close;
            CancelButton = close;
            Shown += (_, _) => { box.SelectionLength = 0; close.Focus(); };
        }
    }
}
