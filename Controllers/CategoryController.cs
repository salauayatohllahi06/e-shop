
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EShop.Data;
using EShop.Models;
using EShop.Services;
using Microsoft.AspNetCore.Authorization;

namespace EShop.Controllers
{
    public class CategoryController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly CloudinaryService _cloudinaryService;

        public CategoryController(
            ApplicationDbContext context,
            CloudinaryService cloudinaryService)
        {
            _context = context;
            _cloudinaryService = cloudinaryService;
        }

        // DISPLAY ALL CATEGORIES
        public async Task<IActionResult> Index()
        {
            var categories = await _context.Categories
                .Include(c => c.Products)
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ToListAsync();

            return View(categories);
        }

        // CREATE CATEGORY - GET
        [Authorize(Roles = "Admin")]
        public IActionResult Create()
        {
            return View();
        }

        // CREATE CATEGORY - POST
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Name,Description")] Category category,
            IFormFile? imageFile)
        {
            if (imageFile == null || imageFile.Length == 0)
            {
                ModelState.AddModelError(
                    "ImageUrl",
                    "Please select a category image."
                );
            }

            bool exists = await _context.Categories
                .AnyAsync(c => c.Name.ToLower() == category.Name.ToLower());

            if (exists)
            {
                ModelState.AddModelError(
                    "Name",
                    "This category already exists."
                );
            }

            if (ModelState.IsValid)
            {
                try
                {
                    category.ImageUrl =
                        await _cloudinaryService.UploadImageAsync(
                            imageFile!,
                            "eshop/categories"
                        );

                    _context.Categories.Add(category);

                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Category added successfully!";

                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("ImageUrl", ex.Message);
                }
            }

            return View(category);
        }

        // EDIT CATEGORY - GET
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var category = await _context.Categories
                .FirstOrDefaultAsync(c => c.Id == id);

            if (category == null)
                return NotFound();

            return View(category);
        }

        // EDIT CATEGORY - POST
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,Name,Description")] Category category,
            IFormFile? imageFile)
        {
            if (id != category.Id)
                return NotFound();

            var existingCategory = await _context.Categories
                .FirstOrDefaultAsync(c => c.Id == id);

            if (existingCategory == null)
                return NotFound();

            bool exists = await _context.Categories.AnyAsync(c =>
                c.Id != id &&
                c.Name.ToLower() == category.Name.ToLower());

            if (exists)
            {
                ModelState.AddModelError(
                    "Name",
                    "This category already exists."
                );
            }

            if (ModelState.IsValid)
            {
                try
                {
                    existingCategory.Name = category.Name;
                    existingCategory.Description = category.Description;

                    // ONLY REPLACE IMAGE IF A NEW ONE WAS SELECTED
                    if (imageFile != null && imageFile.Length > 0)
                    {
                        existingCategory.ImageUrl =
                            await _cloudinaryService.UploadImageAsync(
                                imageFile,
                                "eshop/categories"
                            );
                    }

                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Category updated successfully!";

                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("ImageUrl", ex.Message);
                }
            }

            category.ImageUrl = existingCategory.ImageUrl;

            return View(category);
        }

        // DELETE CATEGORY - GET
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var category = await _context.Categories
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id);

            if (category == null)
                return NotFound();

            return View(category);
        }

        // DELETE CATEGORY - POST
        [Authorize(Roles = "Admin")]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var category = await _context.Categories
                .Include(c => c.Products)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (category == null)
                return NotFound();

            // PREVENT DELETION WHEN PRODUCTS STILL USE THIS CATEGORY
            if (category.Products.Any())
            {
                TempData["Error"] =
                    "You cannot delete this category because products are assigned to it.";

                return RedirectToAction(nameof(Index));
            }

            _context.Categories.Remove(category);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Category deleted successfully!";

            return RedirectToAction(nameof(Index));
        }
    }
}
