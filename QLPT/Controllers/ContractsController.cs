using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using QLPT.Filters;
using Microsoft.EntityFrameworkCore;
using QLPT.Data;
using QLPT.Models;
using QLPT.Services.Contracts;
using QLPT.Utils;

namespace QLPT.Controllers;

[SessionAuthorize]
public class ContractsController : Controller
{
	private readonly QlptDbContext _db;
	private readonly IContractService _contracts;

	public ContractsController(QlptDbContext db, IContractService contracts)
	{
		_db = db;
		_contracts = contracts; 
	}

    public async Task<IActionResult> Index()
    {
        var today = DateTime.Today;
        var query = _db.RentalContracts
            .Include(c => c.Room)
            .Include(c => c.Tenant)
            .AsNoTracking()
            .AsQueryable();

        var role = HttpContext.Session.Get<string>("role");
        if (string.Equals(role, UserRole.Landlord.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            if (int.TryParse(HttpContext.Session.GetString("UserId"), out var uid))
            {
                query = query.Where(c => c.Room != null && c.Room.OwnerUserId == uid);
            }
            else
            {
                query = query.Where(c => false);
            }
        }
        else if (string.Equals(role, UserRole.Tenant.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            // Match by email of current account
            var uidStr = HttpContext.Session.GetString("UserId");
            if (int.TryParse(uidStr, out var uid))
            {
                var current = await _db.UserAccounts.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uid);
                var mail = current?.Email ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(mail))
                {
                    query = query.Where(c => c.Tenant != null && c.Tenant.Email == mail);
                }
                else
                {
                    query = query.Where(c => false);
                }
            }
        }

        var list = await query.ToListAsync();

        // Stats for dashboard tiles
        ViewBag.ActiveContracts = list.Count(c => c.IsActive && c.StartDate <= today && c.EndDate >= today);
        ViewBag.TotalTenants = list.Select(c => c.TenantId).Distinct().Count();

        ViewBag.RoomId = new SelectList(await _db.Rooms.AsNoTracking().ToListAsync(), "Id", "Code");
        ViewBag.TenantId = new SelectList(await _db.Tenants.AsNoTracking().ToListAsync(), "Id", "FullName");
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> ActiveByRoom(int roomId)
    {
        var today = DateTime.Today;
        var contracts = await _db.RentalContracts
            .Where(c => c.RoomId == roomId && c.StartDate <= today && c.EndDate >= today && c.IsActive)
            .Select(c => new { c.Id, Tenant = c.Tenant!.FullName, c.StartDate, c.EndDate })
            .ToListAsync();
        return Json(contracts);
    }

    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Create(int? roomId = null)
	{
        var roomsQuery = _db.Rooms.AsQueryable();
        var role = HttpContext.Session.Get<string>("role");
        if (string.Equals(role, UserRole.Landlord.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            if (int.TryParse(HttpContext.Session.GetString("UserId"), out var uid))
            {
                roomsQuery = roomsQuery.Where(r => r.OwnerUserId == uid);
            }
        }
        var rooms = await roomsQuery.ToListAsync();
        ViewBag.RoomId = new SelectList(rooms, "Id", "Name", roomId);
        ViewBag.TenantId = new SelectList(await _db.Tenants.AsNoTracking().ToListAsync(), "Id", "FullName");
		return View(new RentalContract { StartDate = DateTime.Today, EndDate = DateTime.Today.AddMonths(6) });
	}

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Create(RentalContract model)
	{
		if (await _contracts.HasOverlapAsync(model.RoomId, model.StartDate, model.EndDate))
		{
			ModelState.AddModelError("", "Thời gian thuê bị trùng");
		}
        // Landlord can only create for their rooms
        var role = HttpContext.Session.Get<string>("role");
        if (string.Equals(role, UserRole.Landlord.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == model.RoomId);
            if (room == null || !int.TryParse(HttpContext.Session.GetString("UserId"), out var uid) || room.OwnerUserId != uid)
            {
                return Forbid();
            }
        }
		if (!ModelState.IsValid)
		{
			ViewBag.RoomId = new SelectList(await _db.Rooms.ToListAsync(), "Id", "Name", model.RoomId);
			ViewBag.TenantId = new SelectList(await _db.Tenants.ToListAsync(), "Id", "FullName", model.TenantId);
			return View(model);
		}
		_db.RentalContracts.Add(model);
		await _db.SaveChangesAsync();
		return RedirectToAction(nameof(Index));
	}

    [HttpGet]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Edit(int id)
	{
		var contract = await _db.RentalContracts.FindAsync(id);
		if (contract == null) return NotFound();
        var role = HttpContext.Session.Get<string>("role");
        if (string.Equals(role, UserRole.Landlord.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == contract.RoomId);
            if (room == null || !int.TryParse(HttpContext.Session.GetString("UserId"), out var uid) || room.OwnerUserId != uid)
            {
                return Forbid();
            }
        }
		ViewBag.RoomId = new SelectList(await _db.Rooms.ToListAsync(), "Id", "Name", contract.RoomId);
		ViewBag.TenantId = new SelectList(await _db.Tenants.ToListAsync(), "Id", "FullName", contract.TenantId);
		return View(contract);
	}

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Edit(int id, RentalContract model)
	{
		if (id != model.Id) return BadRequest();
		// Exclude current contract from overlap validation when editing
		if (await _contracts.HasOverlapAsync(model.RoomId, model.StartDate, model.EndDate, id))
		{
			ModelState.AddModelError("", "Thời gian thuê bị trùng");
		}
        var role = HttpContext.Session.Get<string>("role");
        if (string.Equals(role, UserRole.Landlord.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == model.RoomId);
            if (room == null || !int.TryParse(HttpContext.Session.GetString("UserId"), out var uid) || room.OwnerUserId != uid)
            {
                return Forbid();
            }
        }
		if (!ModelState.IsValid)
		{
			ViewBag.RoomId = new SelectList(await _db.Rooms.ToListAsync(), "Id", "Name", model.RoomId);
			ViewBag.TenantId = new SelectList(await _db.Tenants.ToListAsync(), "Id", "FullName", model.TenantId);
			return View(model);
		}
		// Update only editable fields to avoid overwriting unrelated data
		var existing = await _db.RentalContracts.FirstOrDefaultAsync(c => c.Id == id);
		if (existing == null) return NotFound();
		// Authorization already checked above based on model.RoomId; ensure consistency if room changed
		existing.RoomId = model.RoomId;
		existing.TenantId = model.TenantId;
		existing.StartDate = model.StartDate;
		existing.EndDate = model.EndDate;
		existing.IsActive = model.IsActive;
		existing.Notes = model.Notes;
		_db.RentalContracts.Update(existing);
		await _db.SaveChangesAsync();
		return RedirectToAction(nameof(Index));
	}

    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Delete(int id)
	{
		var c = await _db.RentalContracts.FindAsync(id);
		if (c == null) return NotFound();
        var role = HttpContext.Session.Get<string>("role");
        if (string.Equals(role, UserRole.Landlord.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == c.RoomId);
            if (room == null || !int.TryParse(HttpContext.Session.GetString("UserId"), out var uid) || room.OwnerUserId != uid)
            {
                return Forbid();
            }
        }
		_db.Remove(c);
		await _db.SaveChangesAsync();
		return RedirectToAction(nameof(Index));
	}
}



