using QLPT.Models;

namespace QLPT.Services.Billing;

public interface IBillingService
{
	/// <summary>
	/// Tính tiền thuê, điện, nước và tổng tiền theo bậc giá.
	/// </summary>
	/// <returns>(rent, electricityAmount, waterAmount, total)</returns>
	(decimal rent, decimal electricityAmount, decimal waterAmount, decimal total) CalculateMonthly(
		Room room,
		int electricityUsed,
		int waterUsed,
		BillingSettings settings);
}









