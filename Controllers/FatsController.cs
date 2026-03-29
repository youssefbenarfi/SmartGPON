// ============================================================
// SmartGPON — Controllers/FatsController.cs — FRESH START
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
    public class FatsController : RbacControllerBase
    {
        private readonly IProgressionService _prog;
        public FatsController(ApplicationDbContext db, IUserProjectAssignmentService a, IAuditLogService au, IProgressionService prog)
            : base(db, a, au) { _prog = prog; }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var fat = await Db.Fats
                .Include(f => f.Fdt).ThenInclude(fd => fd.Olt).ThenInclude(o => o.Zone).ThenInclude(z => z.Projet).ThenInclude(p => p.Client)
                .FirstOrDefaultAsync(f => f.Id == id);
            if (fat == null) return NotFound();
            var ids = await AccessibleProjetIdsAsync();
            if (!ids.Contains(fat.Fdt.Olt.Zone.ProjetId)) return NotFound();

            var todo = await Db.TodoListesZones
                .FirstOrDefaultAsync(t => t.EquipementType == SmartGPON.Core.Enums.EquipementType.FAT && t.EquipementId == id);
            ViewBag.TodoStatut = todo?.Statut;

            return View(fat);
        }

        public async Task<IActionResult> Index(int? fdtId)
        {
            var ids = await AccessibleProjetIdsAsync();
            var q = Db.Fats.Include(f => f.Fdt).ThenInclude(f => f.Olt).ThenInclude(o => o.Zone)
                .Where(f => ids.Contains(f.Fdt.Olt.Zone.ProjetId));
            if (fdtId.HasValue) q = q.Where(f => f.FdtId == fdtId.Value);
            var list = await q.OrderBy(f => f.Nom).Select(f => new FatDisplayVM
            {
                Id = f.Id, Nom = f.Nom, Capacite = f.Capacite, Latitude = f.Latitude, Longitude = f.Longitude,
                FdtNom = f.Fdt.Nom, FdtId = f.FdtId, IsTracked = f.IsTracked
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
            return View(new FatCreateVM { FdtId = fdtId ?? 0 });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(FatCreateVM vm)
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
            var e = new SmartGPON.Core.Entities.Fat
            { FdtId = vm.FdtId, Nom = vm.Nom, Capacite = vm.Capacite, Latitude = vm.Latitude, Longitude = vm.Longitude, IsTracked = vm.IsTracked };
            Db.Fats.Add(e); await Db.SaveChangesAsync();
            await LogAsync(pId, "Create", "FAT", e.Id, $"FAT créé: {e.Nom}");
            await _prog.SyncTodoZone(await _prog.ZoneIdFromFdt(vm.FdtId));
            TempData["Success"] = "FAT créé.";
            if (isAjax) return Json(new { success = true });
            return RedirectToAction(nameof(Index), new { fdtId = vm.FdtId });
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var f = await Db.Fats.FindAsync(id);
            if (f == null) return NotFound();
            var pId = await ProjetIdFromFdtAsync(f.FdtId);
            if (!await CanWriteAsync(pId)) return Forbid();
            var ids = await AccessibleProjetIdsAsync();
            ViewBag.Fdts = await Db.Fdts.Include(fd => fd.Olt).Where(fd => ids.Contains(fd.Olt.Zone.ProjetId)).OrderBy(fd => fd.Nom).ToListAsync();
            return View(new FatUpdateVM { Id = f.Id, FdtId = f.FdtId, Nom = f.Nom, Capacite = f.Capacite, Latitude = f.Latitude, Longitude = f.Longitude, IsTracked = f.IsTracked });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(FatUpdateVM vm)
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
            var f = await Db.Fats.FindAsync(vm.Id);
            if (f == null) return NotFound();
            if (IsSuperviseur) f.FdtId = vm.FdtId; // Sécurité: seul le superviseur peut réaffecter l'équipement
            f.Nom = vm.Nom; f.Capacite = vm.Capacite; f.Latitude = vm.Latitude; f.Longitude = vm.Longitude; f.IsTracked = vm.IsTracked;
            await Db.SaveChangesAsync();
            await LogAsync(await ProjetIdFromFdtAsync(f.FdtId), "Update", "FAT", f.Id, $"FAT modifié: {f.Nom}");
            TempData["Success"] = "FAT modifié.";
            if (isAjax) return Json(new { success = true });
            return RedirectToAction(nameof(Index), new { fdtId = f.FdtId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var f = await Db.Fats.FindAsync(id);
            if (f == null) return NotFound();
            var pId = await ProjetIdFromFdtAsync(f.FdtId);
            if (!await CanWriteAsync(pId)) return Forbid();
            var savedFdtId = f.FdtId;
            var fId = f.FdtId;
            Db.Fats.Remove(f); await Db.SaveChangesAsync();
            await LogAsync(pId, "Delete", "FAT", id, $"FAT supprimé: {f.Nom}");
            await _prog.SyncTodoZone(await _prog.ZoneIdFromFdt(savedFdtId));
            TempData["Success"] = "FAT supprimé.";
            return RedirectToAction(nameof(Index));
        }
    }
}
