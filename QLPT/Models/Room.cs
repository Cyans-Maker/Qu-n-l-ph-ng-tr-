using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QLPT.Models;

public class Room
{
	public int Id { get; set; }

	[Required, MaxLength(50)]
	public string Code { get; set; } = string.Empty; // Mã phòng duy nhất

	[Required, MaxLength(100)]
	public string Name { get; set; } = string.Empty; // Tên phòng dễ đọc

	[Range(1, 10000)]
	public double AreaSquareMeters { get; set; }

	[Column(TypeName = "decimal(18,2)")]
	public decimal BaseMonthlyRent { get; set; } // Có thể override theo phòng

	public bool IsActive { get; set; } = false;

    // Khi khách gửi yêu cầu thuê phòng -> chờ chủ phê duyệt
    public bool PendingRequest { get; set; } = false;

    // Ghi chú do chủ phòng nhập
    public string? Notes { get; set; }

    // Danh sách đường dẫn ảnh dạng JSON array (string[])
    public string? PhotoPaths { get; set; }

    // Chủ phòng tạo phòng (để hiển thị tên ngoài danh sách)
    public int? OwnerUserId { get; set; }

    [MaxLength(100)]
    public string? OwnerDisplayName { get; set; }

	public ICollection<RentalContract> Contracts { get; set; } = new List<RentalContract>();
}



