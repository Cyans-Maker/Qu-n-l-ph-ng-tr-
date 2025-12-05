using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QLPT.Data;
using QLPT.Models;
using QLPT.Services.Billing;
using QLPT.Filters;
using QLPT.Utils;

namespace QLPT.Controllers;

public class InvoicesController : Controller
{
	private readonly QlptDbContext _db;
    private readonly IBillingService _billing;

    public InvoicesController(QlptDbContext db, IBillingService billing)
	{
		_db = db;
        _billing = billing;
	}

    [SessionAuthorize]
	public async Task<IActionResult> Index()
	{
        var query = _db.Invoices
            .Include(i => i.Room)
            .Include(i => i.Contract)!.ThenInclude(c => c!.Tenant)
            .OrderByDescending(i => i.CreatedAt)
            .AsQueryable();

        // Scope for landlord: only invoices of their rooms
        var role = HttpContext.Session.Get<string>("role");
        if (string.Equals(role, UserRole.Landlord.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            if (int.TryParse(HttpContext.Session.GetString("UserId"), out var uid))
            {
                query = query.Where(i => i.Room != null && i.Room.OwnerUserId == uid);
            }
            else
            {
                query = query.Where(i => false);
            }
        }
        else if (string.Equals(role, UserRole.Tenant.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            // Tenant sees invoices linked to their contract OR invoices of rooms they rent during the billed month
            if (int.TryParse(HttpContext.Session.GetString("UserId"), out var uid))
            {
                var account = await _db.UserAccounts.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uid);
                var mail = account?.Email ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(mail))
                {
                    query = query.Where(i =>
                        // direct link via Contract -> Tenant
                        (i.Contract != null && i.Contract.Tenant != null && i.Contract.Tenant.Email == mail)
                        // or inferred by room + month within tenant's contract period
                        || _db.RentalContracts.Any(c =>
                            c.RoomId == i.RoomId
                            && c.Tenant != null && c.Tenant.Email == mail
                            && (c.StartDate.Year * 100 + c.StartDate.Month) <= (i.BillingYear * 100 + i.BillingMonth)
                            && (c.EndDate.Year * 100 + c.EndDate.Month) >= (i.BillingYear * 100 + i.BillingMonth)
                        ));
                }
                else
                {
                    query = query.Where(i => false);
                }
            }
        }

        var list = await query.ToListAsync();
		return View(list);
	}

