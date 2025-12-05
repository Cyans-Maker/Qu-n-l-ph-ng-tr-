using QLPT.Models;

namespace QLPT.Services.Billing;

public class TieredBillingService : IBillingService
{
	public (decimal rent, decimal electricityAmount, decimal waterAmount, decimal total) CalculateMonthly(Room room, int electricityUsed, int waterUsed, BillingSettings settings)
	{
		decimal rent = room.BaseMonthlyRent > 0
			? room.BaseMonthlyRent
			: (decimal)room.AreaSquareMeters * settings.BasePricePerSquareMeter;

		decimal electricity = CalculateTiers(electricityUsed, settings.ElectricityTiers);
		decimal water = CalculateTiers(waterUsed, settings.WaterTiers);

		decimal total = rent + electricity + water;
		return (rent, electricity, water, total);
	}

	private static decimal CalculateTiers(int usage, IReadOnlyList<PriceTier> tiers)
	{
		int remaining = usage;
		int previousCap = 0;
		decimal amount = 0;
		foreach (var tier in tiers)
		{
			int tierSize = Math.Max(0, Math.Min(remaining, tier.Until - previousCap));
			amount += tierSize * tier.Price;
			remaining -= tierSize;
			previousCap = tier.Until;
			if (remaining <= 0) break;
		}
		return amount;
	}
}










