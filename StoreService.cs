using System.Globalization;
using System.Text;
using System.Text.Json;
using SmallBizTrackG4.Models;

namespace SmallBizTrackG4.Services
{
    /// <summary>
    /// All business rules live here (UI forms only call these methods).
    /// Thread-safe: every public method that touches data takes the same lock (_gate).
    /// Anything the UI gets back is a COPY (Clone) so background threads and the UI never share mutable objects.
    /// </summary>
    public class StoreService
    {
        public const string StoreName = "SmallBizTrack Sari-Sari Store";

        public static readonly string[] DefaultCategories =
        {
            "Canned Goods", "Beverages", "Personal Care", "Snacks", "Household",
            "Rice & Grains", "Condiments", "Load & Others"
        };

        private readonly object _gate = new();
        private readonly DataStore _store;
        private readonly ActivityLogger? _logger;

        // Generic repositories
        private readonly Repository<Product> _products = new();
        private readonly Repository<Customer> _customers = new();
        private readonly Repository<Sale> _sales = new();

        // Queue<T> - the last 50 things that happened (shown on the dashboard)
        private readonly Queue<string> _recent = new();
        private const int MaxRecent = 50;

        private volatile bool _dirty;

        /// <summary>Raised after any change (always on the thread that made the change).</summary>
        public event Action? DataChanged;

        public StoreService(DataStore store, ActivityLogger? logger = null)
        {
            _store = store;
            _logger = logger;
        }

        public string DataFilePath => _store.FilePath;

        // ------------------------------------------------------------------ persistence

        public void Load()
        {
            StoreData data = _store.Load();      // may throw DataStoreException
            lock (_gate)
            {
                _products.Load(data.Products, data.NextProductId);
                _customers.Load(data.Customers, data.NextCustomerId);
                _sales.Load(data.Sales, data.NextSaleId);
                _dirty = false;
            }
            Log($"Loaded {data.Products.Count} products, {data.Customers.Count} customers, {data.Sales.Count} sales.");
        }

        public string? LoadWarning => _store.LoadWarning;

        /// <summary>Writes the save file if something changed since the last save.</summary>
        public void SaveIfDirty()
        {
            string json;
            lock (_gate)
            {
                if (!_dirty) return;
                json = SerializeLocked();
                _dirty = false;
            }

            try { _store.Save(json); }
            catch (Exception)
            {
                _dirty = true;      // try again next time
                throw;
            }
        }

        private string SerializeLocked()
        {
            var data = new StoreData
            {
                Products = _products.GetAll(),
                Customers = _customers.GetAll(),
                Sales = _sales.GetAll(),
                NextProductId = _products.NextId,
                NextCustomerId = _customers.NextId,
                NextSaleId = _sales.NextId
            };
            return JsonSerializer.Serialize(data, DataStore.JsonOptions);
        }

        private void MarkDirty() => _dirty = true;
        private void RaiseChanged() => DataChanged?.Invoke();

        // ------------------------------------------------------------------ logging

        public void Log(string message)
        {
            string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}";
            lock (_recent)
            {
                _recent.Enqueue(line);
                while (_recent.Count > MaxRecent) _recent.Dequeue();
            }
            _logger?.Enqueue(line);
        }

        public List<string> GetRecentActivity()
        {
            lock (_recent) return _recent.Reverse().ToList();
        }

        // ------------------------------------------------------------------ products

        public List<Product> GetProducts(string filter = "")
        {
            filter = (filter ?? "").Trim();
            lock (_gate)
            {
                return _products.GetAll()
                    .Where(p => filter.Length == 0
                        || p.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                        || p.Category.Contains(filter, StringComparison.OrdinalIgnoreCase)
                        || p.Id.ToString().StartsWith(filter))
                    .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(p => p.Clone())
                    .ToList();
            }
        }

        public Product GetProduct(int id)
        {
            lock (_gate) return _products.GetById(id).Clone();
        }

