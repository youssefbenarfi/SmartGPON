// ============================================================
// SmartGPON — Controllers/AssignmentsController.cs
// Phase 4 : Gestion des affectations avec RBAC Chef/Tech/Superviseur
// ============================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartGPON.Core.Entities;
using SmartGPON.Core.Enums;
using SmartGPON.Core.Interfaces;
using SmartGPON.Infrastructure.Data;
using SmartGPON.Web.ViewModels;

namespace SmartGPON.Web.Controllers
{
    [Authorize(Roles = "Superviseur,Membre")]
    public class AssignmentsController : RbacControllerBase
    {
        private readonly UserManager<ApplicationUser> _userMgr;
        private readonly IApprovalService _approvalSvc;
        private readonly INotificationService _notifSvc;
        private readonly ILogger<AssignmentsController> _logger;

        public AssignmentsController(
            ApplicationDbContext db,
            IUserProjectAssignmentService assignments,
            IAuditLogService audit,
            UserManager<ApplicationUser> userMgr,
            IApprovalService approvalSvc,
            INotificationService notifSvc,
            ILogger<AssignmentsController> logger)
            : base(db, assignments, audit)
        {
            _userMgr     = userMgr;
            _approvalSvc = approvalSvc;
            _notifSvc    = notifSvc;
            _logger      = logger;
        }

        // ── INDEX ────────────────────────────────────────────────
        public async Task<IActionResult> Index()
        {
            // Déterminer le rôle local sans modifier RbacControllerBase
            var currentUser = await _userMgr.FindByIdAsync(CurrentUserId);
            bool isChef = currentUser?.PosteType == PosteType.ChefProjet;
            bool isTech = currentUser?.PosteType == PosteType.TechTerrain
                       || currentUser?.PosteType == PosteType.TechDessin;

            // Récupérer les users Chef + Tech visibles selon le RBAC
            List<ApplicationUser> visibleUsers;
            if (IsSuperviseur)
            {
                // Tous Chef + Tech
                visibleUsers = await _userMgr.Users
                    .Where(u => u.PosteType == PosteType.ChefProjet
                             || u.PosteType == PosteType.TechTerrain
                             || u.PosteType == PosteType.TechDessin)
                    .ToListAsync();
            }
            else
            {
                // Chef ou Tech : lui-même + membres partageant ses projets
                var accessibleProjetIds = await Assignments.GetAccessibleProjetIdsAsync(User);
                var visibleUserIds = await Db.UserProjectAssignments
                    .Where(a => accessibleProjetIds.Contains(a.ProjetId) && a.IsActive)
                    .Select(a => a.UserId)
                    .Distinct()
                    .ToListAsync();

                // S'assurer que l'utilisateur courant est toujours dans la liste
                if (!visibleUserIds.Contains(CurrentUserId))
                    visibleUserIds.Add(CurrentUserId);

                visibleUsers = await _userMgr.Users
                    .Where(u => visibleUserIds.Contains(u.Id)
                             && (u.PosteType == PosteType.ChefProjet
                              || u.PosteType == PosteType.TechTerrain
                              || u.PosteType == PosteType.TechDessin))
                    .ToListAsync();
            }

            // Charger toutes les affectations pour les users visibles
            var userIds = visibleUsers.Select(u => u.Id).ToList();
            var allAssignments = await Db.UserProjectAssignments
                .Include(a => a.Projet)
                .Include(a => a.Zone)
                .Where(a => userIds.Contains(a.UserId) && a.IsActive)
                .ToListAsync();

            // Construire les lignes
            var userRows = new List<AssignmentUserRowVM>();
            foreach (var u in visibleUsers)
            {
                var userAssignments = allAssignments.Where(a => a.UserId == u.Id).ToList();
                bool targetIsChef = u.PosteType == PosteType.ChefProjet;

                userRows.Add(new AssignmentUserRowVM
                {
                    UserId = u.Id,
                    FirstName = u.FirstName,
                    LastName = u.LastName,
                    PosteType = u.PosteType,
                    Specialite = u.Specialite,
                    ProjetsNoms = userAssignments.Select(a => a.Projet.Nom).Distinct().ToList(),
                    ZonesNoms = userAssignments.Where(a => a.Zone != null).Select(a => a.Zone!.Nom).Distinct().ToList(),
                    Assignments = userAssignments.Select(a => new UserProjectAssignmentDisplayVM
                    {
                        Id = a.Id,
                        UserId = a.UserId,
                        UserName = $"{u.FirstName} {u.LastName}".Trim(),
                        Specialite = u.Specialite,
                        ProjetId = a.ProjetId,
                        ProjetNom = a.Projet.Nom,
                        PosteType = u.PosteType,
                        ZoneId = a.ZoneId,
                        ZoneNom = a.Zone?.Nom,
                        IsActive = a.IsActive,
                        AssignedAt = a.AssignedAt
                    }).ToList(),
                    // Tech = lecture seule uniquement
                    CanManage = IsSuperviseur || isChef,
                    // Chef ne peut pas agir directement sur un autre Chef → ApprovalRequest
                    RequiresApproval = isChef && targetIsChef
                });
            }

            // Projets et zones pour les filtres + popups
            var projets = await Db.Projets.OrderBy(p => p.Nom)
                .Select(p => new ProjetSimpleVM { Id = p.Id, Nom = p.Nom }).ToListAsync();

            var zones = await Db.Zones.OrderBy(z => z.Nom)
                .Select(z => new ZoneSimpleVM { Id = z.Id, Nom = z.Nom, ProjetId = z.ProjetId }).ToListAsync();

            // Users assignables dans le popup "Nouvelle affectation"
            var assignableUserList = visibleUsers.Select(u => new UserListItemViewModel
            {
                Id = u.Id,
                FirstName = u.FirstName,
                LastName = u.LastName,
                Specialite = u.Specialite,
                PosteType = u.PosteType
            }).OrderBy(u => u.FullName).ToList();

            return View(new AssignmentsIndexViewModel
            {
                UserRows = userRows.OrderBy(r => r.FullName).ToList(),
                Projets = projets,
                Zones = zones,
                AssignableUsers = assignableUserList,
                IsSuperviseur = IsSuperviseur,
                IsChef = isChef,
                IsTech = isTech
            });
        }

