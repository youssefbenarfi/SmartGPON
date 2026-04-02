// ============================================================
// SmartGPON — Program.cs — FRESH START
// ============================================================
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartGPON.Core.Enums;
using SmartGPON.Core.Interfaces;
using SmartGPON.Infrastructure.Data;
using SmartGPON.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

// ── Database ────────────────────────────────────────────────
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"),
        sql =>
        {
            sql.EnableRetryOnFailure(3);
            sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
        }));

// ── Identity ────────────────────────────────────────────────
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(opt =>
{
    opt.Password.RequireDigit = true;
    opt.Password.RequiredLength = 8;
    opt.Password.RequireNonAlphanumeric = false;
    opt.Password.RequireUppercase = true;
    opt.Password.RequireLowercase = true;
    opt.Lockout.MaxFailedAccessAttempts = 10;
    opt.SignIn.RequireConfirmedEmail = false;
    opt.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(opt =>
{
    opt.LoginPath = "/Account/Login";
    opt.AccessDeniedPath = "/Account/AccessDenied";
    opt.SlidingExpiration = true;
    opt.ExpireTimeSpan = TimeSpan.FromHours(8);
    opt.Cookie.HttpOnly = true;
    opt.Cookie.SameSite = Microsoft.AspNetCore.Http.SameSiteMode.Lax;
});

// ── Services DI ─────────────────────────────────────────────
builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<ISecurityService, SecurityService>();
builder.Services.AddScoped<ITreeService, TreeService>();
builder.Services.AddScoped<IUserProjectAssignmentService, UserProjectAssignmentService>();
builder.Services.AddScoped<IApprovalService, ApprovalService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IFibreService, FibreService>();
builder.Services.AddScoped<IValidationService, ValidationService>();
builder.Services.AddScoped<ISplitterService, SplitterService>();
builder.Services.AddScoped<IAttackSimulationService, AttackSimulationService>();
builder.Services.AddScoped<IProgressionService, ProgressionService>();
builder.Services.AddSingleton<SmartGPON.Web.Services.GeminiService>();
builder.Services.AddScoped<SmartGPON.Web.Services.PlanningZoneService>();
builder.Services.AddControllersWithViews(options =>
{
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});

builder.Services.AddSingleton<SmartGPON.Web.Controllers.KioskProcessContext>();
builder.Services.AddHostedService<SmartGPON.Web.Services.TempUploadCleanupService>();

var app = builder.Build();

// ── Middleware ───────────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// ── Initialisation DB (idempotent — ne recrée pas si déjà existante) ─
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Crée la DB si elle n'existe pas — NE SUPPRIME RIEN si elle existe
        db.Database.SetCommandTimeout(300);
        db.Database.EnsureCreated(); // Crée la DB + toutes les tables si nouvelle DB ; no-op si DB existante

        // DDL idempotent — ajouter colonnes manquantes AVANT le seed
        await SmartGPON.Infrastructure.Data.DatabaseInitializer.InitializeAsync(db);

        // ── Schéma Fibres (pour DB existantes — EnsureCreated ne crée pas les tables manquantes) ──
        // DROP si ancien schéma Source/Cible détecté
        await db.Database.ExecuteSqlRawAsync("""
            IF EXISTS (
                SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_NAME='Fibres' AND COLUMN_NAME='SourceEquipementType')
            BEGIN
                DROP TABLE Fibres
            END
            """);

        // Créer Fibres si manquante (nécessaire sur DB existante après DROP ou si jamais créée)
        await db.Database.ExecuteSqlRawAsync("""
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
                CREATE INDEX [IX_Fibres_ZoneId]
                    ON [Fibres] ([ZoneId]);
                CREATE UNIQUE INDEX [IX_Fibres_ZoneId_TypeFibre_Indice]
                    ON [Fibres] ([ZoneId], [TypeFibre], [Indice]);
            END
            """);

        db.Database.SetCommandTimeout(60);

        // ── Colonnes DateDebut/DateFin dans Projets (idempotent) ──────────
        await db.Database.ExecuteSqlRawAsync("""
            IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='Projets' AND COLUMN_NAME='DateDebut')
                ALTER TABLE [Projets] ADD [DateDebut] DATETIME2 NULL;
            IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='Projets' AND COLUMN_NAME='DateFin')
                ALTER TABLE [Projets] ADD [DateFin] DATETIME2 NULL;
            """);

        // ── Colonnes DateDebut/DateFin dans Zones (idempotent) ───────────
        await db.Database.ExecuteSqlRawAsync("""
            IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='Zones' AND COLUMN_NAME='DateDebut')
                ALTER TABLE [Zones] ADD [DateDebut] DATETIME2 NULL;
            IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='Zones' AND COLUMN_NAME='DateFin')
                ALTER TABLE [Zones] ADD [DateFin] DATETIME2 NULL;
            """);

        // ── Table PlanningZones (idempotent) ─────────────────────────────
        await db.Database.ExecuteSqlRawAsync("""
            IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME='PlanningZones')
            BEGIN
                CREATE TABLE [PlanningZones] (
                    [Id]            INT             NOT NULL IDENTITY,
                    [ProjetId]      INT             NOT NULL,
                    [ZoneId]        INT             NOT NULL,
                    [GanttJson]     NVARCHAR(MAX)   NULL,
                    [Description]   NVARCHAR(MAX)   NULL,
                    [GaussJson]     NVARCHAR(MAX)   NULL,
                    [PerteJson]     NVARCHAR(MAX)   NULL,
                    [MarkovJson]    NVARCHAR(MAX)   NULL,
                    [IaAnalyseJson] NVARCHAR(MAX)   NULL,
                    [LastIaCallAt]  DATETIME2       NULL,
                    [VersionToken]  UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID(),
                    [CreatedAt]     DATETIME2       NOT NULL DEFAULT GETUTCDATE(),
                    [UpdatedAt]     DATETIME2       NOT NULL DEFAULT GETUTCDATE(),
                    CONSTRAINT [PK_PlanningZones] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_PlanningZones_Projets] FOREIGN KEY ([ProjetId])
                        REFERENCES [Projets] ([Id]) ON DELETE NO ACTION,
                    CONSTRAINT [FK_PlanningZones_Zones] FOREIGN KEY ([ZoneId])
                        REFERENCES [Zones] ([Id]) ON DELETE NO ACTION,
                    CONSTRAINT [UQ_PlanningZones_ProjetZone] UNIQUE ([ProjetId], [ZoneId])
                );
                CREATE INDEX [IX_PlanningZones_ProjetId] ON [PlanningZones] ([ProjetId]);
                CREATE INDEX [IX_PlanningZones_ZoneId]   ON [PlanningZones] ([ZoneId]);
            END
            """);

        // ── Rôles ────────────────────────────────────────────────────────
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { UserRoles.Superviseur, UserRoles.Visiteur, UserRoles.Membre })
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // ── Utilisateur Administrateur (garantie d'accès minimal) ────────
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        if (await userManager.FindByEmailAsync("admin@smartgpon.local") == null)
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
            var r = await userManager.CreateAsync(admin, "Admin@123456");
            if (r.Succeeded)
            {
                await userManager.AddToRoleAsync(admin, UserRoles.Superviseur);
            }
        }
        // Toute autre génération de données de test se fait désormais via le contrôleur
        // DevResetController (Menu caché accessible aux Superviseurs: /DevReset).
    }
    catch (Exception ex)
    {
        scope.ServiceProvider.GetRequiredService<ILogger<Program>>().LogError(ex, "Seed error");
    }
}