    [HttpPost]
    public async Task<IActionResult> CreateQuick(int roomId, int? contractId, int electricityUsed, int waterUsed)
    {
        var room = await _db.Rooms.FindAsync(roomId);
        if (room == null) return NotFound();

        // For demo: static billing tiers
        var settings = new BillingSettings(
            BasePricePerSquareMeter: 0,
            ElectricityTiers: new List<PriceTier> { new(999999, 3500) },
            WaterTiers: new List<PriceTier> { new(999999, 7000) }
        );
        var (rent, elecAmt, waterAmt, total) = _billing.CalculateMonthly(room, electricityUsed, waterUsed, settings);

        // Normalize/validate contract id: allow null when not provided or invalid
        int? validContractId = null;
        if (contractId.HasValue && contractId.Value > 0)
        {
            var exists = await _db.RentalContracts.AnyAsync(c => c.Id == contractId.Value);
            if (exists) validContractId = contractId.Value;
        }

        var now = DateTime.Now;
        var invoice = new Invoice
        {
            RoomId = roomId,
            ContractId = validContractId,
            BillingYear = now.Year,
            BillingMonth = now.Month,
            RentAmount = rent,
            ElectricityUsed = electricityUsed,
            ElectricityAmount = elecAmt,
            WaterUsed = waterUsed,
            WaterAmount = waterAmt,
            TotalAmount = total
        };
        _db.Invoices.Add(invoice);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Edit(int id)
    {
        var inv = await _db.Invoices.Include(i => i.Room).FirstOrDefaultAsync(i => i.Id == id);
        if (inv == null) return NotFound();
        var role = HttpContext.Session.Get<string>("role");
        if (string.Equals(role, UserRole.Landlord.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            if (!int.TryParse(HttpContext.Session.GetString("UserId"), out var uid) || inv.Room == null || inv.Room.OwnerUserId != uid)
            {
                return Forbid();
            }
        }
        return View(inv);
    }

    [HttpGet]
    [SessionAuthorize] // allow Admin/Landlord/Tenant to view
    public async Task<IActionResult> Details(int id)
    {
        var inv = await _db.Invoices
            .Include(i => i.Room)
            .Include(i => i.Contract)!.ThenInclude(c => c!.Tenant)
            .FirstOrDefaultAsync(i => i.Id == id);
        if (inv == null) return NotFound();

        var role = HttpContext.Session.Get<string>("role");
        if (string.Equals(role, UserRole.Landlord.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            if (!int.TryParse(HttpContext.Session.GetString("UserId"), out var uid) || inv.Room == null || inv.Room.OwnerUserId != uid)
            {
                return Forbid();
            }
        }
        else if (string.Equals(role, UserRole.Tenant.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            var uidStr = HttpContext.Session.GetString("UserId");
            if (!int.TryParse(uidStr, out var uid)) return Forbid();
            var account = await _db.UserAccounts.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uid);
            var mail = account?.Email ?? string.Empty;
            var isDirect = inv.Contract?.Tenant?.Email != null && string.Equals(inv.Contract.Tenant.Email, mail, StringComparison.OrdinalIgnoreCase);
            if (!isDirect)
            {
                var billKey = inv.BillingYear * 100 + inv.BillingMonth;
                var canSee = await _db.RentalContracts
                    .AnyAsync(c => c.RoomId == inv.RoomId
                                   && c.Tenant != null && c.Tenant.Email == mail
                                   && (c.StartDate.Year * 100 + c.StartDate.Month) <= billKey
                                   && (c.EndDate.Year * 100 + c.EndDate.Month) >= billKey);
                if (!canSee) return Forbid();
            }
        }
        return View(inv);
    }

    [HttpPost]
    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Edit(int id, Invoice model)
    {
        if (id != model.Id) return BadRequest();
        var inv = await _db.Invoices.Include(i => i.Room).FirstOrDefaultAsync(i => i.Id == id);
        if (inv == null) return NotFound();

        // Ownership check for landlord
        var role = HttpContext.Session.Get<string>("role");
        if (string.Equals(role, UserRole.Landlord.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            if (!int.TryParse(HttpContext.Session.GetString("UserId"), out var uid) || inv.Room == null || inv.Room.OwnerUserId != uid)
            {
                return Forbid();
            }
        }

        // Recalculate amounts using current billing settings
        var room = inv.Room ?? await _db.Rooms.FindAsync(inv.RoomId);
        if (room == null) return BadRequest();
        var settings = new BillingSettings(
            BasePricePerSquareMeter: 0,
            ElectricityTiers: new List<PriceTier> { new(999999, 3500) },
            WaterTiers: new List<PriceTier> { new(999999, 7000) }
        );
        var (rent, elecAmt, waterAmt, total) = _billing.CalculateMonthly(room, model.ElectricityUsed, model.WaterUsed, settings);

        inv.BillingYear = model.BillingYear;
        inv.BillingMonth = model.BillingMonth;
        inv.ElectricityUsed = model.ElectricityUsed;
        inv.WaterUsed = model.WaterUsed;
        inv.RentAmount = rent; // keep in sync with room price
        inv.ElectricityAmount = elecAmt;
        inv.WaterAmount = waterAmt;
        inv.TotalAmount = total;

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [SessionAuthorize(AllowedRoles = new[] { UserRole.Admin, UserRole.Landlord })]
    public async Task<IActionResult> Delete(int id)
    {
        var inv = await _db.Invoices.Include(i => i.Room).FirstOrDefaultAsync(i => i.Id == id);
        if (inv == null) return NotFound();
        var role = HttpContext.Session.Get<string>("role");
        if (string.Equals(role, UserRole.Landlord.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            if (!int.TryParse(HttpContext.Session.GetString("UserId"), out var uid) || inv.Room == null || inv.Room.OwnerUserId != uid)
            {
                return Forbid();
            }
        }
        _db.Invoices.Remove(inv);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
	}
}



