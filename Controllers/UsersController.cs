// ============================================================
// SmartGPON — Controllers/UsersController.cs — Phase 2 : CRUD Identité seul
// ============================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartGPON.Core.Enums;
using SmartGPON.Core.Interfaces;
using SmartGPON.Infrastructure.Data;
using SmartGPON.Web.ViewModels;

namespace SmartGPON.Web.Controllers
{
    [Authorize(Roles = "Superviseur,Membre")]
    public class UsersController : RbacControllerBase
    {
        private readonly UserManager<ApplicationUser> _userMgr;
        private readonly RoleManager<IdentityRole> _roleMgr;
        private readonly INotificationService _notifSvc;

        public UsersController(ApplicationDbContext db, IUserProjectAssignmentService a, IAuditLogService au,
            UserManager<ApplicationUser> userMgr, RoleManager<IdentityRole> roleMgr,
            INotificationService notifSvc)
            : base(db, a, au)
        { _userMgr = userMgr; _roleMgr = roleMgr; _notifSvc = notifSvc; }

        private static string RoleFromPosteType(PosteType pt) => pt switch
        {
            PosteType.Administrateur => UserRoles.Superviseur,
            PosteType.ChefProjet     => UserRoles.Membre,
            PosteType.TechTerrain    => UserRoles.Membre,
            PosteType.TechDessin     => UserRoles.Membre,
            PosteType.Lecteur        => UserRoles.Visiteur,
            _ => UserRoles.Visiteur
        };

        // ── INDEX ────────────────────────────────────────────────
        public async Task<IActionResult> Index()
        {
            if (!IsSuperviseur) return Forbid();

            var users = await _userMgr.Users.Include(u => u.Client).ToListAsync();
            var userList = new List<UserListItemViewModel>();
            foreach (var u in users)
            {
                var roles = await _userMgr.GetRolesAsync(u);
                userList.Add(new UserListItemViewModel
                {
                    Id = u.Id, Email = u.Email ?? "", FirstName = u.FirstName, LastName = u.LastName,
                    Role = roles.FirstOrDefault() ?? "", Specialite = u.Specialite,
                    ClientId = u.ClientId, IsActive = u.IsActive, PosteType = u.PosteType
                });
            }

            return View(new UsersIndexViewModel { Users = userList });
        }

        // ── CREATE (AJAX) ────────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(UserCreateViewModel vm)
        {
            if (!IsSuperviseur) return Forbid();
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            vm.Role = RoleFromPosteType(vm.PosteType);
            vm.AvailableRoles = new List<string> { UserRoles.Superviseur, UserRoles.Visiteur, UserRoles.Membre };
            ModelState.Remove("Role");
            ModelState.Remove("AvailableRoles");

            if (!ModelState.IsValid)
            {
                if (isAjax)
                {
                    var errors = ModelState
                        .Where(kvp => kvp.Value!.Errors.Any())
                        .ToDictionary(kvp => kvp.Key, kvp => kvp.Value!.Errors.First().ErrorMessage);
                    return Json(new { success = false, errors });
                }
                return View(vm);
            }

            var user = new ApplicationUser
            {
                UserName = vm.Email, Email = vm.Email, EmailConfirmed = true,
                FirstName = vm.FirstName, LastName = vm.LastName,
                Specialite = vm.Specialite, ClientId = vm.ClientId,
                IsActive = vm.IsActive, PosteType = vm.PosteType,
                SecurityStamp = Guid.NewGuid().ToString()
            };
            var result = await _userMgr.CreateAsync(user, vm.Password);
            if (!result.Succeeded)
            {
                if (isAjax)
                {
                    var errors = new Dictionary<string, string>();
                    foreach (var e in result.Errors)
                    {
                        string propName = "Password";
                        if (e.Code.Contains("Email") || e.Code.Contains("UserName")) propName = "Email";
                        if (!errors.ContainsKey(propName)) errors.Add(propName, e.Description);
                    }
                    return Json(new { success = false, errors });
                }
                foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
                return View(vm);
            }
            await _userMgr.AddToRoleAsync(user, vm.Role);
            try
            {
                var allActiveUserIds = await Db.Users
                    .Where(u => u.IsActive && u.Id != user.Id)
                    .Select(u => u.Id).ToListAsync();
                await _notifSvc.SendToManyAsync(allActiveUserIds,
                    "Nouveau membre",
                    $"{user.FirstName} {user.LastName} a rejoint l'équipe.",
                    entityType: $"User:{user.Id}",
                    entityId: null);
            }
            catch { /* non bloquant */ }
            await LogAsync(null, "Create", "User", null, $"Utilisateur créé: {user.Email} ({vm.PosteType})");

            if (isAjax) return Json(new { success = true });
            TempData["Success"] = "Utilisateur créé.";
            return RedirectToAction(nameof(Index));
        }

