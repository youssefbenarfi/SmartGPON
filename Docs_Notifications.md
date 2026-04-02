# Système de Notifications — SmartGPON
> Document technique complet — toutes les modifications apportées

---

## Table des matières
1. [Vue d'ensemble](#1-vue-densemble)
2. [Modèle de données](#2-modèle-de-données)
3. [Base de données — SQL](#3-base-de-données--sql)
4. [DbContext](#4-dbcontext)
5. [Interface INotificationService](#5-interface-inotificationservice)
6. [Service NotificationService](#6-service-notificationservice)
7. [Enregistrement DI](#7-enregistrement-di)
8. [Hooks dans les contrôleurs](#8-hooks-dans-les-contrôleurs)
9. [NotificationsController](#9-notificationscontroller)
10. [ViewModels](#10-viewmodels)
11. [RbacControllerBase — badge global](#11-rbaccontrollerbase--badge-global)
12. [UI — _Layout.cshtml](#12-ui--_layoutcshtml)
13. [UI — Views/Notifications/Index.cshtml](#13-ui--viewsnotificationsindexcshtml)
14. [CSS](#14-css)
15. [Règles métier et décisions techniques](#15-règles-métier-et-décisions-techniques)
16. [Fix de build — CS0246 ApplicationUser](#16-fix-de-build--cs0246-applicationuser)

---

## 1. Vue d'ensemble

Le système de notifications permet d'informer chaque utilisateur des événements qui le concernent directement :
affectation à un projet/zone, changement de statut, upload de fichier, approbation/rejet d'une demande, arrivée d'un nouveau membre.

**Architecture :**
- Persistance en base SQL (table `Notifications`)
- Service `INotificationService` injecté dans tous les contrôleurs concernés
- Badge dans la topbar avec polling JS toutes les 60 secondes
- Popup cloche (20 notifications récentes) avec actions inline (Lu / Saluer)
- Page Index complète (50 notifications) avec MarkAllRead

**Entités créées :** `Notification`, `Greeting`

---

## 2. Modèle de données

**Fichier :** `Core/Entities/GponEntities.cs` — ajouté à la fin du fichier

```csharp
public class Notification
{
    public int Id { get; set; }
    [Required] public string UserId { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string Title { get; set; } = string.Empty;
    [Required, MaxLength(500)] public string Message { get; set; } = string.Empty;
    [MaxLength(50)] public string? EntityType { get; set; }
    public int? EntityId { get; set; }
    public bool IsAcknowledgement { get; set; } = false;
    public bool IsRead { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}

public class Greeting
{
    public int Id { get; set; }
    [Required] public string FromUserId { get; set; } = string.Empty;
    [Required] public string ToUserId { get; set; } = string.Empty;
    public DateTime GreetedAt { get; set; } = DateTime.UtcNow;
}
```

> **Note architecture :** les propriétés de navigation vers `ApplicationUser` sont intentionnellement absentes.
> `ApplicationUser` est défini dans `SmartGPON.Infrastructure.Data` — l'ajouter en `using` dans `Core.Entities`
> créerait une dépendance circulaire Core → Infrastructure. Les relations FK sont configurées dans le DbContext
> via `HasOne<ApplicationUser>()` sans lambda (voir section 4).

**Champs notables :**
| Champ | Rôle |
|---|---|
| `IsAcknowledgement` | Anti-boucle : les ACK envoyés aux Chefs ne génèrent pas de nouveau ACK |
| `EntityType` | Contexte de la notif. Convention `"User:{guid}"` pour encoder l'ID utilisateur dans le champ `int?` |
| `EntityId` | ID entité (`int?`). Non utilisé quand l'entity est un User (GUID) |
| `IsRead` + `ReadAt` | Distinction Reçu vs Lu |

---

## 3. Base de données — SQL

**Fichier :** `SQL/01_Schema.sql` — intégré avant le `PRINT` final

```sql
-- ── Notifications ──────────────────────────────────────────────
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Notifications')
BEGIN
    CREATE TABLE [dbo].[Notifications] (
        [Id]                INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [UserId]            NVARCHAR(450)     NOT NULL,
        [Title]             NVARCHAR(150)     NOT NULL,
        [Message]           NVARCHAR(500)     NOT NULL,
        [EntityType]        NVARCHAR(50)      NULL,
        [EntityId]          INT               NULL,
        [IsAcknowledgement] BIT               NOT NULL DEFAULT 0,
        [IsRead]            BIT               NOT NULL DEFAULT 0,
        [CreatedAt]         DATETIME2         NOT NULL DEFAULT GETUTCDATE(),
        [ReadAt]            DATETIME2         NULL,
        CONSTRAINT [FK_Notifications_Users]
            FOREIGN KEY ([UserId]) REFERENCES [dbo].[AspNetUsers]([Id]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_Notifications_UserId]        ON [dbo].[Notifications]([UserId]);
    CREATE INDEX [IX_Notifications_CreatedAt]     ON [dbo].[Notifications]([CreatedAt] DESC);
    CREATE INDEX [IX_Notifications_UserId_IsRead] ON [dbo].[Notifications]([UserId], [IsRead]);
    PRINT 'Table Notifications créée.';
END

-- ── Greetings ──────────────────────────────────────────────────
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Greetings')
BEGIN
    CREATE TABLE [dbo].[Greetings] (
        [Id]          INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [FromUserId]  NVARCHAR(450)     NOT NULL,
        [ToUserId]    NVARCHAR(450)     NOT NULL,
        [GreetedAt]   DATETIME2         NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT [FK_Greetings_FromUser]
            FOREIGN KEY ([FromUserId]) REFERENCES [dbo].[AspNetUsers]([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Greetings_ToUser]
            FOREIGN KEY ([ToUserId]) REFERENCES [dbo].[AspNetUsers]([Id]) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX [UX_Greetings_FromTo] ON [dbo].[Greetings]([FromUserId], [ToUserId]);
    PRINT 'Table Greetings créée.';
END
```

---

## 4. DbContext

**Fichier :** `Infrastructure/Data/ApplicationDbContext.cs`

```csharp
// DbSets ajoutés
public DbSet<Notification> Notifications => Set<Notification>();
public DbSet<Greeting>     Greetings     => Set<Greeting>();
```

**Configuration EF dans `OnModelCreating` :**

```csharp
// Notification — HasOne<T>() sans lambda car pas de nav property dans l'entité Core
builder.Entity<Notification>()
    .HasOne<ApplicationUser>().WithMany()
    .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
builder.Entity<Notification>().HasIndex(e => e.UserId);
builder.Entity<Notification>().HasIndex(e => e.CreatedAt);
builder.Entity<Notification>().HasIndex(e => new { e.UserId, e.IsRead });

// Greeting — deux FK vers ApplicationUser, chacune configurée séparément
builder.Entity<Greeting>()
    .HasOne<ApplicationUser>().WithMany()
    .HasForeignKey(e => e.FromUserId).OnDelete(DeleteBehavior.Restrict);
builder.Entity<Greeting>()
    .HasOne<ApplicationUser>().WithMany()
    .HasForeignKey(e => e.ToUserId).OnDelete(DeleteBehavior.Cascade);
builder.Entity<Greeting>().HasIndex(e => new { e.FromUserId, e.ToUserId }).IsUnique();
```

---

## 5. Interface INotificationService

**Fichier :** `Core/Interfaces/IRbacServices.cs`

```csharp
public interface INotificationService
{
    Task SendAsync(string userId, string title, string message,
                   string? entityType = null, int? entityId = null,
                   bool isAcknowledgement = false);

    Task SendToManyAsync(IEnumerable<string> userIds, string title, string message,
                         string? entityType = null, int? entityId = null);

    Task<List<Notification>> GetUnreadAsync(string userId);
    Task<List<Notification>> GetRecentAsync(string userId, int count = 20);
    Task MarkAsReadAsync(int notificationId, string userId);
    Task MarkAllAsReadAsync(string userId);
    Task<int> GetUnreadCountAsync(string userId);
}
```

---

## 6. Service NotificationService

**Fichier :** `Infrastructure/Services/NotificationService.cs` *(nouveau fichier)*

**Namespace :** `SmartGPON.Infrastructure.Services`

**Comportements clés :**

| Méthode | Comportement |
|---|---|
| `SendAsync` | Vérifie `user.IsActive` avant d'insérer. Retour silencieux si inactif. |
| `SendToManyAsync` | Requête unique pour filtrer les `userIds` actifs, `AddRange` + `SaveChangesAsync` unique |
| `MarkAsReadAsync` | Vérification cross-user (sécurité). Déclenche un ACK aux Chefs si `!IsAcknowledgement && EntityType == "Assignment"` |
| `MarkAllAsReadAsync` | `ExecuteUpdateAsync` (bulk, sans charger en mémoire) |
| `GetUnreadCountAsync` | `CountAsync` simple |

---

## 7. Enregistrement DI

**Fichier :** `Program.cs`

```csharp
builder.Services.AddScoped<INotificationService, NotificationService>();
```
Ajouté après l'enregistrement de `IAuditLogService`.

---

## 8. Hooks dans les contrôleurs

### `AssignmentsController.cs`
- **Injection :** `INotificationService _notifSvc`
- `AssignmentCreate` : notifie l'utilisateur affecté — *"Vous avez été affecté à la zone/projet"*
- `AssignmentDelete` : notifie l'utilisateur retiré — *"Vous avez été retiré de la zone/projet"*

### `ApprovalsAuditControllers.cs`
- **Injection :** `INotificationService _notifSvc`
- `Approve` : notifie le demandeur — *"Demande approuvée"* (re-fetch de `ApprovalRequest` après `ApproveAsync`)
- `Reject` : notifie le demandeur — *"Demande rejetée"*

### `ProjetsController.cs`
- **Injection :** `INotificationService _notifSvc`
- `Edit` (POST) : capture `oldStatut`, envoie `SendToManyAsync` à tous les utilisateurs affectés si le statut a changé — *"Statut projet modifié"*

### `TodoController.cs`
- **Injection :** `INotificationService _notifSvc`
- `UpdateStatutProjet` : notifie les utilisateurs affectés à la zone (excluant `CurrentUserId`) — *"Statut zone mis à jour"*

### `PlanningController.cs`
- **Injection :** `INotificationService _notifSvc`
- `SaveGantt` : récupère `planning` avant l'appel à `SaveGanttAsync`, puis notifie les assignés à la zone — *"Planning mis à jour"*

### `ResourcesController.cs`
- **Injection :** `INotificationService _notifSvc` (5ème paramètre du constructeur, après `IWebHostEnvironment` et `IConfiguration`)
- `Delete` : notifie l'uploadeur si différent de `CurrentUserId` — *"Fichier supprimé"*
- `Upload` : notifie les autres TechDessin actifs sur la même zone — *"Nouveau fichier uploadé sur votre zone"*

### `UsersController.cs`
- **Injection :** `INotificationService _notifSvc`
- `Create` : `SendToManyAsync` à tous les utilisateurs actifs avec `entityType: $"User:{user.Id}"` — *"Nouveau membre"*
  > L'encodage `"User:{guid}"` permet au front de détecter le bouton Saluer et d'extraire l'ID utilisateur.

### `NotificationsController.cs`
- **Injection :** `INotificationService _notifSvc`
- Voir section 9 ci-dessous.

> **Règle universelle :** tous les appels `_notifSvc` sont enveloppés dans `try { } catch { /* non bloquant */ }` — une erreur de notification ne fait jamais échouer l'action principale.

---

## 9. NotificationsController

**Fichier :** `Controllers/NotificationsController.cs`

| Endpoint | Méthode | Auth | Description |
|---|---|---|---|
| `GET /Notifications/Index` | `Index()` | `[Authorize]` | Page complète, 50 notifs, modèle `NotificationsIndexVM` |
| `GET /Notifications/GetRecent` | `GetRecent()` | `[Authorize]` | JSON — 20 notifs récentes pour la popup cloche |
| `POST /Notifications/MarkAllRead` | `MarkAllRead()` | `[ValidateAntiForgeryToken]` | Marquer toutes comme lues. AJAX-aware (retourne JSON si `X-Requested-With`) |
| `POST /Notifications/MarkRead?id={id}` | `MarkRead(int id)` | `[ValidateAntiForgeryToken]` | Marquer une notif comme lue |
| `POST /Notifications/Greet?targetUserId={guid}` | `Greet(string targetUserId)` | `[ValidateAntiForgeryToken]` | Envoie un salut. Contrainte unicité via `Db.Greetings` |
| `GET /Notifications/UnreadCount` | `UnreadCount()` | `[Authorize]` | Retourne `{ count: N }` — utilisé pour le badge polling |

**Méthode helper `MapToVm` :**
```csharp
private static NotifPopupVM MapToVm(Notification n)
{
    bool hasGreetButton = n.EntityType != null && n.EntityType.StartsWith("User:");
    string? greetTargetUserId = hasGreetButton
        ? n.EntityType!.Substring("User:".Length)
        : null;
    return new NotifPopupVM { Id = n.Id, Title = n.Title, Message = n.Message,
        EntityType = n.EntityType, EntityId = n.EntityId,
        IsRead = n.IsRead, IsAcknowledgement = n.IsAcknowledgement,
        CreatedAt = n.CreatedAt, HasGreetButton = hasGreetButton,
        GreetTargetUserId = greetTargetUserId };
}
```

---

## 10. ViewModels

**Fichier :** `ViewModels/ViewModels.cs`

```csharp
public class NotifPopupVM
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? EntityType { get; set; }
    public int? EntityId { get; set; }
    public bool IsRead { get; set; }
    public bool IsAcknowledgement { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool HasGreetButton { get; set; }
    public string? GreetTargetUserId { get; set; }
}

public class NotificationsIndexVM
{
    public List<NotifPopupVM> Items { get; set; } = new();
    public int UnreadCount { get; set; }
}
```

---

## 11. RbacControllerBase — badge global

**Fichier :** `Controllers/RbacControllerBase.cs` — dans `OnActionExecutionAsync`

```csharp
var notifSvc = HttpContext.RequestServices.GetService<INotificationService>();
if (notifSvc != null && User.Identity?.IsAuthenticated == true)
{
    var userId = UserManager.GetUserId(User) ?? "";
    if (!string.IsNullOrEmpty(userId))
        ViewBag.NotifUnreadCount = await notifSvc.GetUnreadCountAsync(userId);
}
```

> Clé séparée de `ViewBag.UnreadAlerts` (approbations existantes) pour éviter toute collision.

---

## 12. UI — _Layout.cshtml

**Fichier :** `Views/Shared/_Layout.cshtml`

### Badge cloche
```razor
@{
  var notifUnread = ViewBag.NotifUnreadCount as int?;
}

<button id="notif-bell-btn" ...>
  <i class="bi bi-bell"></i>
  <span id="notif-badge" class="notif-dot"
        style="@(notifUnread.HasValue && notifUnread > 0 ? "" : "display:none")">
    @(notifUnread ?? 0)
  </span>
</button>
```
Le span `#notif-badge` est toujours présent dans le DOM (masqué si count=0) pour que le JS puisse le mettre à jour sans le recréer.

### Popup header — bouton "Tout lu"
```html
<div class="sg-notif-popup-header">
  <span><i class="bi bi-bell me-1"></i>Notifications récentes</span>
  <div style="display:flex;align-items:center;gap:6px;">
    <button onclick="markAllRead()" title="Tout marquer comme lu"><i class="bi bi-check-all"></i></button>
    <button onclick="toggleNotifPopup()"><i class="bi bi-x-lg"></i></button>
  </div>
</div>
```

### Fonctions JavaScript ajoutées

| Fonction | Description |
|---|---|
| `getAntiForgeryToken()` | Récupère le token CSRF depuis `input[name="__RequestVerificationToken"]` |
| `loadNotifPopup()` | Charge les 20 dernières notifs, rend titre/message/état/boutons |
| `markRead(id)` | POST `MarkRead`, met à jour le DOM, reset `_notifLoaded`, refresh badge |
| `markAllRead()` | POST `MarkAllRead`, nettoie tous les items non lus, reset `_notifLoaded`, refresh badge |
| `greetUser(userId, btn)` | POST `Greet`, désactive le bouton, affiche résultat |
| `refreshNotifBadge()` | GET `UnreadCount`, met à jour `#notif-badge` (count + visibilité) |
| `setInterval(refreshNotifBadge, 60000)` | Polling automatique toutes les 60 secondes |

**Rendu d'un item dans la popup :**
```javascript
`<div class="sg-notif-item${n.isRead ? '' : ' sg-notif-unread'}" id="notif-item-${n.id}">
  <div class="sg-notif-title">${n.title}</div>
  <div class="sg-notif-desc">${n.message}</div>
  <div class="sg-notif-meta">${fmt(n.createdAt)}</div>
  <div class="sg-notif-actions">
    ${!n.isRead ? `<button onclick="markRead(${n.id})">Lu</button>` : ''}
    ${n.hasGreetButton ? `<button onclick="greetUser('${n.greetTargetUserId}', this)">Saluer</button>` : ''}
  </div>
</div>`
```

---

## 13. UI — Views/Notifications/Index.cshtml

**Modèle :** `NotificationsIndexVM` (remplace `List<AuditLogDisplayVM>`)

**Fonctionnalités :**
- Badge "N non lue(s)" dans le titre de la page
- Bouton "Tout marquer comme lu" (form POST avec token CSRF)
- Par notification :
  - Icône différente selon état : `bi-bell-fill` (non lu), `bi-bell` (lu), `bi-check2-circle` (acknowledgement)
  - Badge "Nouveau" si non lue
  - Bouton "Marquer comme lu" (form POST)
  - Bouton "Saluer" si `HasGreetButton == true` (appel AJAX via `greetUserPage()`)
- Highlight visuel `.sg-notif-unread-row` pour les lignes non lues
- `greetUserPage(userId, btn)` : AJAX inline dans le `@section Scripts`

---

## 14. CSS

### `wwwroot/css/site.css` — `.notif-dot` redesigné
Passage d'un point fixe 8×8 à un badge 16px minimum avec count visible :
```css
.notif-dot {
  position: absolute;
  top: 2px; right: 2px;
  min-width: 16px; height: 16px;
  padding: 0 4px;
  background: var(--color-fiber-orange);
  border-radius: 9999px;
  border: 1px solid var(--color-bg-surface);
  font-size: 9px; font-weight: 700; color: #fff;
  display: flex; align-items: center; justify-content: center;
}
```

### `wwwroot/css/gpon-todo.css` — nouvelles classes ajoutées

| Classe | Rôle |
|---|---|
| `.sg-notif-unread` | Fond bleu subtil + bordure gauche bleue (popup) |
| `.sg-notif-title` | Titre de la notification (bold) |
| `.sg-notif-actions` | Conteneur flex pour les boutons d'action |
| `.sg-notif-action-btn` | Bouton action (style outline, hover bleu) |
| `.sg-notif-greet-btn` | Variante verte pour le bouton Saluer |
| `.sg-notif-unread-row` | Highlight ligne non lue (page Index) |

---

## 15. Règles métier et décisions techniques

### Règle universelle
Tous les hooks `_notifSvc` sont `try/catch` non bloquants. Une erreur de notification ne fait jamais échouer l'action principale.

### Anti-boucle d'acknowledgement
`IsAcknowledgement = true` sur les ACK envoyés aux Chefs lors d'un `MarkAsRead` sur une notification d'affectation. `SendAsync` ne déclenche pas d'ACK si `IsAcknowledgement = true`.

### Encodage GUID dans EntityId (int?)
`EntityType = "User:{guid}"` permet de transmettre un ID utilisateur (string/GUID) via le champ `EntityId` de type `int?`. Le contrôleur et le front JS décodent via `StartsWith("User:")` + `Substring`.

### Statut de zone
Les statuts "En cours" / "Non fait" / "Terminé" des zones viennent de `TacheStatut` sur `TodoListeProjet`, pas d'un enum séparé. Le hook est dans `TodoController.UpdateStatutProjet`.

### Validation plan via ApprovalRequest
La validation du plan dessin réutilise `ApprovalRequest` avec `TargetType = "Resource:Validate"`. Pas de nouvelle entité.

### Contrainte unicité Greeting
Index unique SQL `UX_Greetings_FromTo(FromUserId, ToUserId)` + vérification `Db.Greetings.AnyAsync(...)` côté C# avant insertion.

### Polling vs WebSocket/SignalR
Polling toutes les 60 secondes retenu pour la simplicité. Le badge se met aussi à jour localement après chaque `markRead` / `markAllRead` sans attendre le prochain tick.

### Utilisateurs inactifs
`SendAsync` vérifie `user.IsActive` avant insertion. `SendToManyAsync` filtre côté DB. Les comptes désactivés ne reçoivent jamais de notification.

---

## 16. Fix de build — CS0246 ApplicationUser

**Problème détecté lors du `dotnet build` :**

```
CS0246: Le nom de type ou d'espace de noms 'ApplicationUser' est introuvable
  → GponEntities.cs(413,16), (430,16), (431,16)
```

**Cause :** les propriétés de navigation `ApplicationUser User`, `ApplicationUser FromUser`, `ApplicationUser ToUser`
référençaient un type défini dans `SmartGPON.Infrastructure.Data`, créant une dépendance interdite
depuis `SmartGPON.Core.Entities`.

**Correction appliquée :**

| Fichier | Avant | Après |
|---|---|---|
| `Core/Entities/GponEntities.cs` | Nav properties `ApplicationUser` présentes | Supprimées — FK string suffisent |
| `Infrastructure/Data/ApplicationDbContext.cs` | `.HasOne(e => e.User)` (lambda nav property) | `.HasOne<ApplicationUser>()` (type générique, sans nav property) |

**Résultat :** `dotnet build` → **0 erreur, 0 avertissement.**
