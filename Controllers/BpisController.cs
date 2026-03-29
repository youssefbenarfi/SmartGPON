// ============================================================
// SmartGPON — Controllers/BpisController.cs — FRESH START
// ============================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartGPON.Core.Interfaces;
using SmartGPON.Infrastructure.Data;
using SmartGPON.Web.ViewModels;

namespace SmartGPON.Web.Controllers
{
    [Authorize]
    public class BpisController : RbacControllerBase
    {
        private readonly IProgressionService _prog;
        public BpisController(ApplicationDbContext db, IUserProjectAssignmentService a, IAuditLogService au, IProgressionService prog)
            : base(db, a, au) { _prog = prog; }

        public async Task<IActionResult> Details(int id)
        {
            var bpi = await Db.Bpis
                .Include(b => b.Fdt).ThenInclude(f => f.Olt).ThenInclude(o => o.Zone).ThenInclude(z => z.Projet).ThenInclude(p => p.Client)
                .Include(b => b.BoitiersEtage)
                .FirstOrDefaultAsync(b => b.Id == id);
            if (bpi == null) return NotFound();
            
            var todo = await Db.TodoListesZones
                .FirstOrDefaultAsync(t => t.EquipementType == SmartGPON.Core.Enums.EquipementType.BPI && t.EquipementId == id);
            ViewBag.TodoStatut = todo?.Statut;

            return View(bpi);
        }

        public async Task<IActionResult> Index(int? fdtId)
        {
            var ids = await AccessibleProjetIdsAsync();
            var q = Db.Bpis.Include(b => b.Fdt).ThenInclude(f => f.Olt).ThenInclude(o => o.Zone)
                .Where(b => ids.Contains(b.Fdt.Olt.Zone.ProjetId));
            if (fdtId.HasValue) q = q.Where(b => b.FdtId == fdtId.Value);
            var list = await q.OrderBy(b => b.Nom).Select(b => new BpiDisplayVM
            {
                Id = b.Id, Nom = b.Nom, Capacite = b.Capacite, Latitude = b.Latitude, Longitude = b.Longitude,
                FdtNom = b.Fdt.Nom, FdtId = b.FdtId, IsTracked = b.IsTracked
            }).ToListAsync();
            ViewBag.FdtId = fdtId;
            ViewBag.Fdts = await Db.Fdts.Include(f => f.Olt).Where(f => ids.Contains(f.Olt.Zone.ProjetId)).OrderBy(f => f.Nom).ToListAsync();
            return View(list);
        }

        [HttpGet]
        public async Task<IActionResult> Create(int? fdtId)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var ids = await AccessibleProjetIdsAsync();
            ViewBag.Fdts = await Db.Fdts.Include(f => f.Olt).Where(f => ids.Contains(f.Olt.Zone.ProjetId)).OrderBy(f => f.Nom).ToListAsync();
            return View(new BpiCreateVM { FdtId = fdtId ?? 0 });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BpiCreateVM vm)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
            var pId = await ProjetIdFromFdtAsync(vm.FdtId);
            if (!await CanWriteAsync(pId)) return Forbid();
            if (!ModelState.IsValid)
            {
                if (isAjax)
                {
                    var errors = ModelState.ToDictionary(
                        kvp => kvp.Key,
                        kvp => kvp.Value!.Errors.Select(e => e.ErrorMessage).FirstOrDefault()
                    ).Where(kvp => kvp.Value != null);
                    return Json(new { success = false, errors = errors });
                }
                var ids = await AccessibleProjetIdsAsync();
                ViewBag.Fdts = await Db.Fdts.Include(f => f.Olt).Where(f => ids.Contains(f.Olt.Zone.ProjetId)).OrderBy(f => f.Nom).ToListAsync();
                return View(vm);
            }
            var e = new SmartGPON.Core.Entities.Bpi
            { FdtId = vm.FdtId, Nom = vm.Nom, Capacite = vm.Capacite, Latitude = vm.Latitude, Longitude = vm.Longitude, IsTracked = vm.IsTracked };
            Db.Bpis.Add(e); await Db.SaveChangesAsync();
            await LogAsync(pId, "Create", "BPI", e.Id, $"BPI créé: {e.Nom}");
            await _prog.SyncTodoZone(await _prog.ZoneIdFromFdt(vm.FdtId));
            TempData["Success"] = "BPI créé.";
            if (isAjax) return Json(new { success = true });
            return RedirectToAction(nameof(Index), new { fdtId = vm.FdtId });
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var b = await Db.Bpis.FindAsync(id);
            if (b == null) return NotFound();
            var pId = await ProjetIdFromFdtAsync(b.FdtId);
            if (!await CanWriteAsync(pId)) return Forbid();
            var ids = await AccessibleProjetIdsAsync();
            ViewBag.Fdts = await Db.Fdts.Include(fd => fd.Olt).Where(fd => ids.Contains(fd.Olt.Zone.ProjetId)).OrderBy(fd => fd.Nom).ToListAsync();
            return View(new BpiUpdateVM { Id = b.Id, FdtId = b.FdtId, Nom = b.Nom, Capacite = b.Capacite, Latitude = b.Latitude, Longitude = b.Longitude, IsTracked = b.IsTracked });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(BpiUpdateVM vm)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
            if (!await CanWriteAsync(await ProjetIdFromFdtAsync(vm.FdtId))) return Forbid();
            if (!ModelState.IsValid)
            {
                if (isAjax)
                {
                    var errors = ModelState.ToDictionary(
                        kvp => kvp.Key,
                        kvp => kvp.Value!.Errors.Select(e => e.ErrorMessage).FirstOrDefault()
                    ).Where(kvp => kvp.Value != null);
                    return Json(new { success = false, errors = errors });
                }
                var ids = await AccessibleProjetIdsAsync();
                ViewBag.Fdts = await Db.Fdts.Include(fd => fd.Olt).Where(fd => ids.Contains(fd.Olt.Zone.ProjetId)).OrderBy(fd => fd.Nom).ToListAsync();
                return View(vm);
            }
            var b = await Db.Bpis.FindAsync(vm.Id);
            if (b == null) return NotFound();
            if (IsSuperviseur) b.FdtId = vm.FdtId; // Sécurité: seul le superviseur peut réaffecter
            b.Nom = vm.Nom; b.Capacite = vm.Capacite; b.Latitude = vm.Latitude; b.Longitude = vm.Longitude; b.IsTracked = vm.IsTracked;
            await Db.SaveChangesAsync();
            await LogAsync(await ProjetIdFromFdtAsync(b.FdtId), "Update", "BPI", b.Id, $"BPI modifié: {b.Nom}");
            TempData["Success"] = "BPI modifié.";
            if (isAjax) return Json(new { success = true });
            return RedirectToAction(nameof(Index), new { fdtId = b.FdtId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            if (id <= 0) return BadRequest();
            var b = await Db.Bpis.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (b == null) return NotFound();
            var pId = await ProjetIdFromFdtAsync(b.FdtId);
            if (!await CanWriteAsync(pId)) return Forbid();
            var savedFdtId = b.FdtId;
            var nomSave = b.Nom;
            var toDelete = await Db.Bpis.FindAsync(id);
            if (toDelete == null) return NotFound();
            Db.Bpis.Remove(toDelete);
            await Db.SaveChangesAsync();
            await LogAsync(pId, "Delete", "BPI", id, $"BPI supprimé: {nomSave}");
            await _prog.SyncTodoZone(await _prog.ZoneIdFromFdt(savedFdtId));
            TempData["Success"] = $"BPI '{nomSave}' supprimé.";
            return RedirectToAction(nameof(Index));
        }
    }
}
