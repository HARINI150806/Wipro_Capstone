using BloodBankConnect.Contracts.Cloud;
using BloodBankConnect.Contracts.Security;
using BloodBankConnect.Web.Data;
using BloodBankConnect.Web.Filters;
using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Repositories.Implementations;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Routing;
using BloodBankConnect.Web.Services.Gateway;
using BloodBankConnect.Web.Services.Implementations;
using BloodBankConnect.Web.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddBloodBankCloudConfigAndSecrets();

var useGateway = builder.Configuration.GetValue<bool>("ApiGateway:UseGateway");
var gatewayBaseUrl = builder.Configuration["ApiGateway:BaseUrl"] ?? "http://localhost:5200/";

// EF Core SQL Server Configuration (used in M1 standalone mode)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<BloodBankDbContext>(options =>
    options.UseSqlServer(connectionString));

// Cookie Authentication + Session State
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(4);
    });

builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Route Constraint Registration
builder.Services.Configure<RouteOptions>(options =>
{
    options.ConstraintMap.Add("bloodgroup", typeof(BloodGroupRouteConstraint));
});

// Global Action Filter + MVC
builder.Services.AddScoped<AuditLoggingActionFilter>();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.AddService<AuditLoggingActionFilter>();
});

builder.Services.AddScoped<ICsvService, CsvService>();

if (useGateway)
{
    // Milestone 2: MVC consumes microservices through Ocelot API Gateway
    builder.Services.AddTransient<GatewayBearerTokenHandler>();

    void ConfigureGatewayClient(HttpClient client) => client.BaseAddress = new Uri(gatewayBaseUrl);

    builder.Services.AddHttpClient<IDonorService, GatewayDonorService>(ConfigureGatewayClient)
        .AddHttpMessageHandler<GatewayBearerTokenHandler>();
    builder.Services.AddHttpClient<IInventoryService, GatewayInventoryService>(ConfigureGatewayClient)
        .AddHttpMessageHandler<GatewayBearerTokenHandler>();
    builder.Services.AddHttpClient<IRequestService, GatewayRequestService>(ConfigureGatewayClient)
        .AddHttpMessageHandler<GatewayBearerTokenHandler>();
    builder.Services.AddHttpClient<ICampService, GatewayCampService>(ConfigureGatewayClient)
        .AddHttpMessageHandler<GatewayBearerTokenHandler>();
    builder.Services.AddHttpClient<IAuthService, GatewayAuthService>(ConfigureGatewayClient);
    builder.Services.AddHttpClient<IRepository<BloodGroup>, GatewayBloodGroupRepository>(ConfigureGatewayClient);
    builder.Services.AddHttpClient<IRepository<Hospital>, GatewayHospitalRepository>(ConfigureGatewayClient);
}
else
{
    // Milestone 1: Monolith EF Core Repositories + Services
    builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
    builder.Services.AddScoped<IDonorRepository, DonorRepository>();
    builder.Services.AddScoped<IBloodUnitRepository, BloodUnitRepository>();
    builder.Services.AddScoped<IRequestRepository, RequestRepository>();
    builder.Services.AddScoped<IDonationCampRepository, DonationCampRepository>();

    builder.Services.AddScoped<IDonorService, DonorService>();
    builder.Services.AddScoped<IInventoryService, InventoryService>();
    builder.Services.AddScoped<IRequestService, RequestService>();
    builder.Services.AddScoped<ICampService, CampService>();
    builder.Services.AddScoped<IAuthService, AuthService>();
}

var app = builder.Build();

if (!useGateway)
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<BloodBankDbContext>();
        await db.Database.MigrateAsync();
        await DbInitializer.SeedAsync(db, builder.Configuration);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Database migration/seeding skipped at startup. Ensure SQL Server is running and run 'dotnet ef database update'.");
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseBloodBankAppConfiguration();
app.UseSecurityHeaders();
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// Custom Conventional Route with Route Constraint
app.MapControllerRoute(
    name: "camps_by_year",
    pattern: "camps/{year:int:range(2020,2100)}/{action=Index}/{id?}",
    defaults: new { controller = "Camps" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
