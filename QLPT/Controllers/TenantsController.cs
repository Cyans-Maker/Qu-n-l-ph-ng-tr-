using Microsoft.AspNetCore.Mvc;
using QLPT.Filters;
using Microsoft.EntityFrameworkCore;
using QLPT.Data;
using QLPT.Models;

namespace QLPT.Controllers;

[SessionAuthorize]
public class TenantsController : Controller
{
	private readonly QlptDbContext _db;
    private bool IsOwnedByCurrentLandlord(Tenant t)
    {
        var role = HttpContext.Session.GetString("role");
        if (role == UserRole.Admin.ToString()) return true;
        if (role != UserRole.Landlord.ToString()) return false;
        var userIdStr = HttpContext.Session.GetString("UserId");
        if (!int.TryParse(userIdStr, out var userId)) return false;
        if (t.OwnerUserId == userId) return true;
        if (t.RequestedRoomId.HasValue)
        {
            return _db.Rooms.Any(r => r.Id == t.RequestedRoomId.Value && r.OwnerUserId == userId);
        }
        if (!string.IsNullOrWhiteSpace(t.ApprovedRoomCode))
        {
            return _db.Rooms.Any(r => r.Code == t.ApprovedRoomCode && r.OwnerUserId == userId);
        }
        return false;
    }

	public TenantsController(QlptDbContext db)
	{
		_db = db;
	}

    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Index()
	{
        var role = HttpContext.Session.GetString("role");
        IQueryable<Tenant> q = _db.Tenants;
        if (role == UserRole.Landlord.ToString())
        {
            var userIdStr = HttpContext.Session.GetString("UserId");
            if (int.TryParse(userIdStr, out var userId))
            {
                q = q.Where(t => t.OwnerUserId == userId);
            }
        }
        var list = await q.AsNoTracking().ToListAsync();
		return View(list);
	}

    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public IActionResult Create() => View(new Tenant());

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Create(Tenant model)
	{
		if (!ModelState.IsValid) return View(model);
		// Force ownership to the current landlord when creating manually
		var role = HttpContext.Session.GetString("role");
		if (role == UserRole.Landlord.ToString())
		{
			var userIdStr = HttpContext.Session.GetString("UserId");
			if (int.TryParse(userIdStr, out var userId))
			{
				model.OwnerUserId = userId;
			}
		}
		_db.Tenants.Add(model);
		await _db.SaveChangesAsync();
		return RedirectToAction(nameof(Index));
	}

    [HttpGet]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Edit(int id)
	{
		var tenant = await _db.Tenants.FindAsync(id);
        if (tenant == null) return NotFound();
        if (!IsOwnedByCurrentLandlord(tenant)) return Forbid();
		return View(tenant);
	}

