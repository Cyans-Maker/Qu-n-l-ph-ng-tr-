using Microsoft.EntityFrameworkCore;
using QLPT.Filters;
var builder = WebApplication.CreateBuilder(args);

// Global culture: Vietnamese dd/MM/yyyy
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = new("vi-VN");
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = new("vi-VN");

// Database
builder.Services.AddDbContext<QLPT.Data.QlptDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("QlptDb")));

// Add services to the container.
builder.Services.AddControllersWithViews();

// Session services
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// App services
builder.Services.AddSingleton<QLPT.Services.Billing.IBillingService, QLPT.Services.Billing.TieredBillingService>();
builder.Services.AddScoped<QLPT.Services.Contracts.IContractService, QLPT.Services.Contracts.ContractService>();
builder.Services.AddSingleton<QLPT.Services.Anomaly.IAnomalyDetector, QLPT.Services.Anomaly.SimpleAnomalyDetector>();
builder.Services.AddSingleton<QLPT.Services.Email.IEmailSender, QLPT.Services.Email.MailKitEmailSender>();
builder.Services.AddHostedService<QLPT.Services.Hosted.MonthlyInvoiceHostedService>();

// Cookie auth
builder.Services.AddAuthentication(Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
    });

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Enable session before auth/MVC
app.UseSession();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Seed initial data
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<QLPT.Data.QlptDbContext>();
    await QLPT.Data.DbSeeder.SeedAsync(db);
}

app.Run();
