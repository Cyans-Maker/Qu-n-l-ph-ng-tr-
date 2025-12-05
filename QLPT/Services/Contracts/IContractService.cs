using QLPT.Models;

namespace QLPT.Services.Contracts;

public interface IContractService
{
	Task<bool> HasOverlapAsync(int roomId, DateTime start, DateTime end, int? excludeContractId = null);
}










