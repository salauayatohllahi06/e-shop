
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using EShop.Data;
using EShop.Models;

namespace EShop.Controllers
{
    public class CartController : Controller
    {
        private readonly ApplicationDbContext _context;

        private const string CartSessionKey = "ShoppingCart";

        public CartController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET CART FROM SESSION
        private List<CartItem> GetCart()
        {
            var cartJson = HttpContext.Session.GetString(CartSessionKey);

            if (string.IsNullOrEmpty(cartJson))
                return new List<CartItem>();

            return JsonSerializer.Deserialize<List<CartItem>>(cartJson)
                   ?? new List<CartItem>();
        }

        // SAVE CART TO SESSION
        private void SaveCart(List<CartItem> cart)
        {
            var cartJson = JsonSerializer.Serialize(cart);

            HttpContext.Session.SetString(CartSessionKey, cartJson);
        }

        // CART PAGE
        public IActionResult Index()
        {
            var cart = GetCart();

            return View(cart);
        }

        // ADD PRODUCT TO CART
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int productId, int quantity = 1)
        {
            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null)
                return NotFound();

            if (quantity < 1)
            {
                TempData["Error"] = "Invalid quantity.";
                return RedirectToAction("Details", "Product", new { id = productId });
            }

            if (product.Stock < 1)
            {
                TempData["Error"] = "This product is currently out of stock.";
                return RedirectToAction("Details", "Product", new { id = productId });
            }

            var cart = GetCart();

            var existingItem = cart.FirstOrDefault(
                item => item.ProductId == productId
            );

            int newQuantity = (existingItem?.Quantity ?? 0) + quantity;

            if (newQuantity > product.Stock)
            {
                TempData["Error"] = $"Only {product.Stock} units are available.";
                return RedirectToAction("Details", "Product", new { id = productId });
            }

            if (existingItem != null)
            {
                existingItem.Quantity = newQuantity;
                existingItem.Price = product.Price;
                existingItem.Stock = product.Stock;
                existingItem.Name = product.Name;
                existingItem.ImageUrl = product.ImageUrl;
            }
            else
            {
                cart.Add(new CartItem
                {
                    ProductId = product.Id,
                    Name = product.Name,
                    Price = product.Price,
                    ImageUrl = product.ImageUrl,
                    Quantity = quantity,
                    Stock = product.Stock
                });
            }

            SaveCart(cart);

            TempData["Success"] = "Product added to your cart!";

            return RedirectToAction(nameof(Index));
        }

        // UPDATE QUANTITY
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuantity(int productId, int quantity)
        {
            var cart = GetCart();

            var item = cart.FirstOrDefault(
                x => x.ProductId == productId
            );

            if (item == null)
                return RedirectToAction(nameof(Index));

            if (quantity <= 0)
            {
                cart.Remove(item);
                SaveCart(cart);

                return RedirectToAction(nameof(Index));
            }

            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null || product.Stock == 0)
            {
                cart.Remove(item);
                SaveCart(cart);

                TempData["Error"] = "This product is no longer available.";

                return RedirectToAction(nameof(Index));
            }

            if (quantity > product.Stock)
            {
                quantity = product.Stock;

                TempData["Error"] = $"Only {product.Stock} units are available.";
            }

            item.Quantity = quantity;
            item.Price = product.Price;
            item.Stock = product.Stock;
            item.Name = product.Name;
            item.ImageUrl = product.ImageUrl;

            SaveCart(cart);

            return RedirectToAction(nameof(Index));
        }

        // REMOVE PRODUCT
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Remove(int productId)
        {
            var cart = GetCart();

            cart.RemoveAll(item => item.ProductId == productId);

            SaveCart(cart);

            TempData["Success"] = "Product removed from cart.";

            return RedirectToAction(nameof(Index));
        }

        // CLEAR CART
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Clear()
        {
            HttpContext.Session.Remove(CartSessionKey);

            TempData["Success"] = "Your cart has been cleared.";

            return RedirectToAction(nameof(Index));
        }
    }
}