    [HttpGet]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Details(int id)
    {
		var tenant = await _db.Tenants.FindAsync(id);
        if (tenant == null) return NotFound();
        if (!IsOwnedByCurrentLandlord(tenant)) return Forbid();
        // Resolve co-tenant display names from stored IDs
        List<int> coIds = new();
        if (!string.IsNullOrWhiteSpace(tenant.CoTenantIdsJson))
        {
            try { coIds = System.Text.Json.JsonSerializer.Deserialize<List<int>>(tenant.CoTenantIdsJson) ?? new List<int>(); }
            catch { coIds = new List<int>(); }
        }
        if (coIds.Count > 0)
        {
            var users = await _db.UserAccounts.Where(u => coIds.Contains(u.Id)).Select(u => new { u.Username, u.Email }).ToListAsync();
            ViewBag.CoTenantNames = users.Select(u => string.IsNullOrWhiteSpace(u.Email) ? u.Username : $"{u.Username} ({u.Email})").ToList();
        }
        return View(tenant);
    }

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Edit(int id, Tenant model)
	{
		if (id != model.Id) return BadRequest();
		if (!ModelState.IsValid) return View(model);
        if (!IsOwnedByCurrentLandlord(model)) return Forbid();
		_db.Update(model);
		await _db.SaveChangesAsync();
		return RedirectToAction(nameof(Index));
	}

    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Delete(int id)
	{
		var t = await _db.Tenants.FindAsync(id);
        if (t == null) return NotFound();
        // Allow Admin; For Landlord ensure tenant belongs to them. If tenant is legacy (no owner), allow deletion.
        var role = HttpContext.Session.GetString("role");
        if (role == UserRole.Landlord.ToString())
        {
            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out var userId)) return RedirectToAction("AccessDenied", "Auth");
            var owned = IsOwnedByCurrentLandlord(t) || t.OwnerUserId == null; // relax for legacy/orphan records
            if (!owned) return RedirectToAction("AccessDenied", "Auth");
        }

        // Nếu khách đang thuê, mở lại phòng: đặt Trống và bỏ chờ duyệt
        if (t.RequestedRoomId.HasValue)
        {
            var room = await _db.Rooms.FindAsync(t.RequestedRoomId.Value);
            if (room != null)
            {
                room.IsActive = false;
                room.PendingRequest = false;
            }
        }
        else if (!string.IsNullOrWhiteSpace(t.ApprovedRoomCode))
        {
            var roomByCode = await _db.Rooms.FirstOrDefaultAsync(r => r.Code == t.ApprovedRoomCode);
            if (roomByCode != null)
            {
                roomByCode.IsActive = false;
                roomByCode.PendingRequest = false;
            }
        }

        // Xóa dữ liệu phụ thuộc để tránh lỗi ràng buộc FK (Invoices -> RentalContracts -> Tenant)
        var contracts = await _db.RentalContracts.Where(c => c.TenantId == id).ToListAsync();
        if (contracts.Count > 0)
        {
            var contractIds = contracts.Select(c => (int?)c.Id).ToList();
            var invoices = await _db.Invoices.Where(i => contractIds.Contains(i.ContractId)).ToListAsync();
            _db.Invoices.RemoveRange(invoices);
            _db.RentalContracts.RemoveRange(contracts);
        }

        _db.Tenants.Remove(t);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
	}

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Approve(int id)
    {
		var t = await _db.Tenants.FindAsync(id);
        if (t == null) return NotFound();
        // If landlord, ensure ownership; normalize OwnerUserId for older records
        var role = HttpContext.Session.GetString("role");
        if (role == UserRole.Landlord.ToString())
        {
            var userIdStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(userIdStr, out var userId)) return RedirectToAction("AccessDenied", "Auth");
            var owns = IsOwnedByCurrentLandlord(t);
            if (!owns) return RedirectToAction("AccessDenied", "Auth");
            if (t.OwnerUserId != userId) t.OwnerUserId = userId;
        }
        t.PendingApproval = false;
        if (t.RequestedRoomId.HasValue)
        {
            var room = await _db.Rooms.FindAsync(t.RequestedRoomId.Value);
            if (room != null)
            {
                t.ApprovedRoomCode = room.Code;
                t.ApprovedRoomName = room.Name;
                // Gắn quyền sở hữu về chủ phòng của căn phòng
                t.OwnerUserId = room.OwnerUserId;
                room.PendingRequest = false;
                room.IsActive = true; // đã thuê
            }
        }
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Reject(int id)
    {
		var t = await _db.Tenants.FindAsync(id);
        if (t == null) return NotFound();
        // Ownership check for landlord
        var role = HttpContext.Session.GetString("role");
        if (role == UserRole.Landlord.ToString() && !IsOwnedByCurrentLandlord(t))
        {
            return RedirectToAction("AccessDenied", "Auth");
        }
        // reset trạng thái phòng về trống
        if (t.RequestedRoomId.HasValue)
        {
            var room = await _db.Rooms.FindAsync(t.RequestedRoomId.Value);
            if (room != null)
            {
                room.PendingRequest = false;
                room.IsActive = false; // trống
            }
        }
        _db.Tenants.Remove(t);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}



