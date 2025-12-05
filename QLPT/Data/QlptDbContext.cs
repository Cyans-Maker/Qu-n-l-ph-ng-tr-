using Microsoft.EntityFrameworkCore;
using QLPT.Models;

namespace QLPT.Data;

public class QlptDbContext : DbContext
{
	public QlptDbContext(DbContextOptions<QlptDbContext> options) : base(options)
	{
	}

	public DbSet<Room> Rooms => Set<Room>();
	public DbSet<Tenant> Tenants => Set<Tenant>();
	public DbSet<RentalContract> RentalContracts => Set<RentalContract>();
	public DbSet<UtilityReading> UtilityReadings => Set<UtilityReading>();
	public DbSet<Invoice> Invoices => Set<Invoice>();
	public DbSet<ViolationReport> ViolationReports => Set<ViolationReport>();
	public DbSet<UserAccount> UserAccounts => Set<UserAccount>();

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		base.OnModelCreating(modelBuilder);

		modelBuilder.Entity<Room>()
			.HasIndex(r => r.Code)
			.IsUnique();

		modelBuilder.Entity<RentalContract>()
			.HasIndex(c => new { c.RoomId, c.StartDate, c.EndDate });

		// Contract overlap check will be in service/business logic
	}
}