// ── Kiosk launch logic (preserved as-is) ────────────────────
var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();

lifetime.ApplicationStarted.Register(() =>
{
    var url = app.Urls.FirstOrDefault() ?? "http://localhost:5000";
    var profilePath = Path.Combine(Path.GetTempPath(), "SmartGPON_Kiosk");

    try
    {
        // Forcer la fermeture des instances fantômes de ce profil pour éviter la délégation de processus (proxy exit immédiat)
        var searcher = new System.Diagnostics.ProcessStartInfo("powershell", "-NoProfile -Command \"Get-WmiObject Win32_Process -Filter \\\"Name='msedge.exe'\\\" | Where-Object { $_.CommandLine -match 'SmartGPON_Kiosk' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false
        };
        System.Diagnostics.Process.Start(searcher)?.WaitForExit();

        var processStartInfo = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "msedge",
            Arguments = $"--kiosk --no-first-run --disable-infobars --start-fullscreen --user-data-dir=\"{profilePath}\" \"{url}\"",
            UseShellExecute = true
        };

        var browserProcess = new System.Diagnostics.Process
        {
            StartInfo = processStartInfo,
            EnableRaisingEvents = true
        };

        app.Services.GetRequiredService<SmartGPON.Web.Controllers.KioskProcessContext>().BrowserProcess = browserProcess;

        browserProcess.Start();
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Failed to launch Edge in Kiosk mode.");
    }
});

app.Run();