        public List<Product> GetLowStockProducts()
        {
            lock (_gate)
                return _products.Find(p => p.IsLowStock)
                    .OrderBy(p => p.Stock).ThenBy(p => p.Name)
                    .Select(p => p.Clone()).ToList();
        }

        public List<string> GetCategories()
        {
            lock (_gate)
            {
                var set = new SortedSet<string>(DefaultCategories, StringComparer.OrdinalIgnoreCase);
                foreach (var p in _products.GetAll()) set.Add(p.Category);
                return set.ToList();
            }
        }

        public Product AddProduct(string name, string category, decimal buyPrice, decimal sellPrice,
                                  int stock, int reorderLevel)
        {
            Product created;
            lock (_gate)
            {
                name = ValidateProductFields(name, category, buyPrice, sellPrice, stock, reorderLevel);
                if (_products.Find(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Count > 0)
                    throw new DuplicateItemException("Product", name);

                created = _products.Add(new Product
                {
                    Name = name,
                    Category = category.Trim(),
                    BuyPrice = Math.Round(buyPrice, 2),
                    SellPrice = Math.Round(sellPrice, 2),
                    Stock = stock,
                    ReorderLevel = reorderLevel
                });
                MarkDirty();
                Log($"Added product #{created.Id} {created.Name} (stock {created.Stock}).");
                created = created.Clone();
            }
            RaiseChanged();
            return created;
        }

        public void UpdateProduct(int id, string name, string category, decimal buyPrice, decimal sellPrice,
                                  int stock, int reorderLevel)
        {
            lock (_gate)
            {
                name = ValidateProductFields(name, category, buyPrice, sellPrice, stock, reorderLevel);
                Product p = _products.GetById(id);

                if (_products.Find(x => x.Id != id &&
                        x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Count > 0)
                    throw new DuplicateItemException("Product", name);

                p.Name = name;
                p.Category = category.Trim();
                p.BuyPrice = Math.Round(buyPrice, 2);
                p.SellPrice = Math.Round(sellPrice, 2);
                p.Stock = stock;
                p.ReorderLevel = reorderLevel;
                MarkDirty();
                Log($"Edited product #{p.Id} {p.Name}.");
            }
            RaiseChanged();
        }

        public void DeleteProduct(int id)
        {
            lock (_gate)
            {
                Product p = _products.GetById(id);
                _products.Remove(id);
                MarkDirty();
                Log($"Deleted product #{id} {p.Name}.");
            }
            RaiseChanged();
        }

        /// <summary>Adds stock. Optionally updates the buying price (and keeps the same profit margin if asked).</summary>
        public void Restock(int id, int quantity, decimal? newBuyPrice = null, decimal? newSellPrice = null)
        {
            if (quantity <= 0) throw new ValidationException("Restock quantity must be at least 1.");
            if (newBuyPrice is < 0) throw new ValidationException("Buying price cannot be negative.");
            if (newSellPrice is <= 0) throw new ValidationException("Selling price must be more than 0.");

            lock (_gate)
            {
                Product p = _products.GetById(id);
                checked { p.Stock += quantity; }
                if (newBuyPrice.HasValue) p.BuyPrice = Math.Round(newBuyPrice.Value, 2);
                if (newSellPrice.HasValue) p.SellPrice = Math.Round(newSellPrice.Value, 2);
                MarkDirty();
                Log($"Restocked {p.Name} +{quantity} (now {p.Stock}).");
            }
            RaiseChanged();
        }

        private static string ValidateProductFields(string name, string category, decimal buy, decimal sell,
                                                    int stock, int reorder)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) throw new ValidationException("Product name is required.");
            if (name.Length > 60) throw new ValidationException("Product name is too long (max 60 characters).");
            if (string.IsNullOrWhiteSpace(category)) throw new ValidationException("Please choose a category.");
            if (buy < 0) throw new ValidationException("Buying price cannot be negative.");
            if (sell <= 0) throw new ValidationException("Selling price must be more than 0.");
            if (stock < 0) throw new ValidationException("Stock cannot be negative.");
            if (reorder < 0) throw new ValidationException("Low-stock level cannot be negative.");
            return name;
        }

