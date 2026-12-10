
namespace EShop.Models
{
    public class AdminDashboardViewModel
    {
        public int TotalOrders { get; set; }

        public int PendingOrders { get; set; }

        public int ProcessingOrders { get; set; }

        public int DeliveredOrders { get; set; }

        public decimal TotalRevenue { get; set; }

        public decimal MonthlyRevenue { get; set; }

        public int TotalProducts { get; set; }

        public int LowStockProducts { get; set; }

        public List<Product> LowStockItems { get; set; } = new();

        public List<ProductSalesViewModel> BestSellingProducts { get; set; } = new();

        public List<MonthlySalesViewModel> MonthlySales { get; set; } = new();
    }

    public class ProductSalesViewModel
    {
        public string ProductName { get; set; } = string.Empty;

        public int QuantitySold { get; set; }

        public decimal Revenue { get; set; }
    }

    public class MonthlySalesViewModel
    {
        public string Month { get; set; } = string.Empty;

        public decimal Revenue { get; set; }
    }
}