        // ── USERASSIGNMENTSJSON (pour popup 🔗 Affectations) ─────
        [HttpGet]
        public async Task<IActionResult> UserAssignmentsJson(string userId)
        {
            var targetUser = await _userMgr.FindByIdAsync(userId);
            if (targetUser == null) return NotFound();

            var userAssignments = await Db.UserProjectAssignments
                .Include(a => a.Projet)
                .Include(a => a.Zone)
                .Where(a => a.UserId == userId && a.IsActive)
                .OrderBy(a => a.Projet.Nom)
                .ToListAsync();

            return Json(new
            {
                userId = targetUser.Id,
                fullName = $"{targetUser.FirstName} {targetUser.LastName}".Trim(),
                posteType = (int)targetUser.PosteType,
                posteBadge = targetUser.PosteType switch {
                    PosteType.ChefProjet  => "Chef",
                    PosteType.TechTerrain => "T.Terrain",
                    PosteType.TechDessin  => "T.Dessin",
                    _ => "?"
                },
                specialite = targetUser.Specialite,
                assignments = userAssignments.Select(a => new {
                    a.Id,
                    a.ProjetId,
                    projetNom = a.Projet.Nom,
                    projetStatut = (int)a.Projet.Statut,
                    posteType = (int)targetUser.PosteType,
                    posteBadge = targetUser.PosteType switch {
                        PosteType.ChefProjet  => "Chef",
                        PosteType.TechTerrain => "T.Terrain",
                        PosteType.TechDessin  => "T.Dessin",
                        _ => "?"
                    },
                    a.ZoneId,
                    zoneNom = a.Zone?.Nom,
                    a.AssignedAt
                })
            });
        }

