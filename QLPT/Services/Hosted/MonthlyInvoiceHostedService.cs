using Microsoft.EntityFrameworkCore;
using QLPT.Data;
using QLPT.Models;
using QLPT.Services.Billing;
using QLPT.Services.Email;

namespace QLPT.Services.Hosted;

public class MonthlyInvoiceHostedService : BackgroundService
{
	private readonly IServiceProvider _services;
	private readonly ILogger<MonthlyInvoiceHostedService> _logger;

	public MonthlyInvoiceHostedService(IServiceProvider services, ILogger<MonthlyInvoiceHostedService> logger)
	{
		_services = services;
		_logger = logger;
	}

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		// Run daily to ensure invoices generated each month
		while (!stoppingToken.IsCancellationRequested)
		{
			try
			{
				using var scope = _services.CreateScope();
				var db = scope.ServiceProvider.GetRequiredService<QlptDbContext>();
				var billing = scope.ServiceProvider.GetRequiredService<IBillingService>();
				var email = scope.ServiceProvider.GetRequiredService<IEmailSender>();
				var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

				var settings = LoadSettings(config);

				var now = DateTime.UtcNow;
				int year = now.Year; int month = now.Month;

				var activeContracts = await db.RentalContracts
					.Include(c => c.Room)
					.Include(c => c.Tenant)
					.Where(c => c.IsActive && c.StartDate <= now && c.EndDate >= now)
					.ToListAsync(stoppingToken);

				foreach (var contract in activeContracts)
				{
					bool exists = await db.Invoices.AnyAsync(i => i.ContractId == contract.Id && i.BillingYear == year && i.BillingMonth == month, stoppingToken);
					if (exists) continue;

					// Compute usage using last 2 readings of the month (simplified)
					var lastElec = await db.UtilityReadings.Where(r => r.RoomId == contract.RoomId && r.Type == UtilityType.Electricity)
						.OrderByDescending(r => r.CapturedAt).Take(2).ToListAsync(stoppingToken);
					var lastWater = await db.UtilityReadings.Where(r => r.RoomId == contract.RoomId && r.Type == UtilityType.Water)
						.OrderByDescending(r => r.CapturedAt).Take(2).ToListAsync(stoppingToken);

					int elecUsed = lastElec.Count == 2 ? Math.Max(0, lastElec[0].Value - lastElec[1].Value) : 0;
					int waterUsed = lastWater.Count == 2 ? Math.Max(0, lastWater[0].Value - lastWater[1].Value) : 0;

					var (rent, elecAmount, waterAmount, total) = billing.CalculateMonthly(contract.Room!, elecUsed, waterUsed, settings);

					var invoice = new Invoice
					{
						RoomId = contract.RoomId,
						ContractId = contract.Id,
						BillingYear = year,
						BillingMonth = month,
						RentAmount = rent,
						ElectricityUsed = elecUsed,
						ElectricityAmount = elecAmount,
						WaterUsed = waterUsed,
						WaterAmount = waterAmount,
						TotalAmount = total
					};
					db.Invoices.Add(invoice);
					await db.SaveChangesAsync(stoppingToken);

					await email.SendAsync(contract.Tenant!.Email, $"Hoa don thang {month}/{year}", $"<p>Tong tien: {total:n0} VND</p>", stoppingToken);
				}

				// Notify contracts ending within 7 days
				var soon = now.AddDays(7);
				var ending = await db.RentalContracts.Include(c => c.Tenant).Where(c => c.IsActive && c.EndDate <= soon && c.EndDate >= now).ToListAsync(stoppingToken);
				foreach (var c in ending)
				{
					await email.SendAsync(c.Tenant!.Email, "Hop dong sap het han", $"<p>Hop dong se het han vao {c.EndDate:dd/MM/yyyy}</p>", stoppingToken);
				}
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "Error in MonthlyInvoiceHostedService");
			}

			await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
		}
	}

	private static BillingSettings LoadSettings(IConfiguration config)
	{
		var elec = new List<PriceTier>();
		var water = new List<PriceTier>();
		foreach (var item in config.GetSection("Billing:ElectricityTiers").GetChildren())
		{
			elec.Add(new PriceTier(int.Parse(item["UntilKwh"]!), decimal.Parse(item["Price"]!)));
		}
		foreach (var item in config.GetSection("Billing:WaterTiers").GetChildren())
		{
			water.Add(new PriceTier(int.Parse(item["UntilM3"]!), decimal.Parse(item["Price"]!)));
		}
		return new BillingSettings(
			BasePricePerSquareMeter: decimal.Parse(config["Billing:BasePricePerSquareMeter"] ?? "50000"),
			ElectricityTiers: elec,
			WaterTiers: water
		);
	}
}