        /// <summary>Throws InsufficientStockException if the requested quantity is more than the stock.</summary>
        public void EnsureStock(int productId, int quantity)
        {
            if (quantity <= 0) throw new ValidationException("Quantity must be at least 1.");
            lock (_gate)
            {
                Product p = _products.GetById(productId);
                if (quantity > p.Stock) throw new InsufficientStockException(p.Name, quantity, p.Stock);
            }
        }

        // ------------------------------------------------------------------ cashier / checkout

        /// <summary>
        /// Completes a sale in one atomic step: validates stock + payment, deducts stock,
        /// records the sale and (for utang) adds to the customer's balance.
        /// Nothing is changed if any check fails.
        /// </summary>
        public Sale Checkout(IReadOnlyCollection<CartLine> cart, PaymentType payment,
                             decimal amountTendered, int? customerId)
        {
            if (cart == null || cart.Count == 0) throw new ValidationException("The cart is empty.");

            Sale sale;
            lock (_gate)
            {
                // merge duplicate products so the stock check is correct
                var wanted = new Dictionary<int, int>();
                foreach (CartLine c in cart)
                {
                    if (c.Quantity <= 0) throw new ValidationException($"Invalid quantity for {c.ProductName}.");
                    wanted[c.ProductId] = wanted.GetValueOrDefault(c.ProductId) + c.Quantity;
                }

                var lines = new List<SaleLine>();
                foreach (var (productId, qty) in wanted)
                {
                    Product p = _products.GetById(productId);          // ItemNotFoundException if deleted
                    if (qty > p.Stock) throw new InsufficientStockException(p.Name, qty, p.Stock);
                    lines.Add(new SaleLine
                    {
                        ProductId = p.Id,
                        ProductName = p.Name,
                        Quantity = qty,
                        UnitSellPrice = p.SellPrice,
                        UnitBuyPrice = p.BuyPrice
                    });
                }

                decimal total = lines.Sum(l => l.Total);
                Customer? customer = null;

                if (payment == PaymentType.Cash)
                {
                    if (amountTendered < total)
                        throw new InvalidPaymentException(
                            $"Cash is short by {(total - amountTendered):N2}. Total is {total:N2}.");
                }
                else
                {
                    if (customerId == null) throw new InvalidPaymentException("Choose a customer for utang.");
                    customer = _customers.GetById(customerId.Value);
                    if (customer.IsDeleted) throw new ItemNotFoundException("Customer", customer.Id);
                }

                // --- all checks passed: commit ---
                foreach (SaleLine l in lines) _products.GetById(l.ProductId).Stock -= l.Quantity;

                sale = new Sale
                {
                    Date = DateTime.Now,
                    Lines = lines,
                    Payment = payment,
                    CustomerId = customer?.Id,
                    CustomerName = customer?.Name ?? "",
                    AmountTendered = payment == PaymentType.Cash ? amountTendered : 0,
                    Change = payment == PaymentType.Cash ? amountTendered - total : 0
                };
                _sales.Add(sale);

                if (customer != null)
                {
                    customer.Entries.Add(new DebtEntry
                    {
                        Date = sale.Date,
                        Description = $"Sale #{sale.Id} ({lines.Sum(l => l.Quantity)} item/s)",
                        Amount = total,
                        SaleId = sale.Id
                    });
                }

                MarkDirty();
                Log($"Sale #{sale.Id} {payment} total {total:N2}" +
                    (customer != null ? $" for {customer.Name}" : ""));
            }
            RaiseChanged();
            return sale;
        }

