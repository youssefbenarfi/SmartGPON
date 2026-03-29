// ============================================================
// SmartGPON — Controllers/OltsController.cs — FRESH START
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
    public class OltsController : RbacControllerBase
    {
        private readonly IProgressionService _prog;
        public OltsController(ApplicationDbContext db, IUserProjectAssignmentService a, IAuditLogService au, IProgressionService prog)
            : base(db, a, au) { _prog = prog; }

        public async Task<IActionResult> Index(int? zoneId)
        {
            var ids = await AccessibleProjetIdsAsync();
            var q = Db.Olts.Include(o => o.Zone).Where(o => ids.Contains(o.Zone.ProjetId));
            if (zoneId.HasValue) q = q.Where(o => o.ZoneId == zoneId.Value);
            var list = await q.OrderBy(o => o.Nom).Select(o => new OltDisplayVM
            {
                Id = o.Id, Nom = o.Nom, IpAddress = o.IpAddress, NbrePorts = o.NbrePorts,
                ZoneNom = o.Zone.Nom, ZoneId = o.ZoneId,
                FdtCount = o.Fdts.Count, IsTracked = o.IsTracked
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
            return View(new OltCreateVM { ZoneId = zoneId ?? 0 });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(OltCreateVM vm)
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
                var ids = await AccessibleProjetIdsAsync();
                ViewBag.Zones = await Db.Zones.Where(z => ids.Contains(z.ProjetId)).OrderBy(z => z.Nom).ToListAsync();
                return View(vm);
            }
            var entity = new SmartGPON.Core.Entities.Olt
            { ZoneId = vm.ZoneId, Nom = vm.Nom, IpAddress = vm.IpAddress, NbrePorts = vm.NbrePorts, IsTracked = vm.IsTracked };
            Db.Olts.Add(entity); await Db.SaveChangesAsync();
            await LogAsync(pId, "Create", "OLT", entity.Id, $"OLT créé: {entity.Nom}");
            await _prog.SyncTodoZone(vm.ZoneId);
            TempData["Success"] = "OLT créé.";
            if (isAjax) return Json(new { success = true });
            return RedirectToAction(nameof(Index), new { zoneId = vm.ZoneId });
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var o = await Db.Olts.FindAsync(id);
            if (o == null) return NotFound();
            var pId = await ProjetIdFromZoneAsync(o.ZoneId);
            if (!await CanWriteAsync(pId)) return Forbid();
            ViewBag.IsTracked = o.IsTracked;
            return View(new OltUpdateVM { Id = o.Id, ZoneId = o.ZoneId, Nom = o.Nom, IpAddress = o.IpAddress, NbrePorts = o.NbrePorts, IsTracked = o.IsTracked });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(OltUpdateVM vm)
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
            var o = await Db.Olts.FindAsync(vm.Id);
            if (o == null) return NotFound();
            o.Nom = vm.Nom; o.IpAddress = vm.IpAddress; o.NbrePorts = vm.NbrePorts; o.IsTracked = vm.IsTracked;
            await Db.SaveChangesAsync();
            await LogAsync(pId, "Update", "OLT", o.Id, $"OLT modifié: {o.Nom}");
            TempData["Success"] = "OLT modifié.";
            if (isAjax) return Json(new { success = true });
            return RedirectToAction(nameof(Index), new { zoneId = vm.ZoneId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var o = await Db.Olts.FindAsync(id);
            if (o == null) return NotFound();
            var pId = await ProjetIdFromZoneAsync(o.ZoneId);
            if (!await CanWriteAsync(pId)) return Forbid();
            var zId = o.ZoneId;
            Db.Olts.Remove(o); await Db.SaveChangesAsync();
            await LogAsync(pId, "Delete", "OLT", id, $"OLT supprimé: {o.Nom}");
            await _prog.SyncTodoZone(zId);
            TempData["Success"] = "OLT supprimé.";
            return RedirectToAction(nameof(Index));
        }
    }
}
