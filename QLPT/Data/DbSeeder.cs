using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
using QLPT.Models;

namespace QLPT.Data;

public static class DbSeeder
{
	public static async Task SeedAsync(QlptDbContext db)
	{
		await db.Database.MigrateAsync();

		if (!await db.Rooms.AnyAsync())
		{
			db.Rooms.AddRange(
				new Room { Code = "P101", Name = "Phòng 101", AreaSquareMeters = 20, BaseMonthlyRent = 3000000 },
				new Room { Code = "P102", Name = "Phòng 102", AreaSquareMeters = 25, BaseMonthlyRent = 3500000 }
			);
		}

		if (!await db.Tenants.AnyAsync())
		{
			var t = new Tenant { FullName = "Nguyen Van A", Email = "tenant@example.com", Phone = "0900000000" };
			db.Tenants.Add(t);
		}

        if (!await db.UserAccounts.AnyAsync())
        {
            db.UserAccounts.AddRange(
                new UserAccount { Username = "admin", PasswordHash = BCrypt.Net.BCrypt.HashPassword("admin123"), Role = UserRole.Admin },
                new UserAccount { Username = "landlord", PasswordHash = BCrypt.Net.BCrypt.HashPassword("123456"), Role = UserRole.Landlord },
                new UserAccount { Username = "tenant", PasswordHash = BCrypt.Net.BCrypt.HashPassword("123456"), Role = UserRole.Tenant }
            );
        }

        // Đảm bảo luôn có admin kể cả khi DB đã có dữ liệu từ trước
        if (!await db.UserAccounts.AnyAsync(u => u.Username == "admin"))
        {
            db.UserAccounts.Add(new UserAccount
            {
                Username = "admin",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("admin123"),
                Role = UserRole.Admin
            });
        }

        await db.SaveChangesAsync();
	}
}



