using System.ComponentModel.DataAnnotations.Schema;

namespace QLPT.Models;

public class Invoice
{
	public int Id { get; set; }
	public int RoomId { get; set; }
	public Room? Room { get; set; }

	public int? ContractId { get; set; }
	public RentalContract? Contract { get; set; }

	public int BillingYear { get; set; }
	public int BillingMonth { get; set; }

	[Column(TypeName = "decimal(18,2)")]
	public decimal RentAmount { get; set; }

	public int ElectricityUsed { get; set; }
	[Column(TypeName = "decimal(18,2)")]
	public decimal ElectricityAmount { get; set; }

	public int WaterUsed { get; set; }
	[Column(TypeName = "decimal(18,2)")]
	public decimal WaterAmount { get; set; }

	[Column(TypeName = "decimal(18,2)")]
	public decimal TotalAmount { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}



