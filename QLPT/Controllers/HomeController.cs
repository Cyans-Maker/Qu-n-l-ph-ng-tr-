using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QLPT.Models;
using QLPT.Data;

namespace QLPT.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly QlptDbContext _db;

        public HomeController(ILogger<HomeController> logger, QlptDbContext db)
        {
            _logger = logger;
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            var today = DateTime.Today;
            var totalRooms = await _db.Rooms.AsNoTracking().CountAsync();
            var rentedRooms = await _db.Rooms.AsNoTracking().CountAsync(r => r.IsActive);
            var vacantRooms = totalRooms - rentedRooms;

            var activeContracts = await _db.RentalContracts.AsNoTracking()
                .CountAsync(c => c.IsActive && c.StartDate <= today && c.EndDate >= today);

            var totalTenants = await _db.Tenants.AsNoTracking().CountAsync();

            // Estimated revenue for this month: sum of base rent of all occupied rooms
            // This auto-updates immediately when a room is created/edited and marked as "Đã thuê"
            var estimatedRevenue = await _db.Rooms.AsNoTracking()
                .Where(r => r.IsActive)
                .Select(r => r.BaseMonthlyRent)
                .SumAsync();

            ViewBag.TotalRooms = totalRooms;
            ViewBag.RentedRooms = rentedRooms;
            ViewBag.VacantRooms = vacantRooms;
            ViewBag.ActiveContracts = activeContracts;
            ViewBag.TotalTenants = totalTenants;
            ViewBag.EstimatedRevenue = estimatedRevenue;
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
