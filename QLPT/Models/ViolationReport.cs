using System.ComponentModel.DataAnnotations;

namespace QLPT.Models;

public class ViolationReport
{
	public int Id { get; set; }
	public int ContractId { get; set; }
	public RentalContract? Contract { get; set; }

	[Required, MaxLength(200)]
	public string Title { get; set; } = string.Empty;

	[Required, MaxLength(2000)]
	public string Description { get; set; } = string.Empty;

	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

	public bool Resolved { get; set; }
}



