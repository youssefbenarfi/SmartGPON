// ============================================================
// SmartGPON — Controllers/DevResetController.cs
// Contrôleur de réinitialisation de base de données
// ============================================================
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartGPON.Core.Entities;
using SmartGPON.Core.Enums;
using SmartGPON.Infrastructure.Data;

namespace SmartGPON.Web.Controllers
{
    [AllowAnonymous]
    public class DevResetController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ILogger<DevResetController> _logger;

        public DevResetController(
            ApplicationDbContext db,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ILogger<DevResetController> logger)
        {
            _db = db;
            _userManager = userManager;
            _roleManager = roleManager;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetEmpty()
        {
            await ExecuteResetAsync(false);
            TempData["Success"] = "Base de données réinitialisée et vidée avec succès (Base Vierge).";
            return RedirectToAction("Index", "Home");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetWithMockData()
        {
            await ExecuteResetAsync(true);
            TempData["Success"] = "Base de données réinitialisée et complétée avec les données de test !";
            return RedirectToAction("Index", "Home");
        }

        private async Task ExecuteResetAsync(bool runMockData)
        {
            _logger.LogWarning("DÉBUT DU PROCESSUS DE RÉINITIALISATION DB PAR {User}", User.Identity?.Name);

            // 1. Hard Drop de la BD
            _db.Database.SetCommandTimeout(300);
            await _db.Database.EnsureDeletedAsync();
            await _db.Database.EnsureCreatedAsync();

            // 2. DDL idempotent et Fix de schéma (identique au Program.cs d'origine)
            await DatabaseInitializer.InitializeAsync(_db);

            await _db.Database.ExecuteSqlRawAsync("""
                IF EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Fibres' AND COLUMN_NAME='SourceEquipementType')
                BEGIN
                    DROP TABLE Fibres
                END
                """);

            await _db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME='Fibres')
                BEGIN
                    CREATE TABLE [Fibres] (
                        [Id]        int            NOT NULL IDENTITY,
                        [ZoneId]    int            NOT NULL,
                        [TypeFibre] tinyint        NOT NULL,
                        [Indice]    int            NOT NULL,
                        [Nom]       nvarchar(200)  NOT NULL,
                        [Label]     nvarchar(300)  NULL,
                        [Longueur]  decimal(10,2)  NOT NULL DEFAULT 0,
                        [IsTracked] bit            NOT NULL DEFAULT 1,
                        CONSTRAINT [PK_Fibres] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_Fibres_Zones_ZoneId] FOREIGN KEY ([ZoneId])
                            REFERENCES [Zones] ([Id]) ON DELETE CASCADE
                    );
                    CREATE INDEX [IX_Fibres_ZoneId] ON [Fibres] ([ZoneId]);
                    CREATE UNIQUE INDEX [IX_Fibres_ZoneId_TypeFibre_Indice] ON [Fibres] ([ZoneId], [TypeFibre], [Indice]);
                END
                """);

            _db.Database.SetCommandTimeout(60);

            // 3. Création des Rôles Système de base (essentiel même si vide)
            foreach (var role in new[] { UserRoles.Superviseur, UserRoles.Visiteur, UserRoles.Membre })
            {
                if (!await _roleManager.RoleExistsAsync(role))
                    await _roleManager.CreateAsync(new IdentityRole(role));
            }

            // 4. Recréation de l'utilisateur "admin" de base pour ne pas se bloquer
            if (await _userManager.FindByEmailAsync("admin@smartgpon.local") == null)
            {
                var admin = new ApplicationUser
                {
                    UserName = "admin@smartgpon.local",
                    Email = "admin@smartgpon.local",
                    EmailConfirmed = true,
                    FirstName = "Youssef",
                    LastName = "Admin",
                    PosteType = PosteType.Administrateur,
                    SecurityStamp = Guid.NewGuid().ToString()
                };
                var r = await _userManager.CreateAsync(admin, "Admin@123456");
                if (r.Succeeded)
                {
                    await _userManager.AddToRoleAsync(admin, UserRoles.Superviseur);
                }
            }

            // 5. Exécution du MockData si demandé
            if (runMockData)
            {
                await DataSeeder.SeedTestDataAsync(_db, _userManager, _logger);
            }

            _logger.LogWarning("PROCESSUS DE RÉINITIALISATION DB TERMINÉ.");
        }
    }
}
