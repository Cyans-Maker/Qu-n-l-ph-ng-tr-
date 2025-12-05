using System.ComponentModel.DataAnnotations;

namespace QLPT.Models;

public class UtilityReading
{
	public int Id { get; set; }

	public int RoomId { get; set; }
	public Room? Room { get; set; }

	public UtilityType Type { get; set; }

	public int Value { get; set; } // kWh or m3 cumulative

	public DateTime CapturedAt { get; set; } = DateTime.UtcNow;

	[MaxLength(255)]
	public string? ImagePath { get; set; }
}



