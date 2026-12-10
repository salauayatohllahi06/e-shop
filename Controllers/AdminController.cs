
using EShop.Data;
using EShop.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace EShop.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminController(ApplicationDbContext context)
        {
            _context = context;
        }


        public async Task<IActionResult> Analytics()
        {
            var now = DateTime.UtcNow;

            var paidOrders = _context.Orders
                .Where(o => o.PaymentStatus == "Paid");

            var model = new AdminDashboardViewModel
            {
                TotalOrders = await _context.Orders.CountAsync(),

                PendingOrders = await _context.Orders.CountAsync(
                    o => o.Status == "Pending" ||
                         o.Status == "Awaiting WhatsApp Confirmation"),

                ProcessingOrders = await _context.Orders.CountAsync(
                    o => o.Status == "Processing"),

                DeliveredOrders = await _context.Orders.CountAsync(
                    o => o.Status == "Delivered"),

                TotalRevenue = await paidOrders
                    .Where(o => o.Status != "Cancelled")
                    .SumAsync(o => (decimal?)o.TotalAmount) ?? 0,

                MonthlyRevenue = await paidOrders
                    .Where(o => o.OrderDate.Year == now.Year &&
                                o.OrderDate.Month == now.Month &&
                                o.Status != "Cancelled")
                    .SumAsync(o => (decimal?)o.TotalAmount) ?? 0,

                TotalProducts = await _context.Products.CountAsync(),

                LowStockItems = await _context.Products
                    .Where(p => p.Stock <= 5)
                    .OrderBy(p => p.Stock)
                    .ToListAsync()
            };

            model.LowStockProducts = model.LowStockItems.Count;

            var bestSelling = await _context.OrderItems
                .Where(i => i.Order != null &&
                            i.Order.PaymentStatus == "Paid" &&
                            i.Order.Status != "Cancelled")
                .GroupBy(i => i.ProductName)
                .Select(g => new ProductSalesViewModel
                {
                    ProductName = g.Key,
                    QuantitySold = g.Sum(i => i.Quantity),
                    Revenue = g.Sum(i => i.Subtotal)
                })
                .OrderByDescending(x => x.QuantitySold)
                .Take(10)
                .ToListAsync();

            model.BestSellingProducts = bestSelling;

            var monthlyData = await paidOrders
                .Where(o => o.OrderDate.Year == now.Year &&
                            o.Status != "Cancelled")
                .GroupBy(o => o.OrderDate.Month)
                .Select(g => new
                {
                    Month = g.Key,
                    Revenue = g.Sum(o => o.TotalAmount)
                })
                .ToListAsync();

            model.MonthlySales = Enumerable.Range(1, 12)
                .Select(month => new MonthlySalesViewModel
                {
                    Month = new DateTime(now.Year, month, 1).ToString("MMM"),
                    Revenue = monthlyData
                        .FirstOrDefault(x => x.Month == month)?.Revenue ?? 0
                })
                .ToList();

            return View(model);
        }


        public async Task<IActionResult> Index(
            string? search,
            string? status,
            string? paymentStatus)
        {
            var query = _context.Orders
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(o =>
                    o.OrderNumber.Contains(search) ||
                    o.CustomerName.Contains(search) ||
                    o.Email.Contains(search) ||
                    o.PhoneNumber.Contains(search));
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(o => o.Status == status);
            }

            if (!string.IsNullOrWhiteSpace(paymentStatus))
            {
                query = query.Where(o => o.PaymentStatus == paymentStatus);
            }

            ViewBag.Search = search;
            ViewBag.Status = status;
            ViewBag.PaymentStatus = paymentStatus;

            var orders = await query
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }

        public async Task<IActionResult> Details(int id)
        {
            var order = await _context.Orders
                .Include(o => o.Items)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
                return NotFound();

            return View(order);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmWhatsApp(int id)
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            var order = await _context.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
                return NotFound();

            if (order.PaymentMethod != "WhatsApp" ||
                order.Status != "Awaiting WhatsApp Confirmation")
            {
                TempData["AdminMessage"] =
                    "This order is not awaiting WhatsApp confirmation.";

                return RedirectToAction(nameof(Details), new { id });
            }

            foreach (var item in order.Items)
            {
                var product = await _context.Products
                    .FirstOrDefaultAsync(p => p.Id == item.ProductId);

                if (product == null || product.Stock < item.Quantity)
                {
                    order.Status = "Stock Issue";

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    TempData["AdminMessage"] =
                        $"Insufficient stock for {item.ProductName}.";

                    return RedirectToAction(nameof(Details), new { id });
                }
            }

            foreach (var item in order.Items)
            {
                var product = await _context.Products
                    .FirstAsync(p => p.Id == item.ProductId);

                product.Stock -= item.Quantity;
            }

            order.Status = "Processing";

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["AdminMessage"] =
                "WhatsApp order confirmed and stock deducted.";

            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOrderStatus(
            int id,
            string newStatus)
        {
            var allowedStatuses = new[]
            {
                "Processing",
                "Shipped",
                "Delivered",
                "Cancelled"
            };

            if (!allowedStatuses.Contains(newStatus))
            {
                TempData["AdminMessage"] = "Invalid order status.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var order = await _context.Orders
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
                return NotFound();

            if (order.Status == "Stock Issue" ||
                order.Status == "Awaiting WhatsApp Confirmation" ||
                order.Status == "Pending")
            {
                TempData["AdminMessage"] =
                    "Resolve the pending order or stock issue before changing its status.";

                return RedirectToAction(nameof(Details), new { id });
            }

            if (order.Status == "Cancelled" ||
                order.Status == "Delivered")
            {
                TempData["AdminMessage"] =
                    "This order has already reached a final status.";

                return RedirectToAction(nameof(Details), new { id });
            }

            if (newStatus != "Cancelled" &&
                order.PaymentStatus != "Paid")
            {
                TempData["AdminMessage"] =
                    "Record payment before shipping or delivering this order.";

                return RedirectToAction(nameof(Details), new { id });
            }

            order.Status = newStatus;

            await _context.SaveChangesAsync();

            TempData["AdminMessage"] =
                $"Order status updated to {newStatus}.";

            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RecordManualPayment(int id)
        {
            var order = await _context.Orders
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
                return NotFound();

            if (order.PaymentMethod != "WhatsApp")
            {
                TempData["AdminMessage"] =
                    "Manual payment recording is only available for WhatsApp orders.";

                return RedirectToAction(nameof(Details), new { id });
            }

            if (order.Status == "Awaiting WhatsApp Confirmation" ||
                order.Status == "Stock Issue" ||
                order.Status == "Cancelled")
            {
                TempData["AdminMessage"] =
                    "Confirm the order and resolve stock issues before recording payment.";

                return RedirectToAction(nameof(Details), new { id });
            }

            if (order.PaymentStatus == "Paid")
            {
                TempData["AdminMessage"] =
                    "This order is already marked as paid.";

                return RedirectToAction(nameof(Details), new { id });
            }

            order.PaymentStatus = "Paid";
            order.PaidAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            TempData["AdminMessage"] =
                "Manual payment recorded successfully.";

            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