        public string BuildReceipt(Sale sale)
        {
            const int w = 38;
            var sb = new StringBuilder();
            string Center(string s) => s.Length >= w ? s : new string(' ', (w - s.Length) / 2) + s;
            string Money(decimal d) => d.ToString("N2", CultureInfo.InvariantCulture);

            sb.AppendLine(Center(StoreName));
            sb.AppendLine(Center("OFFICIAL RECEIPT"));
            sb.AppendLine(new string('=', w));
            sb.AppendLine($"Sale #{sale.Id}   {sale.Date:yyyy-MM-dd HH:mm}");
            sb.AppendLine(new string('-', w));
            foreach (SaleLine l in sale.Lines)
            {
                string name = l.ProductName.Length > w - 1 ? l.ProductName[..(w - 1)] : l.ProductName;
                sb.AppendLine(name);
                string detail = $"   {l.Quantity} x {Money(l.UnitSellPrice)}";
                sb.AppendLine(detail.PadRight(w - 12) + Money(l.Total).PadLeft(12));
            }
            sb.AppendLine(new string('-', w));
            sb.AppendLine("TOTAL".PadRight(w - 14) + Money(sale.Total).PadLeft(14));
            if (sale.Payment == PaymentType.Cash)
            {
                sb.AppendLine("Cash".PadRight(w - 14) + Money(sale.AmountTendered).PadLeft(14));
                sb.AppendLine("Change".PadRight(w - 14) + Money(sale.Change).PadLeft(14));
            }
            else
            {
                sb.AppendLine($"UTANG - {sale.CustomerName}");
                decimal bal;
                lock (_gate) bal = sale.CustomerId.HasValue && _customers.TryGet(sale.CustomerId.Value, out var c)
                                   ? c!.Balance : 0;
                sb.AppendLine("Total balance".PadRight(w - 14) + Money(bal).PadLeft(14));
            }
            sb.AppendLine(new string('=', w));
            sb.AppendLine(Center("Salamat po! Balik kayo ulit!"));
            return sb.ToString();
        }

        // ------------------------------------------------------------------ customers / utang

        public List<Customer> GetCustomers(string filter = "")
        {
            filter = (filter ?? "").Trim();
            lock (_gate)
            {
                return _customers.GetAll()
                    .Where(c => !c.IsDeleted && (filter.Length == 0
                        || c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                        || c.Phone.Contains(filter)))
                    .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(c => c.Clone())
                    .ToList();
            }
        }

        public Customer GetCustomer(int id)
        {
            lock (_gate) return _customers.GetById(id).Clone();
        }

        public decimal GetTotalUtang()
        {
            lock (_gate) return _customers.GetAll().Sum(c => c.Balance);
        }

