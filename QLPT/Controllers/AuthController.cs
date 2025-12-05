using System.Security.Claims;
using BCrypt.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QLPT.Data;
using QLPT.Models;
using QLPT.Utils;
using QLPT.Filters;
using System.Text.RegularExpressions;

namespace QLPT.Controllers;

public class AuthController : Controller
{
	private readonly QlptDbContext _db;

	public AuthController(QlptDbContext db)
	{
		_db = db;
	}

    [HttpGet]
    public async Task<IActionResult> Account()
    {
        var us = HttpContext.Session.Get<UserSession>("user");
        if (us == null) return RedirectToAction("Login");
        var user = await _db.UserAccounts.FirstAsync(u => u.Id == us.Id);
        var vm = new AccountViewModel
        {
            DisplayName = user.Username,
            Email = string.IsNullOrWhiteSpace(user.Email) ? (HttpContext.Session.Get<string>("email") ?? "") : user.Email,
            Phone = string.IsNullOrWhiteSpace(user.Phone) ? (HttpContext.Session.Get<string>("phone") ?? "") : user.Phone
        };
        ViewBag.AvatarUrl = HttpContext.Session.Get<string>("avatarUrl");
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Account(AccountViewModel model)
    {
        var us = HttpContext.Session.Get<UserSession>("user");
        if (us == null) return RedirectToAction("Login");
        if (!ModelState.IsValid) return View(model);

        // Basic email pattern check if provided
        if (!string.IsNullOrWhiteSpace(model.Email))
        {
            var emailPattern = new Regex(@"@", RegexOptions.IgnoreCase);
            if (!emailPattern.IsMatch(model.Email))
            {
                ModelState.AddModelError("Email", "Email phải chứa ký tự @");
                return View(model);
            }
        }

        var user = await _db.UserAccounts.FirstAsync(u => u.Id == us.Id);

        // Cập nhật tên hiển thị (dùng Username làm display cho đơn giản)
        if (!string.IsNullOrWhiteSpace(model.DisplayName))
            user.Username = model.DisplayName.Trim();

        // Lưu email/phone vào DB (chưa xác minh), đồng thời cập nhật session để hiển thị
        user.Email = model.Email;
        user.Phone = model.Phone;
        HttpContext.Session.Set("email", user.Email ?? string.Empty);
        HttpContext.Session.Set("phone", user.Phone ?? string.Empty);

        // Ở đây ta chỉ phản ánh tên vào session user để header đổi ngay
        HttpContext.Session.Set("user", new UserSession
        {
            Id = user.Id,
            Username = user.Username,
            Role = user.Role.ToString()
        });

        // Đổi mật khẩu nếu người dùng nhập
        if (!string.IsNullOrWhiteSpace(model.CurrentPassword)
            || !string.IsNullOrWhiteSpace(model.NewPassword)
            || !string.IsNullOrWhiteSpace(model.ConfirmNewPassword))
        {
            if (!BCrypt.Net.BCrypt.Verify(model.CurrentPassword ?? string.Empty, user.PasswordHash))
            {
                ModelState.AddModelError("", "Mật khẩu hiện tại không đúng");
                return View(model);
            }
            if (string.IsNullOrWhiteSpace(model.NewPassword) || model.NewPassword != model.ConfirmNewPassword)
            {
                ModelState.AddModelError("", "Mật khẩu mới và xác nhận không khớp");
                return View(model);
            }
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.NewPassword);
        }

        // Lưu avatar thực nếu người dùng chọn
        if (model.Avatar != null && model.Avatar.Length > 0)
        {
            var uploadsRoot = Path.Combine(Directory.GetCurrentDirectory(), "QLPT", "wwwroot", "uploads");
            if (!Directory.Exists(uploadsRoot)) Directory.CreateDirectory(uploadsRoot);
            var ext = Path.GetExtension(model.Avatar.FileName);
            var safeExt = string.IsNullOrWhiteSpace(ext) ? ".png" : ext;
            var fileName = $"user-{user.Id}-{DateTime.UtcNow:yyyyMMddHHmmss}{safeExt}";
            var fullPath = Path.Combine(uploadsRoot, fileName);
            using (var stream = System.IO.File.Create(fullPath))
            {
                await model.Avatar.CopyToAsync(stream);
            }
            var relative = $"/uploads/{fileName}";
            HttpContext.Session.Set("avatarUrl", relative);
            ViewBag.AvatarUrl = relative;
        }

        await _db.SaveChangesAsync();
        ViewBag.Saved = true;
        return View(model);
    }
	[HttpGet]
	public IActionResult Login(string? returnUrl = null)
	{
		ViewBag.ReturnUrl = returnUrl;
		return View();
	}

