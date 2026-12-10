
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Authorization;
using EShop.Data;
using EShop.Models;
using EShop.Services;

namespace EShop.Controllers
{
    public class ProductController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly CloudinaryService _cloudinaryService;

        public ProductController(
            ApplicationDbContext context,
            CloudinaryService cloudinaryService)
        {
            _context = context;
            _cloudinaryService = cloudinaryService;
        }

        // LOAD CATEGORY OPTIONS
        private async Task LoadCategoriesAsync(int? selectedCategoryId = null)
        {
            var categories = await _context.Categories
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ToListAsync();

            ViewBag.CategoryOptions = new SelectList(
                categories,
                "Id",
                "Name",
                selectedCategoryId
            );
        }

        // PRODUCT LIST, SEARCH, FILTER AND SORT
        public async Task<IActionResult> Index(
            string? searchTerm,
            string? category,
            string? sortOrder)
        {
            var products = _context.Products
                .Include(p => p.Category)
                .AsNoTracking()
                .AsQueryable();

            // SEARCH
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                products = products.Where(p =>
                    p.Name.Contains(searchTerm) ||
                    p.Description.Contains(searchTerm) ||
                    (p.Category != null &&
                     p.Category.Name.Contains(searchTerm)));
            }

            // CATEGORY FILTER
            if (!string.IsNullOrWhiteSpace(category))
            {
                products = products.Where(p =>
                    p.Category != null &&
                    p.Category.Name == category);
            }

            // SORT
            products = sortOrder switch
            {
                "price-low" => products.OrderBy(p => p.Price),
                "price-high" => products.OrderByDescending(p => p.Price),
                "name" => products.OrderBy(p => p.Name),
                _ => products.OrderByDescending(p => p.Id)
            };

            ViewBag.Categories = await _context.Categories
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ToListAsync();

            ViewBag.SearchTerm = searchTerm ?? "";
            ViewBag.SelectedCategory = category ?? "";
            ViewBag.SortOrder = sortOrder ?? "";

            return View(await products.ToListAsync());
        }

        // PRODUCT DETAILS
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var product = await _context.Products
                .Include(p => p.Category)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null)
                return NotFound();

            return View(product);
        }

        // CREATE PRODUCT - GET
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create()
        {
            await LoadCategoriesAsync();

            return View();
        }

        // CREATE PRODUCT - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create(
            [Bind("Name,Description,Price,CategoryId,Stock")]
            Product product,
            IFormFile? imageFile)
        {
            if (imageFile == null || imageFile.Length == 0)
            {
                ModelState.AddModelError(
                    "ImageUrl",
                    "Please select a product image."
                );
            }

            bool categoryExists = await _context.Categories
                .AnyAsync(c => c.Id == product.CategoryId);

            if (!categoryExists)
            {
                ModelState.AddModelError(
                    "CategoryId",
                    "Please select a valid category."
                );
            }

            if (ModelState.IsValid)
            {
                try
                {
                    product.ImageUrl =
                        await _cloudinaryService.UploadImageAsync(imageFile!);

                    _context.Products.Add(product);

                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Product added successfully!";

                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(
                        "ImageUrl",
                        ex.Message
                    );
                }
            }

            await LoadCategoriesAsync(product.CategoryId);

            return View(product);
        }

        // EDIT PRODUCT - GET
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null)
                return NotFound();

            await LoadCategoriesAsync(product.CategoryId);

            return View(product);
        }

        // EDIT PRODUCT - POST
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,Name,Description,Price,CategoryId,Stock")]
            Product product,
            IFormFile? imageFile)
        {
            if (id != product.Id)
                return NotFound();

            bool categoryExists = await _context.Categories
                .AnyAsync(c => c.Id == product.CategoryId);

            if (!categoryExists)
            {
                ModelState.AddModelError(
                    "CategoryId",
                    "Please select a valid category."
                );
            }

            var existingProduct = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == id);

            if (existingProduct == null)
                return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    existingProduct.Name = product.Name;
                    existingProduct.Description = product.Description;
                    existingProduct.Price = product.Price;
                    existingProduct.CategoryId = product.CategoryId;
                    existingProduct.Stock = product.Stock;

                    // ONLY REPLACE IMAGE IF A NEW ONE WAS SELECTED
                    if (imageFile != null && imageFile.Length > 0)
                    {
                        existingProduct.ImageUrl =
                            await _cloudinaryService.UploadImageAsync(imageFile);
                    }

                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Product updated successfully!";

                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError(
                        "ImageUrl",
                        ex.Message
                    );
                }
            }

            product.ImageUrl = existingProduct.ImageUrl;

            await LoadCategoriesAsync(product.CategoryId);

            return View(product);
        }

        // DELETE PRODUCT - GET
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var product = await _context.Products
                .Include(p => p.Category)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null)
                return NotFound();

            return View(product);
        }

        // DELETE PRODUCT - POST
        [Authorize(Roles = "Admin")]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product != null)
            {
                _context.Products.Remove(product);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
