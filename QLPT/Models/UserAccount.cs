using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QLPT.Models;

public class UserAccount
{
	public int Id { get; set; }

	[Required, MaxLength(100)]
	public string Username { get; set; } = string.Empty;

	[Required, MaxLength(200)]
	public string PasswordHash { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Email { get; set; }

    [MaxLength(30)]
    public string? Phone { get; set; }

	public UserRole Role { get; set; } = UserRole.Tenant;

	public int? TenantId { get; set; }
	public Tenant? Tenant { get; set; }

    // Audit fields
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastSeenUtc { get; set; }
}



