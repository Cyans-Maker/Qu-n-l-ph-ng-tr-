using System.ComponentModel.DataAnnotations;

namespace QLPT.Models;

public class AccountViewModel
{
    [Display(Name = "Tên hiển thị")]
    public string? DisplayName { get; set; }

    [EmailAddress]
    public string? Email { get; set; }

    public string? Phone { get; set; }

    // Avatar: lưu tạm đường dẫn; upload thực hiện sau
    public IFormFile? Avatar { get; set; }

    // Change password
    [DataType(DataType.Password)]
    public string? CurrentPassword { get; set; }
    [DataType(DataType.Password)]
    public string? NewPassword { get; set; }
    [DataType(DataType.Password)]
    public string? ConfirmNewPassword { get; set; }
}









