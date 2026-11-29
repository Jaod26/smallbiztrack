using System.Text.Json.Serialization;

namespace SmallBizTrackG4.Models
{
    /// <summary>Anything stored in a Repository must have an integer Id.</summary>
    public interface IEntity
    {
        int Id { get; set; }
    }

    public enum PaymentType { Cash, Utang }

    public class Product : IEntity
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public decimal BuyPrice { get; set; }
        public decimal SellPrice { get; set; }
        public int Stock { get; set; }
        public int ReorderLevel { get; set; } = 10;

        [JsonIgnore] public bool IsLowStock => Stock <= ReorderLevel;
        [JsonIgnore] public decimal UnitProfit => SellPrice - BuyPrice;

        public Product Clone() => (Product)MemberwiseClone();
    }

    /// <summary>One product line inside a finished sale (prices are frozen at sale time).</summary>
    public class SaleLine
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public int Quantity { get; set; }
        public decimal UnitSellPrice { get; set; }
        public decimal UnitBuyPrice { get; set; }

        [JsonIgnore] public decimal Total => Quantity * UnitSellPrice;
        [JsonIgnore] public decimal Cost => Quantity * UnitBuyPrice;
        [JsonIgnore] public decimal Profit => Total - Cost;
    }

    public class Sale : IEntity
    {
        public int Id { get; set; }
        public DateTime Date { get; set; }
        public List<SaleLine> Lines { get; set; } = new();
        public PaymentType Payment { get; set; }
        public int? CustomerId { get; set; }
        public string CustomerName { get; set; } = "";
        public decimal AmountTendered { get; set; }
        public decimal Change { get; set; }

        [JsonIgnore] public decimal Total => Lines.Sum(l => l.Total);
        [JsonIgnore] public decimal Cost => Lines.Sum(l => l.Cost);
        [JsonIgnore] public decimal Profit => Total - Cost;
    }

    /// <summary>Positive Amount = customer took goods on utang; negative = customer paid.</summary>
    public class DebtEntry
    {
        public DateTime Date { get; set; }
        public string Description { get; set; } = "";
        public decimal Amount { get; set; }
        public int? SaleId { get; set; }

        public DebtEntry Clone() => (DebtEntry)MemberwiseClone();
    }

    public class Customer : IEntity
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Phone { get; set; } = "";
        /// <summary>Deleted customers are hidden, not erased, so old payments still show in reports.</summary>
        public bool IsDeleted { get; set; }
        public List<DebtEntry> Entries { get; set; } = new();

        [JsonIgnore] public decimal Balance => Entries.Sum(e => e.Amount);

        public Customer Clone()
        {
            var c = (Customer)MemberwiseClone();
            c.Entries = Entries.Select(e => e.Clone()).ToList();
            return c;
        }
    }

    /// <summary>A line in the cashier's cart before checkout.</summary>
    public class CartLine
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal => Quantity * UnitPrice;
    }

    public record ReportRow(string Period, int ProductId, string ProductName,
                            int Quantity, decimal Sales, decimal Cost, decimal Profit);

    public record SalesSummary(int Transactions, decimal TotalSales, decimal TotalCost, decimal Profit,
                               decimal CashSales, decimal UtangSales, decimal UtangCollected);

    /// <summary>Everything that is written to the JSON save file.</summary>
    public class StoreData
    {
        public List<Product> Products { get; set; } = new();
        public List<Customer> Customers { get; set; } = new();
        public List<Sale> Sales { get; set; } = new();
        public int NextProductId { get; set; } = 1;
        public int NextCustomerId { get; set; } = 1;
        public int NextSaleId { get; set; } = 1;
    }
}
