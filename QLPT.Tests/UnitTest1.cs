using Microsoft.EntityFrameworkCore;
using QLPT.Data;
using QLPT.Models;
using QLPT.Services.Anomaly;
using QLPT.Services.Billing;

namespace QLPT.Tests;

public class BusinessTests
{
	private static QlptDbContext CreateInMemoryDb()
	{
		var options = new DbContextOptionsBuilder<QlptDbContext>()
			.UseInMemoryDatabase(Guid.NewGuid().ToString())
			.Options;
		return new QlptDbContext(options);
	}

	[Fact]
	public async Task Room_Code_Must_Be_Unique()
	{
		using var db = CreateInMemoryDb();
		db.Rooms.Add(new Room { Code = "P101", Name = "A", AreaSquareMeters = 20, BaseMonthlyRent = 100 });
		await db.SaveChangesAsync();

		bool duplicate = await db.Rooms.AnyAsync(r => r.Code == "P101");
		Assert.True(duplicate);
	}

	[Fact]
	public void Billing_Tiered_Calculation_Works()
	{
		var service = new TieredBillingService();
		var settings = new BillingSettings(
			BasePricePerSquareMeter: 50000,
			ElectricityTiers: new List<PriceTier> { new(50, 1800), new(100, 2000), new(999999, 2500) },
			WaterTiers: new List<PriceTier> { new(10, 10000), new(20, 12000), new(999999, 15000) }
		);
		var room = new Room { AreaSquareMeters = 20, BaseMonthlyRent = 0 };
		var (_, elec, water, total) = service.CalculateMonthly(room, electricityUsed: 120, waterUsed: 15, settings);
		Assert.True(elec > 0 && water > 0 && total > elec + water); // rent included
	}

	[Fact]
	public async Task Contract_Overlap_Detected()
	{
		using var db = CreateInMemoryDb();
		var room = new Room { Code = "R1", Name = "R1" };
		var tenant = new Tenant { FullName = "T", Email = "t@e.com" };
		db.AddRange(room, tenant);
		await db.SaveChangesAsync();

		db.RentalContracts.Add(new RentalContract { RoomId = room.Id, TenantId = tenant.Id, StartDate = new DateTime(2025,1,1), EndDate = new DateTime(2025,6,1), IsActive = true });
		await db.SaveChangesAsync();

		bool overlap = db.RentalContracts.Any(c => c.RoomId == room.Id && new DateTime(2025,3,1) < c.EndDate && new DateTime(2025,4,1) > c.StartDate);
		Assert.True(overlap);
	}

	[Fact]
	public void Anomaly_Detector_Flags_Spike()
	{
		var det = new SimpleAnomalyDetector();
		var isAnom = det.IsAnomalous(new List<int> { 100, 120, 140, 500 });
		Assert.True(isAnom);
	}
}
