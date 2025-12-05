using System.ComponentModel.DataAnnotations;

namespace QLPT.Models;

public class Tenant
{
	public int Id { get; set; }

	[Required, MaxLength(100)]
	public string FullName { get; set; } = string.Empty;

	[Required, MaxLength(100)]
	public string Email { get; set; } = string.Empty;

	[MaxLength(20)]
	public string? Phone { get; set; }

    // Thuộc tính tạm khi là yêu cầu thuê chưa được duyệt
    public bool PendingApproval { get; set; } = false;
    public int? RequestedRoomId { get; set; }
    public string? NationalId { get; set; }
    public string? Note { get; set; }
    public string? RequestFilesJson { get; set; }
    public string? CoTenantIdsJson { get; set; }

    // Ràng buộc theo Chủ phòng quản lý
    public int? OwnerUserId { get; set; }
    public string? ApprovedRoomCode { get; set; }
    public string? ApprovedRoomName { get; set; }

	public ICollection<RentalContract> Contracts { get; set; } = new List<RentalContract>();
}