        // ── EDIT (AJAX) ──────────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(UserEditViewModel vm)
        {
            if (!IsSuperviseur) return Forbid();
            bool isAjax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";

            vm.Role = RoleFromPosteType(vm.PosteType);
            vm.AvailableRoles = new List<string> { UserRoles.Superviseur, UserRoles.Visiteur, UserRoles.Membre };
            ModelState.Remove("Role");
            ModelState.Remove("AvailableRoles");

            if (!ModelState.IsValid)
            {
                if (isAjax)
                {
                    var errors = ModelState
                        .Where(kvp => kvp.Value!.Errors.Any())
                        .ToDictionary(kvp => kvp.Key, kvp => kvp.Value!.Errors.First().ErrorMessage);
                    return Json(new { success = false, errors });
                }
                return View(vm);
            }

            var user = await _userMgr.FindByIdAsync(vm.Id);
            if (user == null)
                return isAjax ? Json(new { success = false, errors = new Dictionary<string,string>{ {"Id","Utilisateur introuvable."} } }) : NotFound();

            user.FirstName = vm.FirstName; user.LastName = vm.LastName;
            user.Email = vm.Email; user.UserName = vm.Email;
            user.Specialite = vm.Specialite; user.ClientId = vm.ClientId;
            user.IsActive = vm.IsActive; user.PosteType = vm.PosteType;

            var result = await _userMgr.UpdateAsync(user);
            if (!result.Succeeded)
            {
                if (isAjax)
                {
                    var errorsDict = new Dictionary<string, string>();
                    foreach (var e in result.Errors)
                    {
                        string propName = "NewPassword";
                        if (e.Code.Contains("Email") || e.Code.Contains("UserName")) propName = "Email";
                        if (!errorsDict.ContainsKey(propName)) errorsDict.Add(propName, e.Description);
                    }
                    return Json(new { success = false, errors = errorsDict });
                }
                foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
                return View(vm);
            }

            var currentRoles = await _userMgr.GetRolesAsync(user);
            await _userMgr.RemoveFromRolesAsync(user, currentRoles);
            await _userMgr.AddToRoleAsync(user, vm.Role);

            if (!string.IsNullOrEmpty(vm.NewPassword))
            {
                var token = await _userMgr.GeneratePasswordResetTokenAsync(user);
                await _userMgr.ResetPasswordAsync(user, token, vm.NewPassword);
            }

            await LogAsync(null, "Update", "User", null, $"Utilisateur modifié: {user.Email}");

            if (isAjax) return Json(new { success = true });
            TempData["Success"] = "Utilisateur modifié.";
            return RedirectToAction(nameof(Index));
        }

        // ── DELETE ───────────────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            if (!IsSuperviseur) return Forbid();
            var user = await _userMgr.FindByIdAsync(id);
            if (user == null) return NotFound();
            await _userMgr.DeleteAsync(user);
            await LogAsync(null, "Delete", "User", null, $"Utilisateur supprimé: {user.Email}");
            TempData["Success"] = "Utilisateur supprimé.";
            return RedirectToAction(nameof(Index));
        }

        // ── USER DETAILS (GET → JSON pour popup 👁 — CONSERVÉ INTACT) ───
        [HttpGet]
        public async Task<IActionResult> UserDetails(string id)
        {
            if (!IsSuperviseur) return Forbid();
            var user = await _userMgr.FindByIdAsync(id);
            if (user == null) return NotFound();
            var roles = await _userMgr.GetRolesAsync(user);

            var assignments = await Db.UserProjectAssignments
                .Include(a => a.Projet).Include(a => a.Zone)
                .Where(a => a.UserId == id && a.IsActive)
                .Select(a => new {
                    a.Id, a.ProjetId, ProjetNom = a.Projet.Nom,
                    ProjetStatut = (int)a.Projet.Statut,
                    a.ZoneId, ZoneNom = a.Zone != null ? a.Zone.Nom : (string?)null
                }).ToListAsync();

            return Json(new
            {
                id = user.Id, email = user.Email, firstName = user.FirstName, lastName = user.LastName,
                fullName = $"{user.FirstName} {user.LastName}".Trim(),
                role = roles.FirstOrDefault() ?? "", specialite = user.Specialite,
                posteType = (int)user.PosteType, posteTypeName = user.PosteType.ToString(),
                isActive = user.IsActive, emailConfirmed = user.EmailConfirmed,
                clientId = user.ClientId, assignments
            });
        }
    }
}
