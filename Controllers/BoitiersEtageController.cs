// ============================================================
// SmartGPON — Controllers/BoitiersEtageController.cs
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
    public class BoitiersEtageController : RbacControllerBase
    {
        private readonly IProgressionService _prog;
        public BoitiersEtageController(ApplicationDbContext db, IUserProjectAssignmentService a, IAuditLogService au, IProgressionService prog)
            : base(db, a, au) { _prog = prog; }

        // ── Index ─────────────────────────────────────────────
        public async Task<IActionResult> Index(int? bpiId)
        {
            var ids = await AccessibleProjetIdsAsync();
            var q = Db.BoitiersEtage
                .Include(e => e.Bpi).ThenInclude(b => b.Fdt).ThenInclude(f => f.Olt).ThenInclude(o => o.Zone)
                .Where(e => ids.Contains(e.Bpi.Fdt.Olt.Zone.ProjetId));
            if (bpiId.HasValue) q = q.Where(e => e.BpiId == bpiId.Value);
            var list = await q.OrderBy(e => e.Etage).ThenBy(e => e.Nom)
                .Select(e => new BoitierEtageDisplayVM
                {
                    Id = e.Id, Nom = e.Nom, BpiId = e.BpiId, BpiNom = e.Bpi.Nom,
                    Etage = e.Etage, Capacite = e.Capacite,
                    Latitude = e.Latitude, Longitude = e.Longitude, IsTracked = e.IsTracked
                }).ToListAsync();
            ViewBag.BpiId = bpiId;
            ViewBag.Bpis = await Db.Bpis.Include(b => b.Fdt).ThenInclude(f => f.Olt).ThenInclude(o => o.Zone).Where(b => ids.Contains(b.Fdt.Olt.Zone.ProjetId)).OrderBy(b => b.Nom).Select(b => new { b.Id, b.Nom, FdtNom = b.Fdt.Nom }).ToListAsync();
            return View(list);
        }

        // ── Details ───────────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var e = await Db.BoitiersEtage
                .Include(be => be.Bpi).ThenInclude(b => b.Fdt).ThenInclude(f => f.Olt).ThenInclude(o => o.Zone).ThenInclude(z => z.Projet).ThenInclude(p => p.Client)
                .FirstOrDefaultAsync(be => be.Id == id);
            if (e == null) return NotFound();
            var ids = await AccessibleProjetIdsAsync();
            if (!ids.Contains(e.Bpi.Fdt.Olt.Zone.ProjetId)) return NotFound();

            var todo = await Db.TodoListesZones
                .FirstOrDefaultAsync(t => t.EquipementType == SmartGPON.Core.Enums.EquipementType.BoitierEtage && t.EquipementId == id);
            ViewBag.TodoStatut = todo?.Statut;

            return View(e);
        }

        // ── Create GET ────────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Create(int? bpiId)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            await PopulateBpisViewBag();
            return View(new BoitierEtageCreateVM { BpiId = bpiId ?? 0 });
        }

        // ── Create POST ───────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BoitierEtageCreateVM vm)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            // Validation BpiId
            if (vm.BpiId <= 0 || !await Db.Bpis.AnyAsync(b => b.Id == vm.BpiId))
            {
                ModelState.AddModelError("BpiId", "BPI invalide ou non trouvé.");
                if (isAjax) return Json(new { success = false, errors = new { BpiId = "BPI invalide ou non trouvé." } });
                return View(vm);
            }

            var pId = await ProjetIdFromBpiAsync(vm.BpiId);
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
                await PopulateBpisViewBag();
                return View(vm);
            }
            var entity = new SmartGPON.Core.Entities.BoitierEtage
            {
                BpiId = vm.BpiId, Nom = vm.Nom, Etage = vm.Etage, Capacite = vm.Capacite,
                Latitude = vm.Latitude, Longitude = vm.Longitude, IsTracked = vm.IsTracked
            };
            Db.BoitiersEtage.Add(entity);
            await Db.SaveChangesAsync();
            await LogAsync(pId, "Create", "BoitierEtage", entity.Id, $"Boîtier d'étage créé: {entity.Nom}");
            await _prog.SyncTodoZone(await _prog.ZoneIdFromBpi(vm.BpiId));
            TempData["Success"] = "Boîtier d'étage créé.";
            if (isAjax) return Json(new { success = true });
            return RedirectToAction(nameof(Index), new { bpiId = vm.BpiId });
        }

        // ── Edit GET ──────────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var e = await Db.BoitiersEtage.FindAsync(id);
            if (e == null) return NotFound();
            if (!await CanWriteAsync(await ProjetIdFromBpiAsync(e.BpiId))) return Forbid();
            await PopulateBpisViewBag();
            return View(new BoitierEtageUpdateVM
            {
                Id = e.Id, BpiId = e.BpiId, Nom = e.Nom, Etage = e.Etage, Capacite = e.Capacite,
                Latitude = e.Latitude, Longitude = e.Longitude, IsTracked = e.IsTracked
            });
        }

        // ── Edit POST ─────────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(BoitierEtageUpdateVM vm)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
            if (!await CanWriteAsync(await ProjetIdFromBpiAsync(vm.BpiId))) return Forbid();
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
                await PopulateBpisViewBag();
                return View(vm);
            }
            var e = await Db.BoitiersEtage.FindAsync(vm.Id);
            if (e == null) return NotFound();
            e.Nom = vm.Nom; e.Etage = vm.Etage; e.Capacite = vm.Capacite;
            e.Latitude = vm.Latitude; e.Longitude = vm.Longitude; e.IsTracked = vm.IsTracked;
            await Db.SaveChangesAsync();
            await LogAsync(await ProjetIdFromBpiAsync(vm.BpiId), "Update", "BoitierEtage", e.Id, $"Boîtier d'étage modifié: {e.Nom}");
            TempData["Success"] = "Boîtier d'étage modifié.";
            if (isAjax) return Json(new { success = true });
            return RedirectToAction(nameof(Index), new { bpiId = vm.BpiId });
        }

        // ── Delete POST ───────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var e = await Db.BoitiersEtage.FindAsync(id);
            if (e == null) return NotFound();
            var pId = await ProjetIdFromBpiAsync(e.BpiId);
            if (!await CanWriteAsync(pId)) return Forbid();
            var savedBpiId = e.BpiId;
            var bId = e.BpiId;
            var nom = e.Nom;
            Db.BoitiersEtage.Remove(e);
            await Db.SaveChangesAsync();
            await LogAsync(pId, "Delete", "BoitierEtage", id, $"Boîtier d'étage supprimé: {nom}");
            await _prog.SyncTodoZone(await _prog.ZoneIdFromBpi(savedBpiId));
            TempData["Success"] = "Boîtier d'étage supprimé.";
            return RedirectToAction(nameof(Index), new { bpiId = bId });
        }

        // ── Helpers ───────────────────────────────────────────
        private async Task PopulateBpisViewBag()
        {
            var ids = await AccessibleProjetIdsAsync();
            ViewBag.Bpis = await Db.Bpis
                .Include(b => b.Fdt).ThenInclude(f => f.Olt).ThenInclude(o => o.Zone)
                .Where(b => ids.Contains(b.Fdt.Olt.Zone.ProjetId))
                .OrderBy(b => b.Nom)
                .Select(b => new { b.Id, b.Nom, FdtNom = b.Fdt.Nom })
                .ToListAsync();
        }
    }
}
