namespace QLPT.Services.Billing;

public record PriceTier(int Until, decimal Price);

public record BillingSettings(
	decimal BasePricePerSquareMeter,
	IReadOnlyList<PriceTier> ElectricityTiers,
	IReadOnlyList<PriceTier> WaterTiers
);