        public Customer AddCustomer(string name, string phone)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) throw new ValidationException("Customer name is required.");
            if (name.Length > 60) throw new ValidationException("Customer name is too long.");

            Customer created;
            lock (_gate)
            {
                if (_customers.Find(c => !c.IsDeleted && c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Count > 0)
                    throw new DuplicateItemException("Customer", name);
                created = _customers.Add(new Customer { Name = name, Phone = (phone ?? "").Trim() });
                MarkDirty();
                Log($"Added customer #{created.Id} {created.Name}.");
                created = created.Clone();
            }
            RaiseChanged();
            return created;
        }

        public void UpdateCustomer(int id, string name, string phone)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) throw new ValidationException("Customer name is required.");

            lock (_gate)
            {
                Customer c = _customers.GetById(id);
                if (_customers.Find(x => !x.IsDeleted && x.Id != id &&
                        x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Count > 0)
                    throw new DuplicateItemException("Customer", name);
                c.Name = name;
                c.Phone = (phone ?? "").Trim();
                MarkDirty();
                Log($"Edited customer #{id} {c.Name}.");
            }
            RaiseChanged();
        }

        public void DeleteCustomer(int id)
        {
            lock (_gate)
            {
                Customer c = _customers.GetById(id);
                if (c.IsDeleted) throw new ItemNotFoundException("Customer", id);
                if (c.Balance > 0) throw new CustomerHasBalanceException(c.Name, c.Balance);
                c.IsDeleted = true;
                MarkDirty();
                Log($"Deleted customer #{id} {c.Name}.");
            }
            RaiseChanged();
        }

        /// <summary>Customer pays (part of) their utang.</summary>
        public void ReceivePayment(int customerId, decimal amount)
        {
            if (amount <= 0) throw new InvalidPaymentException("Payment must be more than 0.");
            lock (_gate)
            {
                Customer c = _customers.GetById(customerId);
                decimal bal = c.Balance;
                if (bal <= 0) throw new InvalidPaymentException($"{c.Name} has no utang to pay.");
                if (amount > bal)
                    throw new InvalidPaymentException($"Payment ({amount:N2}) is more than the balance ({bal:N2}).");

                c.Entries.Add(new DebtEntry
                {
                    Date = DateTime.Now,
                    Description = amount == bal ? "Payment (fully paid)" : "Payment",
                    Amount = -Math.Round(amount, 2)
                });
                MarkDirty();
                Log($"{c.Name} paid {amount:N2} (balance {c.Balance:N2}).");
            }
            RaiseChanged();
        }

        /// <summary>Manually add utang that is not tied to a sale (e.g. cash loan or old notebook balance).</summary>
        public void AddManualUtang(int customerId, decimal amount, string note)
        {
            if (amount <= 0) throw new ValidationException("Amount must be more than 0.");
            lock (_gate)
            {
                Customer c = _customers.GetById(customerId);
                c.Entries.Add(new DebtEntry
                {
                    Date = DateTime.Now,
                    Description = string.IsNullOrWhiteSpace(note) ? "Manual utang" : note.Trim(),
                    Amount = Math.Round(amount, 2)
                });
                MarkDirty();
                Log($"Manual utang {amount:N2} added to {c.Name}.");
            }
            RaiseChanged();
        }

        // ------------------------------------------------------------------ reports

        /// <summary>Sales grouped by period + product. Range is [fromInclusive, toExclusive).</summary>
        public List<ReportRow> GetSalesReport(DateTime fromInclusive, DateTime toExclusive, bool groupByMonth)
        {
            lock (_gate)
            {
                return _sales.Find(s => s.Date >= fromInclusive && s.Date < toExclusive)
                    .SelectMany(s => s.Lines.Select(l => (Sale: s, Line: l)))
                    .GroupBy(x => (
                        Period: x.Sale.Date.ToString(groupByMonth ? "yyyy-MM" : "yyyy-MM-dd", CultureInfo.InvariantCulture),
                        x.Line.ProductId,
                        x.Line.ProductName))
                    .Select(g => new ReportRow(
                        g.Key.Period, g.Key.ProductId, g.Key.ProductName,
                        g.Sum(x => x.Line.Quantity),
                        g.Sum(x => x.Line.Total),
                        g.Sum(x => x.Line.Cost),
                        g.Sum(x => x.Line.Profit)))
                    .OrderBy(r => r.Period)
                    .ThenByDescending(r => r.Quantity)
                    .ToList();
            }
        }

        public SalesSummary GetSummary(DateTime fromInclusive, DateTime toExclusive)
        {
            lock (_gate)
            {
                var sales = _sales.Find(s => s.Date >= fromInclusive && s.Date < toExclusive);
                decimal collected = _customers.GetAll()
                    .SelectMany(c => c.Entries)
                    .Where(e => e.Amount < 0 && e.Date >= fromInclusive && e.Date < toExclusive)
                    .Sum(e => -e.Amount);

                return new SalesSummary(
                    sales.Count,
                    sales.Sum(s => s.Total),
                    sales.Sum(s => s.Cost),
                    sales.Sum(s => s.Profit),
                    sales.Where(s => s.Payment == PaymentType.Cash).Sum(s => s.Total),
                    sales.Where(s => s.Payment == PaymentType.Utang).Sum(s => s.Total),
                    collected);
            }
        }

        public SalesSummary GetTodaySummary()
        {
            DateTime today = DateTime.Today;
            return GetSummary(today, today.AddDays(1));
        }
    }
}