        // ── ASSIGNMENT CREATE (AJAX) ─────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignmentCreate(UserProjectAssignmentCreateVM vm)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState
                    .Where(kvp => kvp.Value!.Errors.Any())
                    .ToDictionary(kvp => kvp.Key, kvp => kvp.Value!.Errors.First().ErrorMessage);
                return Json(new { success = false, errors });
            }

            // Tech ne peut pas créer d'affectation
            if (!IsSuperviseur)
            {
                var currentUser = await _userMgr.FindByIdAsync(CurrentUserId);
                bool isTech = currentUser?.PosteType == PosteType.TechTerrain
                           || currentUser?.PosteType == PosteType.TechDessin;
                if (isTech)
                    return Json(new { success = false, errors = new Dictionary<string,string> { { "Id", "Accès refusé : lecture seule." } } });
            }

            var targetUser = await _userMgr.FindByIdAsync(vm.UserId);
            if (targetUser == null)
                return Json(new { success = false, errors = new Dictionary<string,string> { { "UserId", "Utilisateur introuvable." } } });

            // RBAC : Chef affectant un autre Chef → ApprovalRequest
            if (!IsSuperviseur)
            {
                var currentUser = await _userMgr.FindByIdAsync(CurrentUserId);
                bool isChef = currentUser?.PosteType == PosteType.ChefProjet;
                bool needsApproval = isChef && targetUser.PosteType == PosteType.ChefProjet;

                if (needsApproval)
                {
                    var approvalReq1 = await _approvalSvc.CreateAsync(new ApprovalRequest
                    {
                        ProjetId = vm.ProjetId,
                        RequestedByUserId = CurrentUserId,
                        TargetType = "Assignment:Chef",
                        ActionType = $"Create:{vm.UserId}:{vm.ZoneId}",
                        Status = 0
                    });
                    await LogAsync(vm.ProjetId, "ApprovalRequest", "Assignment", null,
                        $"Demande d'affectation Chef envoyée pour {targetUser.FirstName} {targetUser.LastName}");
                    try
                    {
                        var adminIds = await Db.Users
                            .Where(u => u.PosteType == PosteType.Administrateur && u.IsActive)
                            .Select(u => u.Id).ToListAsync();
                        await _notifSvc.SendToManyAsync(adminIds,
                            "Demande d'approbation",
                            $"Affectation d'un chef sur le projet #{vm.ProjetId} attend votre approbation.",
                            entityType: "Approval", entityId: approvalReq1.Id);
                    }
                    catch { /* non bloquant */ }
                    return Json(new { success = true, pendingApproval = true, message = "Demande d'affectation envoyée pour approbation." });
                }
            }

            // Vérifier doublon
            var exists = await Db.UserProjectAssignments.AnyAsync(a =>
                a.UserId == vm.UserId && a.ProjetId == vm.ProjetId
                && a.ZoneId == vm.ZoneId && a.IsActive);
            if (exists)
                return Json(new { success = false, errors = new Dictionary<string,string> { { "UserId", "Cette affectation existe déjà." } } });

            var assignment = new UserProjectAssignment
            {
                UserId = vm.UserId, ProjetId = vm.ProjetId,
                ZoneId = vm.ZoneId,
                IsActive = true, AssignedAt = DateTime.UtcNow
            };
            Db.UserProjectAssignments.Add(assignment);
            await Db.SaveChangesAsync();

            await LogAsync(vm.ProjetId, "Create", "Assignment", assignment.Id,
                $"Affectation créée: {targetUser.FirstName} {targetUser.LastName} → Projet {vm.ProjetId}");

