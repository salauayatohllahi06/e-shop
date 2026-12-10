
using EShop.Data;
using EShop.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EShop.Controllers
{
    [Authorize(Roles = "Customer")]
    public class CustomerController : Controller
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ApplicationDbContext _context;

        public CustomerController(
            UserManager<IdentityUser> userManager,
            ApplicationDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        public async Task<IActionResult> Dashboard()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return RedirectToAction("Login", "CustomerAccount");
            }

            ViewBag.FullName = User.FindFirstValue("FullName")
                               ?? user.UserName;

            ViewBag.Email = user.Email;

            var orders = await _context.Orders
            .Include(o => o.Items)
            .Where(o => o.UserId == user.Id ||
                        (o.UserId == null && o.Email == user.Email))
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync();

            return View(orders);
        }
    }
}
