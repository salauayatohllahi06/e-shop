
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EShop.Data;

namespace EShop.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        // HOME PAGE


        public async Task<IActionResult> Index()
        {
            // Get latest products
            var products = await _context.Products
                .AsNoTracking()
                .OrderByDescending(p => p.Id)
                .Take(8)
                .ToListAsync();

            // Get categories directly from Categories table
            var categories = await _context.Categories
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ToListAsync();

            ViewBag.Categories = categories;

            return View(products);
        }



        // PRIVACY PAGE
        public IActionResult Privacy()
        {
            return View();
        }
        public IActionResult About()
        {
            return View();
        }

        public IActionResult Contact()
        {
            return View();
        }
    }
}
