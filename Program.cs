using EShop.Data;
using CloudinaryDotNet;
using EShop.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// CLOUDINARY CONFIGURATION
builder.Services.AddSingleton<Cloudinary>(serviceProvider =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();

    var cloudName = configuration["Cloudinary:CloudName"];
    var apiKey = configuration["Cloudinary:ApiKey"];
    var apiSecret = configuration["Cloudinary:ApiSecret"];

    var account = new Account(cloudName, apiKey, apiSecret);

    return new Cloudinary(account);
});
builder.Services.AddScoped<CloudinaryService>();

builder.Services.AddControllersWithViews();
builder.Services
    .AddIdentity<IdentityUser, IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.Configure<IdentityOptions>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
});

builder.Services.AddHttpClient();

builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(GetDatabaseConnectionString(builder.Configuration))
);

var app = builder.Build();
if (builder.Configuration.GetValue<bool>("Database:Initialize"))
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await dbContext.Database.MigrateAsync();
    await IdentitySeeder.SeedAsync(scope.ServiceProvider);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseSession();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

static string GetDatabaseConnectionString(IConfiguration configuration)
{
    var databaseUrl = configuration["DATABASE_URL"];
    if (string.IsNullOrWhiteSpace(databaseUrl))
    {
        return configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Configure DATABASE_URL or ConnectionStrings:DefaultConnection.");
    }

    if (!Uri.TryCreate(databaseUrl, UriKind.Absolute, out var databaseUri) ||
        (databaseUri.Scheme != "postgresql" && databaseUri.Scheme != "postgres"))
    {
        throw new InvalidOperationException(
            "DATABASE_URL must be a valid PostgreSQL connection URL.");
    }

    var credentials = databaseUri.UserInfo.Split(':', 2);
    var databaseName = Uri.UnescapeDataString(databaseUri.AbsolutePath.TrimStart('/'));
    if (credentials.Length != 2 || string.IsNullOrWhiteSpace(databaseName))
    {
        throw new InvalidOperationException(
            "DATABASE_URL must include a database name, username, and password.");
    }

    var sslMode = Npgsql.SslMode.Prefer;
    foreach (var parameter in databaseUri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
    {
        var parts = parameter.Split('=', 2);
        if (parts.Length == 2 &&
            Uri.UnescapeDataString(parts[0]).Equals("sslmode", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse(
                    Uri.UnescapeDataString(parts[1]),
                    ignoreCase: true,
                    out sslMode))
            {
                throw new InvalidOperationException(
                    "DATABASE_URL contains an unsupported sslmode value.");
            }

            break;
        }
    }

    return new NpgsqlConnectionStringBuilder
    {
        Host = databaseUri.Host,
        Port = databaseUri.Port > 0 ? databaseUri.Port : 5432,
        Database = databaseName,
        Username = Uri.UnescapeDataString(credentials[0]),
        Password = Uri.UnescapeDataString(credentials[1]),
        SslMode = sslMode
    }.ConnectionString;
}