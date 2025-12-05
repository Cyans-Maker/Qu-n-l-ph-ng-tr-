using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QLPT.Models;

public class RentalContract
{
	public int Id { get; set; }

	[Required]
	public int RoomId { get; set; }
	public Room? Room { get; set; }

	[Required]
	public int TenantId { get; set; }
	public Tenant? Tenant { get; set; }

	[DataType(DataType.Date)]
	public DateTime StartDate { get; set; }

	[DataType(DataType.Date)]
	public DateTime EndDate { get; set; }

	public bool IsActive { get; set; } = true;

	[MaxLength(500)]
	public string? Notes { get; set; }
}



