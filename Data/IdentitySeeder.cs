
using Microsoft.AspNetCore.Identity;

namespace EShop.Data
{
    public static class IdentitySeeder
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            var roleManager =
                services.GetRequiredService<RoleManager<IdentityRole>>();

            var userManager =
                services.GetRequiredService<UserManager<IdentityUser>>();

            var configuration =
                services.GetRequiredService<IConfiguration>();

            // CREATE ADMIN ROLE
            const string roleName = "Admin";

            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(
                    new IdentityRole(roleName));

                if (!result.Succeeded)
                {
                    var errors = string.Join(
                        "; ", result.Errors.Select(e => e.Description));

                    throw new InvalidOperationException(
                        $"Could not create Admin role: {errors}");
                }
            }

            // CREATE CUSTOMER ROLE
            const string customerRole = "Customer";

            if (!await roleManager.RoleExistsAsync(customerRole))
            {
                var result = await roleManager.CreateAsync(
                    new IdentityRole(customerRole));

                if (!result.Succeeded)
                {
                    var errors = string.Join(
                        "; ", result.Errors.Select(e => e.Description));

                    throw new InvalidOperationException(
                        $"Could not create Customer role: {errors}");
                }
            }

            // GET ADMIN LOGIN DETAILS
            string? email = configuration["Admin:Email"];
            string? password = configuration["Admin:Password"];

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException(
                    "Admin email and password must be configured in User Secrets.");
            }

            // FIND OR CREATE ADMIN
            var admin = await userManager.FindByEmailAsync(email);

            if (admin == null)
            {
                admin = new IdentityUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(
                    admin, password);

                if (!result.Succeeded)
                {
                    var errors = string.Join(
                        "; ", result.Errors.Select(e => e.Description));

                    throw new InvalidOperationException(
                        $"Could not create admin account: {errors}");
                }
            }

            // ASSIGN ADMIN ROLE
            if (!await userManager.IsInRoleAsync(admin, roleName))
            {
                await userManager.AddToRoleAsync(admin, roleName);
            }
        }
    }
}
