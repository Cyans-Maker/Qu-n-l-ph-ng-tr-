using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QLPT.Data;
using QLPT.Models;

namespace QLPT.Controllers;

public class ViolationsController : Controller
{
	private readonly QlptDbContext _db;

	public ViolationsController(QlptDbContext db)
	{
		_db = db;
	}

	public async Task<IActionResult> Index()
	{
		var list = await _db.ViolationReports.Include(v => v.Contract).ToListAsync();
		return View(list);
	}

	public IActionResult Create(int contractId)
	{
		return View(new ViolationReport { ContractId = contractId });
	}

	[HttpPost]
	public async Task<IActionResult> Create(ViolationReport model)
	{
		if (!ModelState.IsValid) return View(model);
		_db.ViolationReports.Add(model);
		await _db.SaveChangesAsync();
		return RedirectToAction(nameof(Index));
	}
}










