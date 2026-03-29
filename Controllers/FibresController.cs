// ============================================================
// SmartGPON — Controllers/FibresController.cs
// ============================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartGPON.Core.Enums;
using SmartGPON.Core.Interfaces;
using SmartGPON.Infrastructure.Data;
using SmartGPON.Web.ViewModels;

namespace SmartGPON.Web.Controllers
{
    [Authorize]
    public class FibresController : RbacControllerBase
    {
        private readonly IProgressionService _prog;
        public FibresController(ApplicationDbContext db, IUserProjectAssignmentService a, IAuditLogService au, IProgressionService prog)
            : base(db, a, au) { _prog = prog; }

        public async Task<IActionResult> Index(int? zoneId)
        {
            var ids = await AccessibleProjetIdsAsync();
            var q = Db.Fibres.Include(f => f.Zone).Where(f => ids.Contains(f.Zone.ProjetId));
            if (zoneId.HasValue) q = q.Where(f => f.ZoneId == zoneId.Value);
            var list = await q.OrderBy(f => f.ZoneId).ThenBy(f => f.TypeFibre).ThenBy(f => f.Indice)
                .Select(f => new FibreDisplayVM
                {
                    Id = f.Id, Nom = f.Nom, Label = f.Label,
                    TypeFibre = f.TypeFibre, Indice = f.Indice,
                    Longueur = f.Longueur, IsTracked = f.IsTracked,
                    ZoneNom = f.Zone.Nom, ZoneId = f.ZoneId
                }).ToListAsync();
            ViewBag.ZoneId = zoneId;
            ViewBag.Zones = await Db.Zones.Where(z => ids.Contains(z.ProjetId)).OrderBy(z => z.Nom).ToListAsync();
            return View(list);
        }

        [HttpGet]
        public async Task<IActionResult> Create(int? zoneId)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var ids = await AccessibleProjetIdsAsync();
            ViewBag.Zones = await Db.Zones.Where(z => ids.Contains(z.ProjetId)).OrderBy(z => z.Nom).ToListAsync();
            return View(new FibreCreateVM { ZoneId = zoneId ?? 0 });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(FibreCreateVM vm)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
            var pId = await ProjetIdFromZoneAsync(vm.ZoneId);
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
                var ids2 = await AccessibleProjetIdsAsync();
                ViewBag.Zones = await Db.Zones.Where(z => ids2.Contains(z.ProjetId)).OrderBy(z => z.Nom).ToListAsync();
                return View(vm);
            }

            // Auto-calcul Indice et Nom
            var maxIndice = await Db.Fibres
                .Where(f => f.ZoneId == vm.ZoneId && f.TypeFibre == vm.TypeFibre)
                .MaxAsync(f => (int?)f.Indice) ?? 0;
            var indice = maxIndice + 1;
            var coreCount = CoreCount(vm.TypeFibre);

            var entity = new SmartGPON.Core.Entities.Fibre
            {
                ZoneId = vm.ZoneId,
                TypeFibre = vm.TypeFibre,
                Indice = indice,
                Nom = $"{coreCount}/{indice}",
                Label = vm.Label,
                Longueur = vm.Longueur,
                IsTracked = vm.IsTracked
            };
            Db.Fibres.Add(entity); await Db.SaveChangesAsync();
            await LogAsync(pId, "Create", "Fibre", entity.Id, $"Fibre cr\u00e9\u00e9e: {entity.Nom}");
            await _prog.SyncTodoZone(vm.ZoneId);
            TempData["Success"] = "Fibre cr\u00e9\u00e9e.";
            if (isAjax) return Json(new { success = true });
            return RedirectToAction(nameof(Index), new { zoneId = vm.ZoneId });
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var f = await Db.Fibres.FindAsync(id);
            if (f == null) return NotFound();
            var pId = await ProjetIdFromZoneAsync(f.ZoneId);
            if (!await CanWriteAsync(pId)) return Forbid();
            var ids = await AccessibleProjetIdsAsync();
            ViewBag.Zones = await Db.Zones.Where(z => ids.Contains(z.ProjetId)).OrderBy(z => z.Nom).ToListAsync();
            return View(new FibreUpdateVM
            {
                Id = f.Id, ZoneId = f.ZoneId, TypeFibre = f.TypeFibre,
                Longueur = f.Longueur, Label = f.Label, IsTracked = f.IsTracked
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(FibreUpdateVM vm)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
            var pId = await ProjetIdFromZoneAsync(vm.ZoneId);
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
                return View(vm);
            }
            var f = await Db.Fibres.FindAsync(vm.Id);
            if (f == null) return NotFound();

            // Si TypeFibre change -> recalculer Indice + Nom
            if (f.TypeFibre != vm.TypeFibre)
            {
                var maxIndice = await Db.Fibres
                    .Where(x => x.ZoneId == vm.ZoneId && x.TypeFibre == vm.TypeFibre && x.Id != vm.Id)
                    .MaxAsync(x => (int?)x.Indice) ?? 0;
                f.Indice = maxIndice + 1;
                f.TypeFibre = vm.TypeFibre;
                f.Nom = $"{CoreCount(vm.TypeFibre)}/{f.Indice}";
            }
            f.Longueur = vm.Longueur;
            f.Label = vm.Label;
            f.IsTracked = vm.IsTracked;
            await Db.SaveChangesAsync();
            await LogAsync(pId, "Update", "Fibre", f.Id, $"Fibre modifi\u00e9e: {f.Nom}");
            await _prog.SyncTodoZone(f.ZoneId);
            TempData["Success"] = "Fibre modifi\u00e9e.";
            if (isAjax) return Json(new { success = true });
            return RedirectToAction(nameof(Index), new { zoneId = vm.ZoneId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var f = await Db.Fibres.FindAsync(id);
            if (f == null) return NotFound();
            var pId = await ProjetIdFromZoneAsync(f.ZoneId);
            if (!await CanWriteAsync(pId)) return Forbid();
            var zId = f.ZoneId;
            Db.Fibres.Remove(f); await Db.SaveChangesAsync();
            await LogAsync(pId, "Delete", "Fibre", id, $"Fibre supprim\u00e9e: {f.Nom}");
            await _prog.SyncTodoZone(zId);
            TempData["Success"] = "Fibre supprim\u00e9e.";
            return RedirectToAction(nameof(Index));
        }

        // Helper : extraire le nombre de brins d'un TypeFibre
        private static int CoreCount(TypeFibre t) => t switch
        {
            TypeFibre.FO_4 => 4,
            TypeFibre.FO_6 => 6,
            TypeFibre.FO_12 => 12,
            TypeFibre.FO_24 => 24,
            TypeFibre.FO_48 => 48,
            TypeFibre.FO_72 => 72,
            TypeFibre.FO_96 => 96,
            TypeFibre.FO_144 => 144,
            _ => (int)t
        };
    }
}
