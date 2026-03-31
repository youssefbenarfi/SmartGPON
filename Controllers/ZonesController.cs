// ============================================================
// SmartGPON — Controllers/ZonesController.cs — FRESH START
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
    public class ZonesController : RbacControllerBase
    {
        private readonly IProgressionService _prog;
        public ZonesController(ApplicationDbContext db, IUserProjectAssignmentService a, IAuditLogService au, IProgressionService prog)
            : base(db, a, au) { _prog = prog; }

        public async Task<IActionResult> Index(int? projetId)
        {
            var ids = await AccessibleProjetIdsAsync();
            var q = Db.Zones.Where(z => ids.Contains(z.ProjetId)).Include(z => z.Projet).AsQueryable();
            if (projetId.HasValue) q = q.Where(z => z.ProjetId == projetId.Value);
            var zones = await q.OrderBy(z => z.Nom).Select(z => new ZoneDisplayVM
            {
                Id = z.Id, Nom = z.Nom, Latitude = z.Latitude, Longitude = z.Longitude,
                ProjetNom = z.Projet.Nom, ProjetId = z.ProjetId,
                OltCount = z.Olts.Count,
                Progression = z.Progression,
                DateDebut = z.DateDebut,
                DateFin = z.DateFin
            }).ToListAsync();
            ViewBag.ProjetId = projetId;
            ViewBag.Projets = await Db.Projets
                .Where(p => ids.Contains(p.Id))
                .OrderBy(p => p.Nom)
                .Select(p => new { p.Id, p.Nom })
                .ToListAsync();
            return View(zones);
        }

        [HttpGet]
        public async Task<IActionResult> Create(int? projetId)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var ids = await AccessibleProjetIdsAsync();
            ViewBag.Projets     = await Db.Projets.Where(p => ids.Contains(p.Id)).OrderBy(p => p.Nom).ToListAsync();
            ViewBag.SessionGuid = Guid.NewGuid().ToString("N");  // M1: généré controller GET
            ViewBag.MaxSizeMb   = Configuration.GetValue<int>("FileUpload:MaxSizeMb");
            return View(new ZoneCreateVM { ProjetId = projetId ?? 0 });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ZoneCreateVM vm, string? sessionGuid)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            if (!await CanWriteAsync(vm.ProjetId)) return Forbid();
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
            // Fix #3 — Validation serveur : dates Zone dans les bornes du Projet
            if (vm.DateDebut.HasValue || vm.DateFin.HasValue)
            {
                var projet = await Db.Projets.FindAsync(vm.ProjetId);
                if (projet != null)
                {
                    if (vm.DateDebut.HasValue && projet.DateDebut.HasValue && vm.DateDebut.Value < projet.DateDebut.Value)
                        ModelState.AddModelError(nameof(vm.DateDebut), "La date de début de la zone ne peut pas être antérieure à celle du projet.");
                    if (vm.DateFin.HasValue && projet.DateFin.HasValue && vm.DateFin.Value > projet.DateFin.Value)
                        ModelState.AddModelError(nameof(vm.DateFin), "La date de fin de la zone ne peut pas dépasser celle du projet.");
                    if (vm.DateDebut.HasValue && vm.DateFin.HasValue && vm.DateFin.Value <= vm.DateDebut.Value)
                        ModelState.AddModelError(nameof(vm.DateFin), "La date de fin doit être postérieure à la date de début.");
                }
            }
            if (!ModelState.IsValid)
            {
                if (!string.IsNullOrWhiteSpace(sessionGuid))
                {
                    var tempDir = TempDir(sessionGuid);
                    if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
                }
                if (isAjax)
                    return Json(new { errors = ModelState.ToDictionary(
                        k => k.Key,
                        v => v.Value?.Errors.FirstOrDefault()?.ErrorMessage ?? "") });
                var ids2 = await AccessibleProjetIdsAsync();
                ViewBag.Projets     = await Db.Projets.Where(p => ids2.Contains(p.Id)).OrderBy(p => p.Nom).ToListAsync();
                ViewBag.SessionGuid = Guid.NewGuid().ToString("N");
                ViewBag.MaxSizeMb   = Configuration.GetValue<int>("FileUpload:MaxSizeMb");
                TempData["Warn"]    = "Les fichiers ont été retirés suite à l'erreur. Veuillez les re-sélectionner.";
                return View(vm);
            }
            var entity = new SmartGPON.Core.Entities.Zone
            {
                ProjetId = vm.ProjetId, Nom = vm.Nom, Latitude = vm.Latitude, Longitude = vm.Longitude,
                DateDebut = vm.DateDebut, DateFin = vm.DateFin
            };
            Db.Zones.Add(entity); await Db.SaveChangesAsync();
            await LogAsync(vm.ProjetId, "Create", "Zone", entity.Id, $"Zone créée: {entity.Nom}");
            await _prog.SyncTodoProjet(vm.ProjetId);
            await _prog.SyncTodoZone(entity.Id);

            if (!string.IsNullOrWhiteSpace(sessionGuid)) await FinalizeTemp(sessionGuid, vm.ProjetId, entity.Id);

            if (isAjax) return Json(new { success = true });
            TempData["Success"] = "Zone créée.";
            return RedirectToAction(nameof(Index), new { projetId = vm.ProjetId });
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var z = await Db.Zones.FindAsync(id);
            if (z == null) return NotFound();
            if (!await CanWriteAsync(z.ProjetId)) return Forbid();
            var ids = await AccessibleProjetIdsAsync();
            ViewBag.Projets = await Db.Projets.Where(p => ids.Contains(p.Id)).OrderBy(p => p.Nom).ToListAsync();
            return View(new ZoneUpdateVM { Id = z.Id, ProjetId = z.ProjetId, Nom = z.Nom, Latitude = z.Latitude, Longitude = z.Longitude, DateDebut = z.DateDebut, DateFin = z.DateFin });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(ZoneUpdateVM vm)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            if (!await CanWriteAsync(vm.ProjetId)) return Forbid();
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
            // Fix #3 — Validation serveur (Edit) : dates Zone dans les bornes du Projet
            if (vm.DateDebut.HasValue || vm.DateFin.HasValue)
            {
                var projet = await Db.Projets.FindAsync(vm.ProjetId);
                if (projet != null)
                {
                    if (vm.DateDebut.HasValue && projet.DateDebut.HasValue && vm.DateDebut.Value < projet.DateDebut.Value)
                        ModelState.AddModelError(nameof(vm.DateDebut), "La date de début de la zone ne peut pas être antérieure à celle du projet.");
                    if (vm.DateFin.HasValue && projet.DateFin.HasValue && vm.DateFin.Value > projet.DateFin.Value)
                        ModelState.AddModelError(nameof(vm.DateFin), "La date de fin de la zone ne peut pas dépasser celle du projet.");
                    if (vm.DateDebut.HasValue && vm.DateFin.HasValue && vm.DateFin.Value <= vm.DateDebut.Value)
                        ModelState.AddModelError(nameof(vm.DateFin), "La date de fin doit être postérieure à la date de début.");
                }
            }
            if (!ModelState.IsValid)
            {
                if (isAjax)
                    return Json(new { errors = ModelState.ToDictionary(
                        k => k.Key,
                        v => v.Value?.Errors.FirstOrDefault()?.ErrorMessage ?? "") });
                var ids = await AccessibleProjetIdsAsync();
                ViewBag.Projets = await Db.Projets.Where(p => ids.Contains(p.Id)).OrderBy(p => p.Nom).ToListAsync();
                return View(vm);
            }
            var z = await Db.Zones.FindAsync(vm.Id);
            if (z == null) return NotFound();
            if (IsSuperviseur && z.ProjetId != vm.ProjetId)
            {
                if (!await CanWriteAsync(vm.ProjetId)) return Forbid();
                z.ProjetId = vm.ProjetId;
            }
            z.Nom = vm.Nom; z.Latitude = vm.Latitude; z.Longitude = vm.Longitude;
            z.DateDebut = vm.DateDebut; z.DateFin = vm.DateFin;
            await Db.SaveChangesAsync();
            await LogAsync(vm.ProjetId, "Update", "Zone", z.Id, $"Zone modifiée: {z.Nom}");
            if (isAjax) return Json(new { success = true });
            TempData["Success"] = "Zone modifiée.";
            return RedirectToAction(nameof(Index), new { projetId = vm.ProjetId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, bool confirmed = false)
        {
            var d = DenyVisiteur(); if (d != null) return d;
            var z = await Db.Zones.FindAsync(id);
            if (z == null) return NotFound();
            if (!await CanWriteAsync(z.ProjetId)) return Forbid();
            var pId = z.ProjetId;

            // A3 guard + A2 transaction
            var resources = await Db.Resources.Where(r => r.ProjetId == pId && r.ZoneId == id).ToListAsync();
            if (resources.Count > 0 && !confirmed)
                return Json(new { needsConfirmation = true, count = resources.Count });

            var todoProjets = await Db.TodoListesProjets.Where(t => t.ZoneId == id).ToListAsync();
            var nomZone = z.Nom; var resCount = resources.Count;

            var strategy = Db.Database.CreateExecutionStrategy();
            try
            {
                await strategy.ExecuteAsync(async () =>
                {
                    using var tx = await Db.Database.BeginTransactionAsync();
                    if (todoProjets.Count > 0)
                        Db.TodoListesProjets.RemoveRange(todoProjets);
                    Db.Resources.RemoveRange(resources);
                    Db.Zones.Remove(z);
                    await Db.SaveChangesAsync();
                    var uploadPath = Configuration.GetValue<string>("FileUpload:UploadPath") ?? "uploads";
                    var uploadRoot = Path.Combine(Env.ContentRootPath, uploadPath);
                    foreach (var r in resources)
                    {
                        var fp = Path.Combine(uploadRoot, r.CheminFichier);
                        if (System.IO.File.Exists(fp)) System.IO.File.Delete(fp);
                    }
                    await tx.CommitAsync();
                });
                await LogAsync(pId, resCount > 0 ? "DeleteWithFiles" : "Delete",
                    "Zone", id, $"Zone supprimée: {nomZone} · {resCount} fichier(s)");
                TempData["Success"] = "Zone supprimée.";
            }
            catch
            {
                TempData["Error"] = "Erreur lors de la suppression.";
            }
            return RedirectToAction(nameof(Index), new { projetId = pId });
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var z = await Db.Zones.Include(z => z.Projet).FirstOrDefaultAsync(z => z.Id == id);
            if (z == null) return NotFound();
            var ids = await AccessibleProjetIdsAsync();
            if (!ids.Contains(z.ProjetId)) return NotFound();

            var resources = await Db.Resources
                .Where(r => r.ProjetId == z.ProjetId && r.ZoneId == id)
                .OrderBy(r => r.NomFichier)
                .ToListAsync();

            // Droits
            bool canUpload = IsSuperviseur || await (from a in Db.UserProjectAssignments
                                                     join u in Db.Users on a.UserId equals u.Id
                                                     where a.UserId == CurrentUserId && a.ProjetId == z.ProjetId && a.IsActive &&
                                                           (u.PosteType == SmartGPON.Core.Enums.PosteType.ChefProjet ||
                                                            u.PosteType == SmartGPON.Core.Enums.PosteType.TechDessin)
                                                     select a).AnyAsync();

            bool canDelDirect = IsSuperviseur || await (from a in Db.UserProjectAssignments
                                                        join u in Db.Users on a.UserId equals u.Id
                                                        where a.UserId == CurrentUserId && a.ProjetId == z.ProjetId && a.IsActive &&
                                                              u.PosteType == SmartGPON.Core.Enums.PosteType.ChefProjet
                                                        select a).AnyAsync();

            bool canReqDel = await (from a in Db.UserProjectAssignments
                                    join u in Db.Users on a.UserId equals u.Id
                                    where a.UserId == CurrentUserId && a.ProjetId == z.ProjetId && a.IsActive &&
                                          u.PosteType == SmartGPON.Core.Enums.PosteType.TechDessin
                                    select a).AnyAsync();

            bool canReview = IsSuperviseur || canDelDirect;

            var pendingResourceIds = await Db.DeletionRequests
                .Where(dr => dr.ProjetId == z.ProjetId && dr.Statut == SmartGPON.Core.Enums.DeletionStatut.EnAttente)
                .Select(dr => dr.ResourceId)
                .ToListAsync();

            var fileVms = resources.Select(r => new ResourceFileVM
            {
                Id = r.Id, ProjetId = r.ProjetId, ZoneId = r.ZoneId,
                NomFichier = r.NomFichier, FileExtension = r.FileExtension,
                ContentType = r.ContentType, FileSize = r.FileSize,
                UploadedAt = r.UploadedAt,
                CanDeleteDirect   = canDelDirect,
                CanRequestDelete  = canReqDel,
                HasPendingDeletion = pendingResourceIds.Contains(r.Id)
            }).ToList();

            var pendingVms = new List<DeletionRequestVM>();
            if (canReview)
            {
                var pending = await Db.DeletionRequests
                    .Include(dr => dr.Resource)
                    .Where(dr => dr.ProjetId == z.ProjetId && dr.Statut == SmartGPON.Core.Enums.DeletionStatut.EnAttente)
                    .OrderBy(dr => dr.RequestedAt)
                    .ToListAsync();

                foreach (var req in pending)
                {
                    var requester = await Db.Users.FindAsync(req.RequestedByUserId);
                    pendingVms.Add(new DeletionRequestVM
                    {
                        Id = req.Id, ResourceId = req.ResourceId, ProjetId = req.ProjetId,
                        NomFichier = req.Resource.NomFichier,
                        RequestedByNom = requester != null ? $"{requester.FirstName} {requester.LastName}" : req.RequestedByUserId,
                        RequestedAt = req.RequestedAt
                    });
                }
            }

            return View(new ZoneDetailsVM
            {
                Id = z.Id, Nom = z.Nom, ProjetNom = z.Projet.Nom, ProjetId = z.ProjetId,
                Latitude = z.Latitude, Longitude = z.Longitude,
                Files = fileVms, PendingDeletions = pendingVms,
                CanUpload = canUpload, CanReview = canReview
            });
        }
    }
}