            try
            {
                var zoneName = vm.ZoneId.HasValue
                    ? (await Db.Zones.FindAsync(vm.ZoneId.Value))?.Nom
                    : null;
                var context = zoneName != null ? $"zone \"{zoneName}\"" : $"projet {vm.ProjetId}";
                await _notifSvc.SendAsync(vm.UserId,
                    "Nouvelle affectation",
                    $"Vous avez été affecté à la {context}.",
                    entityType: "Assignment", entityId: assignment.Id);
            }
            catch (Exception ex) { _logger.LogWarning(ex, "Notification AssignmentCreate failed"); }

            return Json(new { success = true });
        }
        
        // ── ASSIGNMENT CREATE MANY (AJAX) ────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignmentCreateMany(UserProjectAssignmentCreateManyVM vm)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState
                    .Where(kvp => kvp.Value!.Errors.Any())
                    .ToDictionary(kvp => kvp.Key, kvp => kvp.Value!.Errors.First().ErrorMessage);
                return Json(new { success = false, errors });
            }

            if (!IsSuperviseur)
            {
                var currentUser = await _userMgr.FindByIdAsync(CurrentUserId);
                bool isTech = currentUser?.PosteType == PosteType.TechTerrain
                           || currentUser?.PosteType == PosteType.TechDessin;
                if (isTech)
                    return Json(new { success = false, errors = new Dictionary<string,string> { { "Id", "Accès refusé : lecture seule." } } });
            }

            var targetUser = await _userMgr.FindByIdAsync(vm.UserId);
            if (targetUser == null)
                return Json(new { success = false, errors = new Dictionary<string,string> { { "UserId", "Utilisateur introuvable." } } });

            if (!IsSuperviseur)
            {
                var currentUser = await _userMgr.FindByIdAsync(CurrentUserId);
                bool isChef = currentUser?.PosteType == PosteType.ChefProjet;
                bool needsApproval = isChef && targetUser.PosteType == PosteType.ChefProjet;

                if (needsApproval)
                {
                    var approvalReq2 = await _approvalSvc.CreateAsync(new ApprovalRequest
                    {
                        ProjetId = vm.ProjetId,
                        RequestedByUserId = CurrentUserId,
                        TargetType = "Assignment:Chef",
                        ActionType = $"CreateMany:{vm.UserId}",
                        Status = 0
                    });
                    await LogAsync(vm.ProjetId, "ApprovalRequest", "Assignment", null,
                        $"Demande d'affectations (lots) Chef envoyée pour {targetUser.FirstName} {targetUser.LastName}");
                    try
                    {
                        var adminIds = await Db.Users
                            .Where(u => u.PosteType == PosteType.Administrateur && u.IsActive)
                            .Select(u => u.Id).ToListAsync();
                        await _notifSvc.SendToManyAsync(adminIds,
                            "Demande d'approbation",
                            $"Affectation (lots) d'un chef sur le projet #{vm.ProjetId} attend votre approbation.",
                            entityType: "Approval", entityId: approvalReq2.Id);
                    }
                    catch { /* non bloquant */ }
                    return Json(new { success = true, pendingApproval = true, message = "Demande d'affectations envoyée pour approbation." });
                }
            }

            var newAssignments = new List<UserProjectAssignment>();

            if (targetUser.PosteType == PosteType.ChefProjet || vm.IsAllZones || (vm.ZoneIds == null || !vm.ZoneIds.Any()))
            {
                var exists = await Db.UserProjectAssignments.AnyAsync(a =>
                    a.UserId == vm.UserId && a.ProjetId == vm.ProjetId
                    && a.ZoneId == null && a.IsActive);
                
                if (!exists)
                {
                    newAssignments.Add(new UserProjectAssignment
                    {
                        UserId = vm.UserId, ProjetId = vm.ProjetId, ZoneId = null,
                        IsActive = true, AssignedAt = DateTime.UtcNow
                    });
                }
            }
            else
            {
                var existingZones = await Db.UserProjectAssignments
                    .Where(a => a.UserId == vm.UserId && a.ProjetId == vm.ProjetId && a.IsActive && a.ZoneId != null)
                    .Select(a => a.ZoneId)
                    .ToListAsync();
                
                var globalProjectExists = await Db.UserProjectAssignments
                    .AnyAsync(a => a.UserId == vm.UserId && a.ProjetId == vm.ProjetId && a.IsActive && a.ZoneId == null);

                if (!globalProjectExists)
                {
                    foreach(var zId in vm.ZoneIds.Distinct())
                    {
                        if (!existingZones.Contains(zId))
                        {
                            newAssignments.Add(new UserProjectAssignment
                            {
                                UserId = vm.UserId, ProjetId = vm.ProjetId, ZoneId = zId,
                                IsActive = true, AssignedAt = DateTime.UtcNow
                            });
                        }
                    }
                }
            }

            if (newAssignments.Any())
            {
                Db.UserProjectAssignments.AddRange(newAssignments);
                await Db.SaveChangesAsync();
                
                await LogAsync(vm.ProjetId, "Create", "Assignment", null,
                    $"Affectation(s) crées ({newAssignments.Count} ligne(s)): {targetUser.FirstName} {targetUser.LastName} → Projet {vm.ProjetId}");
            }

            return Json(new { success = true });
        }

        // ── ASSIGNMENT DELETE (AJAX) ─────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignmentDelete(int id)
        {
            // Tech ne peut pas supprimer
            if (!IsSuperviseur)
            {
                var currentUser = await _userMgr.FindByIdAsync(CurrentUserId);
                bool isTech = currentUser?.PosteType == PosteType.TechTerrain
                           || currentUser?.PosteType == PosteType.TechDessin;
                if (isTech)
                    return Json(new { success = false, errors = new Dictionary<string,string> { { "Id", "Accès refusé : lecture seule." } } });
            }

            var a = await Db.UserProjectAssignments.FindAsync(id);
            if (a == null)
                return Json(new { success = false, errors = new Dictionary<string,string> { { "Id", "Affectation introuvable." } } });

            // RBAC : Chef supprimant un Chef → ApprovalRequest
            if (!IsSuperviseur)
            {
                var currentUser = await _userMgr.FindByIdAsync(CurrentUserId);
                bool isChef = currentUser?.PosteType == PosteType.ChefProjet;
                var targetUser = await _userMgr.FindByIdAsync(a.UserId);
                bool needsApproval = isChef && targetUser?.PosteType == PosteType.ChefProjet;

                if (needsApproval)
                {
                    var approvalReq3 = await _approvalSvc.CreateAsync(new ApprovalRequest
                    {
                        ProjetId = a.ProjetId,
                        RequestedByUserId = CurrentUserId,
                        TargetType = "Assignment:Chef",
                        ActionType = $"Delete:{id}",
                        Status = 0
                    });
                    try
                    {
                        var adminIds = await Db.Users
                            .Where(u => u.PosteType == PosteType.Administrateur && u.IsActive)
                            .Select(u => u.Id).ToListAsync();
                        await _notifSvc.SendToManyAsync(adminIds,
                            "Demande d'approbation",
                            $"Suppression d'affectation d'un chef sur le projet #{a.ProjetId} attend votre approbation.",
                            entityType: "Approval", entityId: approvalReq3.Id);
                    }
                    catch { /* non bloquant */ }
                    return Json(new { success = true, pendingApproval = true, message = "Demande de suppression envoyée pour approbation." });
                }
            }

            var deletedUserId  = a.UserId;
            var deletedProjetId = a.ProjetId;
            Db.UserProjectAssignments.Remove(a);
            await Db.SaveChangesAsync();
            await LogAsync(deletedProjetId, "Delete", "Assignment", id, $"Affectation supprimée (Id={id})");

            try
            {
                await _notifSvc.SendAsync(deletedUserId,
                    "Affectation supprimée",
                    "Votre affectation au projet a été retirée.",
                    entityType: "Assignment", entityId: id);
            }
            catch (Exception ex) { _logger.LogWarning(ex, "Notification AssignmentDelete failed"); }

            return Json(new { success = true });
        }
    }
}
