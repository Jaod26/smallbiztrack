using System.Text;
using SmallBizTrackG4.Models;

namespace SmallBizTrackG4.Services
{
    public static class ReportExporter
    {
        public static void ExportCsv(string path, IReadOnlyList<ReportRow> rows, SalesSummary summary)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("Period,Product ID,Product Name,Quantity Sold,Total Sales,Total Cost,Profit");
                foreach (var r in rows)
                    sb.AppendLine(string.Join(",", Csv(r.Period), r.ProductId, Csv(r.ProductName),
                        r.Quantity, r.Sales, r.Cost, r.Profit));

                sb.AppendLine();
                sb.AppendLine($"Transactions,{summary.Transactions}");
                sb.AppendLine($"Total Sales,{summary.TotalSales}");
                sb.AppendLine($"Total Cost,{summary.TotalCost}");
                sb.AppendLine($"Profit,{summary.Profit}");
                sb.AppendLine($"Cash Sales,{summary.CashSales}");
                sb.AppendLine($"Utang Sales,{summary.UtangSales}");
                sb.AppendLine($"Utang Collected,{summary.UtangCollected}");

                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new DataStoreException($"Cannot write the file:\n{path}\n\n{ex.Message}", ex);
            }
        }

        private static string Csv(string s) =>
            s.Contains(',') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