	[HttpPost]
	public async Task<IActionResult> Login(string username, string password, string? returnUrl = null)
	{
        var user = await _db.UserAccounts.FirstOrDefaultAsync(u => u.Username == username);
		if (user == null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
		{
			ModelState.AddModelError("", "Sai tài khoản hoặc mật khẩu");
			return View();
		}

		var claims = new List<Claim>
		{
			new Claim(ClaimTypes.Name, user.Username),
			new Claim(ClaimTypes.Role, user.Role.ToString()),
			new Claim("UserId", user.Id.ToString())
		};
		var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
		await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

        // Save to session for session-based guard
		HttpContext.Session.Set("user", new UserSession
		{
			Id = user.Id,
			Username = user.Username,
			Role = user.Role.ToString()
		});
        HttpContext.Session.SetString("UserId", user.Id.ToString());
        HttpContext.Session.Set("role", user.Role.ToString());
        user.LastSeenUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();
		return Redirect(returnUrl ?? Url.Action("Index", "Home")!);
	}

	[HttpGet]
	public IActionResult Register()
	{
		return View();
	}

	[HttpPost]
	public async Task<IActionResult> Register(string username, string email, string phone, string password, string confirmPassword)
	{
		if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
		{
			ModelState.AddModelError("", "Vui lòng nhập đầy đủ thông tin");
			return View();
		}
        var emailPattern = new Regex(@"@", RegexOptions.IgnoreCase);
        if (!emailPattern.IsMatch(email))
        {
            ModelState.AddModelError("Email", "Email phải chứa ký tự @");
            return View();
        }
		if (password != confirmPassword)
		{
			ModelState.AddModelError("", "Mật khẩu xác nhận không khớp");
			return View();
		}
		var existed = await _db.UserAccounts.AnyAsync(u => u.Username == username);
		if (existed)
		{
			ModelState.AddModelError("", "Tên đăng nhập đã tồn tại");
			return View();
		}
        var account = new UserAccount
		{
			Username = username,
			PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Role = Models.UserRole.Tenant,
            Email = email,
            Phone = phone
		};
		_db.UserAccounts.Add(account);
		await _db.SaveChangesAsync();

		// Lưu email/phone tạm để hiển thị ở trang tài khoản
		HttpContext.Session.Set("email", email);
		HttpContext.Session.Set("phone", phone ?? string.Empty);
		return RedirectToAction("Login");
	}

	public async Task<IActionResult> Logout()
	{
        // cập nhật trạng thái offline
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (int.TryParse(userIdStr, out var uid))
        {
            var db = HttpContext.RequestServices.GetRequiredService<QLPT.Data.QlptDbContext>();
            var acc = await db.UserAccounts.FindAsync(uid);
            if (acc != null)
            {
                acc.LastSeenUtc = DateTime.UtcNow.AddMinutes(-10); // coi như offline ngay
                await db.SaveChangesAsync();
            }
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Home");
	}

    [HttpGet]
    [Route("Account/AccessDenied")]
    public IActionResult AccessDenied(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [HttpGet]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin })]
    public async Task<IActionResult> Accounts()
    {
        // TODO: Có thể giới hạn quyền chỉ Admin
        var list = await _db.UserAccounts.AsNoTracking().OrderBy(u => u.Id).ToListAsync();
        return View(list);
    }

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin })]
    public async Task<IActionResult> DeleteAccount(int id)
    {
        var acc = await _db.UserAccounts.FindAsync(id);
        if (acc != null)
        {
            _db.UserAccounts.Remove(acc);
            await _db.SaveChangesAsync();
        }
        var current = HttpContext.Session.Get<UserSession>("user");
        if (current != null && current.Id == id)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }
        return RedirectToAction(nameof(Accounts));
    }

    [HttpGet]
    public IActionResult Upgrade()
    {
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> UpgradeConfirm(string plan, string duration)
    {
        var us = HttpContext.Session.Get<UserSession>("user");
        if (us == null) return RedirectToAction("Login");
        var user = await _db.UserAccounts.FirstAsync(u => u.Id == us.Id);
        // Chỉ nâng cấp từ khách (Tenant) lên Chủ phòng (Landlord)
        if (user.Role == UserRole.Tenant)
        {
            user.Role = UserRole.Landlord;
            await _db.SaveChangesAsync();
            HttpContext.Session.Set("role", user.Role.ToString());
            HttpContext.Session.Set("user", new UserSession { Id = user.Id, Username = user.Username, Role = user.Role.ToString() });
        }

        TempData["Upgraded"] = true;
        return RedirectToAction("Upgrade");
    }

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin })]
    public async Task<IActionResult> UpdateAccount(int id, string? username, string? email, string? phone, UserRole role)
    {
        var acc = await _db.UserAccounts.FindAsync(id);
        if (acc == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(email))
        {
            var emailPattern = new Regex(@"@", RegexOptions.IgnoreCase);
            if (!emailPattern.IsMatch(email))
            {
                TempData["Err"] = "Email phải chứa ký tự @";
                return RedirectToAction(nameof(Accounts));
            }
        }
        if (!string.IsNullOrWhiteSpace(username)) acc.Username = username.Trim();
        acc.Email = email;
        acc.Phone = phone;
        acc.Role = role;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Accounts));
    }

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin })]
    public async Task<IActionResult> AdminSetPassword(int id, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
        {
            TempData["Err"] = "Mật khẩu phải có ít nhất 6 ký tự";
            return RedirectToAction(nameof(Accounts));
        }
        var acc = await _db.UserAccounts.FindAsync(id);
        if (acc == null) return NotFound();
        acc.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await _db.SaveChangesAsync();
        TempData["Ok"] = "Đã cập nhật mật khẩu";
        return RedirectToAction(nameof(Accounts));
    }
}

