using Microsoft.EntityFrameworkCore;
using QLPT.Data;

namespace QLPT.Services.Contracts;

public class ContractService : IContractService
{
	private readonly QlptDbContext _db;

	public ContractService(QlptDbContext db)
	{
		_db = db;
	}

	public Task<bool> HasOverlapAsync(int roomId, DateTime start, DateTime end, int? excludeContractId = null)
	{
		return _db.RentalContracts
			.Where(c => c.RoomId == roomId && (excludeContractId == null || c.Id != excludeContractId))
			.AnyAsync(c => start < c.EndDate && end > c.StartDate);
	}
}










