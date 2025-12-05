using Microsoft.AspNetCore.Mvc;
using QLPT.Filters;
using Microsoft.EntityFrameworkCore;
using QLPT.Data;
using QLPT.Models;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using System.Text.RegularExpressions;
using System.Globalization;

namespace QLPT.Controllers;

[SessionAuthorize]
public class RoomsController : Controller
{
    private readonly QlptDbContext _db;
    private readonly IWebHostEnvironment _env;

    public RoomsController(QlptDbContext db, IWebHostEnvironment env)
	{
        _db = db;
        _env = env;
	}

	public async Task<IActionResult> Index()
	{
		var rooms = await _db.Rooms.AsNoTracking().ToListAsync();
		return View(rooms);
	}

    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public IActionResult Create()
	{
		return View(new Room());
	}

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Create(Room model, List<IFormFile>? photos, string? notes)
	{
		if (await _db.Rooms.AnyAsync(r => r.Code == model.Code))
		{
			ModelState.AddModelError(nameof(Room.Code), "Mã phòng đã tồn tại");
		}
        // Normalize price input (accept both "," and "." formats, allow thousand separators)
        var rentRawCreate = Request?.Form[nameof(Room.BaseMonthlyRent)].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(rentRawCreate))
        {
            var normalized = rentRawCreate.Replace(" ", string.Empty)
                                          .Replace(".", string.Empty)
                                          .Replace(",", ".");
            if (decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var rentVal))
            {
                ModelState.Remove(nameof(Room.BaseMonthlyRent));
                model.BaseMonthlyRent = rentVal;
            }
        }
		if (!ModelState.IsValid) return View(model);
        model.Notes = notes;
        // Ensure new room defaults to 'Trống'
        model.IsActive = false;
        // Gắn chủ phòng tạo phòng
        if (int.TryParse(HttpContext.Session.GetString("UserId"), out var uid))
        {
            model.OwnerUserId = uid;
            // Lấy tên hiển thị từ tài khoản
            var owner = await _db.UserAccounts.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uid);
            model.OwnerDisplayName = owner?.Username;
        }
        _db.Rooms.Add(model);
        await _db.SaveChangesAsync();

        // Save photos after we have an Id
        var photosToAdd = (photos != null && photos.Count > 0)
            ? photos
            : (Request?.Form.Files != null && Request.Form.Files.Count > 0) ? Request.Form.Files.ToList() : null;
        if (photosToAdd != null && photosToAdd.Count > 0)
        {
            var paths = new List<string>();
            var uploadRoot = Path.Combine(_env.WebRootPath, "uploads", "rooms", model.Id.ToString());
            Directory.CreateDirectory(uploadRoot);
            foreach (var file in photosToAdd.Take(5))
            {
                if (file.Length <= 0) continue;
                var fileName = Path.GetRandomFileName() + Path.GetExtension(file.FileName);
                var dest = Path.Combine(uploadRoot, fileName);
                using (var stream = System.IO.File.Create(dest))
                {
                    await file.CopyToAsync(stream);
                }
                var publicPath = $"/uploads/rooms/{model.Id}/{fileName}";
                paths.Add(publicPath);
            }
            model.PhotoPaths = JsonSerializer.Serialize(paths);
            await _db.SaveChangesAsync();
        }
		return RedirectToAction(nameof(Index));
	}

    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Edit(int id)
	{
		var room = await _db.Rooms.FindAsync(id);
		if (room == null) return NotFound();
		return View(room);
	}

    // View-only details for all authenticated users
    public async Task<IActionResult> Details(int id)
    {
        var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id);
        if (room == null) return NotFound();
        return View(room);
    }

    [HttpPost]
    [SessionAuthorize] // chỉ cần đăng nhập (Tenant/others) để gửi yêu cầu
    public async Task<IActionResult> RequestRent(int roomId, string fullName, string phone, string email, string? nationalId, string? note, List<IFormFile>? attachments, List<int>? coTenants)
    {
        var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roomId);
        if (room == null) return NotFound();

        // Validate email and CCCD (nationalId)
        var emailPattern = new Regex(@"@", RegexOptions.IgnoreCase);
        if (string.IsNullOrWhiteSpace(email) || !emailPattern.IsMatch(email))
        {
            TempData["rent_error"] = "Email không hợp lệ. Vui lòng nhập đúng định dạng (ten@domain.com).";
            return RedirectToAction(nameof(Index));
        }
        var idDigitsOnly = !string.IsNullOrWhiteSpace(nationalId) && Regex.IsMatch(nationalId, @"^\d{9,12}$");
        if (!idDigitsOnly)
        {
            TempData["rent_error"] = "CCCD phải là số (9-12 chữ số), không chứa chữ/ký hiệu.";
            return RedirectToAction(nameof(Index));
        }

        var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        var baseDir = Path.Combine(_env.WebRootPath, "uploads", "requests", roomId.ToString(), stamp);
        Directory.CreateDirectory(baseDir);

        var files = new List<string>();
        if (attachments != null)
        {
            foreach (var f in attachments.Take(6))
            {
                if (f.Length <= 0) continue;
                var fileName = Path.GetRandomFileName() + Path.GetExtension(f.FileName);
                var dest = Path.Combine(baseDir, fileName);
                using (var s = System.IO.File.Create(dest))
                {
                    await f.CopyToAsync(s);
                }
                files.Add($"/uploads/requests/{roomId}/{stamp}/{fileName}");
            }
        }

        // Tạo bản ghi Tenant ở trạng thái chờ duyệt để chủ thấy trong danh sách
        var pendingTenant = new QLPT.Models.Tenant
        {
            FullName = fullName,
            Email = email,
            Phone = phone,
            PendingApproval = true,
            RequestedRoomId = roomId,
            NationalId = nationalId,
            Note = note,
            // Gắn về chủ phòng của căn phòng được yêu cầu, không phải người gửi yêu cầu
            OwnerUserId = room.OwnerUserId
        };
        pendingTenant.RequestFilesJson = JsonSerializer.Serialize(files);
        pendingTenant.CoTenantIdsJson = coTenants != null ? JsonSerializer.Serialize(coTenants) : null;
        _db.Tenants.Add(pendingTenant);
        // set trạng thái phòng sang chờ phê duyệt
        var roomPending = await _db.Rooms.FindAsync(roomId);
        if (roomPending != null)
        {
            roomPending.PendingRequest = true;
        }
        await _db.SaveChangesAsync();

        var payload = new
        {
            roomId,
            roomCode = room.Code,
            fullName,
            phone,
            email,
            nationalId,
            note,
            atUtc = DateTime.UtcNow,
            files,
            coTenants
        };
        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        await System.IO.File.WriteAllTextAsync(Path.Combine(baseDir, "request.json"), json);

        TempData["rent_success"] = "Đã gửi yêu cầu. Chủ phòng sẽ liên hệ lại sớm.";
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Edit(int id, Room model, List<IFormFile>? photos, string? notes)
    {
        if (id != model.Id) return BadRequest();
        if (await _db.Rooms.AnyAsync(r => r.Code == model.Code && r.Id != id))
        {
            ModelState.AddModelError(nameof(Room.Code), "Mã phòng đã tồn tại");
        }
        // Allow saving even if price field uses separators/locale; do not force change
        var rentRaw = Request?.Form[nameof(Room.BaseMonthlyRent)].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(rentRaw))
        {
            var normalized = rentRaw.Replace(" ", string.Empty)
                                    .Replace(".", string.Empty)
                                    .Replace(",", ".");
            if (decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var rentVal))
            {
                ModelState.Remove(nameof(Room.BaseMonthlyRent));
                model.BaseMonthlyRent = rentVal;
            }
        }
        if (!ModelState.IsValid) return View(model);

        var entity = await _db.Rooms.FindAsync(id);
        if (entity == null) return NotFound();

        // Update scalar fields only
        entity.Code = model.Code;
        entity.Name = model.Name;
        entity.AreaSquareMeters = model.AreaSquareMeters;
        entity.BaseMonthlyRent = model.BaseMonthlyRent;
        entity.IsActive = model.IsActive;
        entity.Notes = notes ?? entity.Notes;

        // Existing photos
        var list = new List<string>();
        if (!string.IsNullOrWhiteSpace(entity.PhotoPaths))
        {
            try { list = JsonSerializer.Deserialize<List<string>>(entity.PhotoPaths) ?? new List<string>(); }
            catch { list = new List<string>(); }
        }
        var photosToAdd = (photos != null && photos.Count > 0)
            ? photos
            : (Request?.Form.Files != null && Request.Form.Files.Count > 0) ? Request.Form.Files.ToList() : null;
        if (photosToAdd != null && photosToAdd.Count > 0)
        {
            var uploadRoot = Path.Combine(_env.WebRootPath, "uploads", "rooms", entity.Id.ToString());
            Directory.CreateDirectory(uploadRoot);
            var slots = Math.Max(0, 5 - list.Count);
            foreach (var file in photosToAdd.Take(slots))
            {
                if (file.Length <= 0) continue;
                var fileName = Path.GetRandomFileName() + Path.GetExtension(file.FileName);
                var dest = Path.Combine(uploadRoot, fileName);
                using (var stream = System.IO.File.Create(dest))
                {
                    await file.CopyToAsync(stream);
                }
                var publicPath = $"/uploads/rooms/{entity.Id}/{fileName}";
                list.Add(publicPath);
            }
        }
        entity.PhotoPaths = JsonSerializer.Serialize(list.Take(5).ToList());
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> DeletePhoto(int id, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return BadRequest();
        var room = await _db.Rooms.FindAsync(id);
        if (room == null) return NotFound();

        var list = new List<string>();
        if (!string.IsNullOrWhiteSpace(room.PhotoPaths))
        {
            try { list = JsonSerializer.Deserialize<List<string>>(room.PhotoPaths) ?? new List<string>(); }
            catch { list = new List<string>(); }
        }

        // Only allow deleting inside the room folder
        var expectedPrefix = $"/uploads/rooms/{id}/";
        if (!path.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase)) return BadRequest();

        var removed = list.Remove(path);
        if (removed)
        {
            var physical = Path.Combine(_env.WebRootPath, path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            try { if (System.IO.File.Exists(physical)) System.IO.File.Delete(physical); } catch { /* ignore IO errors */ }
            room.PhotoPaths = JsonSerializer.Serialize(list);
            await _db.SaveChangesAsync();
        }
        return Json(new { ok = true });
    }

    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Delete(int id)
	{
		var room = await _db.Rooms.FindAsync(id);
		if (room == null) return NotFound();
		_db.Rooms.Remove(room);
		await _db.SaveChangesAsync();
		return RedirectToAction(nameof(Index));
	}

    [HttpPost]
    [ValidateAntiForgeryToken]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> SetStatus(int id, bool active)
	{
		var room = await _db.Rooms.FindAsync(id);
		if (room == null) return NotFound();
		room.IsActive = active;
		await _db.SaveChangesAsync();
		return RedirectToAction(nameof(Index));
	}
}



