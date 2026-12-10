
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EShop.Data;
using System.Security.Claims;
using EShop.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EShop.Controllers
{
    public class OrderController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;

        private const string CartSessionKey = "ShoppingCart";

        public OrderController(
            ApplicationDbContext context,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
        }

        private List<CartItem> GetCart()
        {
            var json = HttpContext.Session.GetString(CartSessionKey);

            if (string.IsNullOrEmpty(json))
                return new List<CartItem>();

            return JsonSerializer.Deserialize<List<CartItem>>(json)
                   ?? new List<CartItem>();
        }

        // CHECKOUT PAGE
        [HttpGet]
        public async Task<IActionResult> Checkout()
        {
            var cart = GetCart();

            if (!cart.Any())
                return RedirectToAction("Index", "Cart");

            var ids = cart.Select(x => x.ProductId).Distinct().ToList();

            var products = await _context.Products
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            foreach (var item in cart)
            {
                if (!products.TryGetValue(item.ProductId, out var product))
                    return RedirectToAction("Index", "Cart");

                item.Name = product.Name;
                item.Price = product.Price;
                item.ImageUrl = product.ImageUrl;
                item.Stock = product.Stock;
            }

            HttpContext.Session.SetString(
                CartSessionKey,
                JsonSerializer.Serialize(cart));

            return View(new CheckoutViewModel
            {
                CartItems = cart,
                PaymentMethod = "Paystack"
            });
        }

        // SAVE ORDER
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(CheckoutViewModel model)
        {
            var cart = GetCart();

            if (!cart.Any())
                return RedirectToAction("Index", "Cart");

            model.CartItems = cart;

            if (!ModelState.IsValid)
                return View(model);

            if (model.PaymentMethod != "Paystack" &&
                model.PaymentMethod != "WhatsApp")
            {
                ModelState.AddModelError(
                    nameof(model.PaymentMethod),
                    "Choose a valid payment method.");

                return View(model);
            }

            if (cart.Any(x => x.Quantity < 1))
            {
                ModelState.AddModelError("", "Invalid product quantity.");
                return View(model);
            }

            var ids = cart.Select(x => x.ProductId).Distinct().ToList();

            var products = await _context.Products
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            decimal total = 0;

            var order = new Order
            {
                OrderNumber =
                    $"ESH-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpper()}",
                UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                CustomerName = model.CustomerName,
                Email = model.Email,
                PhoneNumber = model.PhoneNumber,
                DeliveryAddress = model.DeliveryAddress,
                City = model.City,
                OrderDate = DateTime.UtcNow,
                Status = "Pending",
                PaymentMethod = model.PaymentMethod,

                PaymentStatus = model.PaymentMethod == "WhatsApp"
                    ? "Awaiting Confirmation"
                    : "Pending"
            };

            foreach (var cartItem in cart)
            {
                if (!products.TryGetValue(cartItem.ProductId, out var product))
                {
                    ModelState.AddModelError(
                        "",
                        $"{cartItem.Name} is no longer available.");

                    return View(model);
                }

                if (cartItem.Quantity > product.Stock)
                {
                    ModelState.AddModelError(
                        "",
                        $"Only {product.Stock} unit(s) of {product.Name} are available.");

                    return View(model);
                }

                var subtotal = product.Price * cartItem.Quantity;

                order.Items.Add(new OrderItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    ProductImageUrl = product.ImageUrl,
                    UnitPrice = product.Price,
                    Quantity = cartItem.Quantity,
                    Subtotal = subtotal
                });

                total += subtotal;
            }

            order.TotalAmount = total;

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            return RedirectToAction(
                nameof(Payment),
                new { orderNumber = order.OrderNumber });
        }

        // PAYMENT OPTIONS PAGE
        [HttpGet]
        public async Task<IActionResult> Payment(string? orderNumber)
        {
            if (string.IsNullOrWhiteSpace(orderNumber))
                return NotFound();

            var order = await _context.Orders
                .Include(o => o.Items)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);

            if (order == null)
                return NotFound();

            return View(order);
        }

        // INITIALIZE PAYSTACK PAYMENT
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> InitializePaystack(string orderNumber)
        {
            var order = await _context.Orders
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);

            if (order == null || order.PaymentMethod != "Paystack")
                return NotFound();

            if (order.PaymentStatus == "Paid")
                return RedirectToAction(
                    nameof(Confirmation),
                    new { orderNumber = order.OrderNumber });

            var secretKey = _configuration["Paystack:SecretKey"];

            if (string.IsNullOrWhiteSpace(secretKey))
            {
                TempData["PaymentError"] =
                    "Paystack secret key is missing. Configure it before accepting payments.";

                return RedirectToAction(
                    nameof(Payment),
                    new { orderNumber });
            }

            var reference = $"ESHOP-{Guid.NewGuid():N}";
            var amountInKobo = (long)Math.Round(
                order.TotalAmount * 100m,
                MidpointRounding.AwayFromZero);

            var callbackUrl = Url.Action(
                nameof(PaystackCallback),
                "Order",
                null,
                Request.Scheme);

            var client = _httpClientFactory.CreateClient();

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://api.paystack.co/transaction/initialize");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", secretKey);

            request.Content = JsonContent.Create(new
            {
                email = order.Email,
                amount = amountInKobo,
                currency = "NGN",
                reference,
                callback_url = callbackUrl,
                metadata = new
                {
                    order_number = order.OrderNumber,
                    customer_name = order.CustomerName
                }
            });

            try
            {
                using var response = await client.SendAsync(request);
                var responseText = await response.Content.ReadAsStringAsync();

                using var document = JsonDocument.Parse(responseText);
                var root = document.RootElement;

                if (!response.IsSuccessStatusCode ||
                    !root.TryGetProperty("status", out var status) ||
                    !status.GetBoolean())
                {
                    TempData["PaymentError"] =
                        "Paystack could not initialize your payment. Please try again.";

                    return RedirectToAction(
                        nameof(Payment),
                        new { orderNumber });
                }

                var data = root.GetProperty("data");
                var authorizationUrl =
                    data.GetProperty("authorization_url").GetString();

                var returnedReference =
                    data.GetProperty("reference").GetString();

                if (string.IsNullOrWhiteSpace(authorizationUrl) ||
                    string.IsNullOrWhiteSpace(returnedReference))
                {
                    TempData["PaymentError"] =
                        "Paystack returned an incomplete payment response.";

                    return RedirectToAction(
                        nameof(Payment),
                        new { orderNumber });
                }

                order.PaymentReference = returnedReference;
                await _context.SaveChangesAsync();

                return Redirect(authorizationUrl);
            }
            catch
            {
                TempData["PaymentError"] =
                    "Unable to connect to Paystack. Please try again.";

                return RedirectToAction(
                    nameof(Payment),
                    new { orderNumber });
            }
        }

        // PAYSTACK RETURNS THE CUSTOMER HERE
        [HttpGet]
        public async Task<IActionResult> PaystackCallback(string? reference)
        {
            if (string.IsNullOrWhiteSpace(reference))
                return RedirectToAction("Index", "Home");

            var order = await _context.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.PaymentReference == reference);

            if (order == null)
                return NotFound();

            if (order.PaymentStatus == "Paid")
                return RedirectToAction(
                    nameof(Confirmation),
                    new { orderNumber = order.OrderNumber });

            var secretKey = _configuration["Paystack:SecretKey"];

            if (string.IsNullOrWhiteSpace(secretKey))
                return RedirectToAction(
                    nameof(Payment),
                    new { orderNumber = order.OrderNumber });

            var client = _httpClientFactory.CreateClient();

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"https://api.paystack.co/transaction/verify/{Uri.EscapeDataString(reference)}");

            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", secretKey);

            try
            {
                using var response = await client.SendAsync(request);
                var responseText = await response.Content.ReadAsStringAsync();

                using var document = JsonDocument.Parse(responseText);
                var root = document.RootElement;

                if (!response.IsSuccessStatusCode ||
                    !root.TryGetProperty("status", out var apiStatus) ||
                    !apiStatus.GetBoolean())
                {
                    TempData["PaymentError"] =
                        "We could not verify your payment. Please contact us if money was deducted.";

                    return RedirectToAction(
                        nameof(Payment),
                        new { orderNumber = order.OrderNumber });
                }

                var data = root.GetProperty("data");

                var paymentStatus = data.GetProperty("status").GetString();
                var verifiedReference = data.GetProperty("reference").GetString();
                var verifiedAmount = data.GetProperty("amount").GetInt64();
                var currency = data.GetProperty("currency").GetString();

                var expectedAmount = (long)Math.Round(
                    order.TotalAmount * 100m,
                    MidpointRounding.AwayFromZero);

                if (paymentStatus != "success" ||
                    verifiedReference != order.PaymentReference ||
                    verifiedAmount != expectedAmount ||
                    currency != "NGN")
                {
                    order.PaymentStatus = "Failed";
                    await _context.SaveChangesAsync();

                    TempData["PaymentError"] =
                        "Payment was not successful or the verified amount did not match your order.";

                    return RedirectToAction(
                        nameof(Payment),
                        new { orderNumber = order.OrderNumber });
                }

                // VERIFY STOCK AND DEDUCT IT ONLY ONCE
                await using var transaction =
                    await _context.Database.BeginTransactionAsync(
                        System.Data.IsolationLevel.Serializable);

                order = await _context.Orders
                    .Include(o => o.Items)
                    .FirstAsync(o => o.Id == order.Id);

                if (order.PaymentStatus != "Paid")
                {
                    var productIds = order.Items
                        .Select(i => i.ProductId)
                        .Distinct()
                        .ToList();

                    var products = await _context.Products
                        .Where(p => productIds.Contains(p.Id))
                        .ToDictionaryAsync(p => p.Id);

                    var stockAvailable = order.Items.All(item =>
                        products.ContainsKey(item.ProductId) &&
                        products[item.ProductId].Stock >= item.Quantity);

                    order.PaymentStatus = "Paid";
                    order.PaidAt = DateTime.UtcNow;

                    if (stockAvailable)
                    {
                        foreach (var item in order.Items)
                        {
                            products[item.ProductId].Stock -= item.Quantity;
                        }

                        order.Status = "Processing";
                    }
                    else
                    {
                        // Payment succeeded, but stock needs manual attention.
                        order.Status = "Stock Issue";
                    }

                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();

                HttpContext.Session.Remove(CartSessionKey);

                return RedirectToAction(
                    nameof(Confirmation),
                    new { orderNumber = order.OrderNumber });
            }
            catch
            {
                TempData["PaymentError"] =
                    "We could not complete payment verification. Please contact us before trying to pay again.";

                return RedirectToAction(
                    nameof(Payment),
                    new { orderNumber = order.OrderNumber });
            }
        }

        // SEND ORDER TO WHATSAPP
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendToWhatsApp(string orderNumber)
        {
            var order = await _context.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);

            if (order == null || order.PaymentMethod != "WhatsApp")
                return NotFound();

            var phoneNumber = _configuration["WhatsApp:PhoneNumber"];

            if (string.IsNullOrWhiteSpace(phoneNumber))
            {
                TempData["PaymentError"] =
                    "The business WhatsApp number has not been configured.";

                return RedirectToAction(
                    nameof(Payment),
                    new { orderNumber });
            }

            phoneNumber = new string(
                phoneNumber.Where(char.IsDigit).ToArray());

            var message = new StringBuilder();

            message.AppendLine("Hello! I would like to place an order from your E-Shop.");
            message.AppendLine();
            message.AppendLine($"Order Number: {order.OrderNumber}");
            message.AppendLine($"Customer: {order.CustomerName}");
            message.AppendLine($"Email: {order.Email}");
            message.AppendLine($"Phone: {order.PhoneNumber}");
            message.AppendLine($"Delivery Address: {order.DeliveryAddress}, {order.City}");
            message.AppendLine();
            message.AppendLine("ORDER ITEMS:");

            foreach (var item in order.Items)
            {
                message.AppendLine(
                    $"{item.ProductName} - {item.Quantity} x ₦{item.UnitPrice:N2} = ₦{item.Subtotal:N2}");
            }

            message.AppendLine();
            message.AppendLine($"TOTAL: ₦{order.TotalAmount:N2}");
            message.AppendLine();
            message.AppendLine("Please confirm availability and delivery details.");

            order.Status = "Awaiting WhatsApp Confirmation";

            await _context.SaveChangesAsync();

            var whatsappUrl =
                $"https://wa.me/{phoneNumber}?text={Uri.EscapeDataString(message.ToString())}";

            HttpContext.Session.Remove(CartSessionKey);

            return Redirect(whatsappUrl);
        }

        // ORDER CONFIRMATION
        [HttpGet]
        public async Task<IActionResult> Confirmation(string? orderNumber)
        {
            if (string.IsNullOrWhiteSpace(orderNumber))
                return NotFound();

            var order = await _context.Orders
                .Include(o => o.Items)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);

            if (order == null)
                return NotFound();

            return View(order);
        }

        // GET: /Order/Receipt/ORDER_NUMBER
        [HttpGet]
        public async Task<IActionResult> Receipt(string orderNumber)
        {
            if (string.IsNullOrWhiteSpace(orderNumber))
            {
                return NotFound();
            }

            var order = await _context.Orders
                .Include(o => o.Items)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }
    }
}
