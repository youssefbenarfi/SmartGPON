# Plan d'implémentation — Refactorisation Users / Assignments

> **Périmètre** : Séparer la page "Utilisateurs" actuelle en 2 pages distinctes, avec RBAC complet.
> **Règle absolue** : Pas de migrations EF — aucune modification de schéma requise ici.
> **Standard UI** : Toutes les opérations de création/édition (Users ET Assignments) doivent strictement utiliser le **même pattern de popup (Modal AJAX avec `<template>` + Wrapper `sg-modal-overlay`)** tel qu'il est défini dans `OLTs/Index.cshtml`.

---

## Analyse de l'existant

### Ce qui existe (à garder / réutiliser)

| Élément | Fichier | Statut |
|---|---|---|
| `UserListItemViewModel` | `UserManagementViewModels.cs` | ✅ Garder tel quel |
| `UserCreateViewModel` | `UserManagementViewModels.cs` | ✅ Garder tel quel |
| `UserEditViewModel` | `UserManagementViewModels.cs` | ✅ Garder tel quel |
| `UserDetailsViewModel` | `UserManagementViewModels.cs` | ✅ Garder tel quel |
| `UserProjectAssignmentDisplayVM` | `ViewModels.cs` L533 | 🔧 Enrichir (+ Specialite readonly) |
| `UserProjectAssignmentCreateVM` | `ViewModels.cs` L526 | ✅ Garder tel quel |
| `ProjetSimpleVM`, `ZoneSimpleVM` | `UserManagementViewModels.cs` | ✅ Garder tel quel |
| `UsersIndexViewModel` | `UserManagementViewModels.cs` | 🔧 Simplifier (retirer Assignments/Projets/Zones) |
| `ApprovalRequest` entity | `GponEntities.cs` L270 | ✅ Existant — payload encodé dans `TargetType`/`ActionType` |
| `IApprovalService` | `IRbacServices.cs` | ✅ Existant (à injecter) |
| Layout sidebar | `_Layout.cshtml` | 🔧 Déplacer Users footer + Ajouter Assignments dans Gestion |

### Ce qui n'existe pas (à créer)

- `AssignmentsController.cs`
- `Views/Assignments/Index.cshtml` (Avec modale AJAX structurée)
- `AssignmentsIndexViewModel`
- `AssignmentUserRowVM` (ligne enrichie : User + affectations groupées + Specialite)

---

## Vue d'ensemble des 2 pages cibles

### Page 1 — `/Users` (Superviseur only, footer sidebar)

```
CRUD classique de l'identité des comptes utilisateurs (AUCUNE AFFECTATION).
Table : Nom | Prénom | Email | Poste (badge) | Spécialité | Rôle Identity | Statut | Actions
Actions par ligne : [Détails popup Profil] [Modifier (Popup Edit-User)] [Supprimer (Form POST)]
Bouton haut : "Ajouter un utilisateur" → Ouvre Popup Create-User (Même architecture OLT AJAX)
```

### Page 2 — `/Assignments` (Superviseur + Chef + Tech, section Gestion sidebar)

```
Table orientée "par utilisateur" (Chef + Tech uniquement, jamais Admin/Lecteur)
Colonnes : Utilisateur | Poste | Spécialité | Projet(s) | Zone(s) | Actions
Actions : [👁 Détails (User Profil)] [🔗 Affectations (popup Modale classique OLT)] [si CanManage → 🗑 Supprimer tout]
Bouton haut : [si !IsTech] "Nouvelle affectation" → Popup Modale classique OLT
Filtres client-side : Nom/Prénom + Projet + Zone + Poste
Dans les popups, la sélection d'un utilisateur auto-charge Poste + Spécialité en text readonly.
```

---

## RBAC détaillé — `/Assignments`

| Acteur | Ce qu'il voit | Peut faire directement | Nécessite ApprovalRequest |
|--------|---------------|------------------------|---------------------------|
| **Superviseur** | Tous Chef + Tech | Tout | Rien |
| **ChefProjet** | Lui-même + Tech de ses projets + Chefs partageant un projet | Assigner/désassigner Tech | Assigner/désassigner lui-même ou un autre Chef |
| **Tech** | Lui-même + Tech de ses projets + Chefs partageant un projet | Rien (Lecture seule) | — |

---

## Plan par phases

---

### PHASE 1 — ViewModels

**Fichiers** : `ViewModels/UserManagementViewModels.cs` + `ViewModels/ViewModels.cs`

#### 1.1 — Simplifier `UsersIndexViewModel`

```csharp
// AVANT (avec Assignments)
// APRÈS
public class UsersIndexViewModel {
    public List<UserListItemViewModel> Users { get; set; } = new();
}
// ProjetSimpleVM et ZoneSimpleVM restent utilisés par AssignmentsIndexViewModel
```

#### 1.2 — Enrichir `UserProjectAssignmentDisplayVM` (`ViewModels.cs`)

```csharp
public class UserProjectAssignmentDisplayVM {
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string? Specialite { get; set; }   // NOUVEAU — auto-chargé readonly
    public int ProjetId { get; set; }
    public string ProjetNom { get; set; } = string.Empty;
    public AssignmentType AssignmentType { get; set; }
    public int? ZoneId { get; set; }
    public string? ZoneNom { get; set; }
    public bool IsActive { get; set; }
    public DateTime AssignedAt { get; set; }
}
```

#### 1.3 — Créer `AssignmentUserRowVM` (dans `UserManagementViewModels.cs`)

```csharp
public class AssignmentUserRowVM {
    public string UserId { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName => $"{FirstName} {LastName}".Trim();
    public PosteType PosteType { get; set; }
    public string PosteBadge => PosteType switch {
        PosteType.ChefProjet  => "Chef",
        PosteType.TechTerrain => "T.Terrain",
        PosteType.TechDessin  => "T.Dessin",
        _ => "?"
    };
    public string PosteBadgeCss => PosteType switch {
        PosteType.ChefProjet  => "status-warning",
        PosteType.TechTerrain => "status-info",
        PosteType.TechDessin  => "status-info",
        _ => ""
    };
    public string? Specialite { get; set; } // NOUVEAU
    public List<string> ProjetsNoms { get; set; } = new(); 
    public List<string> ZonesNoms { get; set; } = new(); 
    public List<UserProjectAssignmentDisplayVM> Assignments { get; set; } = new();
    
    public bool CanManage { get; set; }           
    public bool RequiresApproval { get; set; }    
}
```

#### 1.4 — Créer `AssignmentsIndexViewModel`

```csharp
public class AssignmentsIndexViewModel {
    public List<AssignmentUserRowVM> UserRows { get; set; } = new();
    public List<ProjetSimpleVM> Projets { get; set; } = new();
    public List<ZoneSimpleVM> Zones { get; set; } = new();
    
    // Pour select popup
    public List<UserListItemViewModel> AssignableUsers { get; set; } = new();
    public bool IsSuperviseur { get; set; }
    public bool IsChef { get; set; }
    public bool IsTech { get; set; }
}
```

---

### PHASE 2 — Refactorisation `UsersController`

**Fichier** : `Controllers/UsersController.cs`

- `Index()` GET : suppression des requêtes `Db.UserProjectAssignments`, `Db.Projets`, `Db.Zones`.
- **`Create()` et `Edit(string id)`** : Laissent le code gérant l'AJAX tel quel (renvoi `{ success = true }` ou dictionnaire d'erreurs en JSON), le même pattern que pour les OLTs.
- Actions complètes supprimées : `AssignmentCreate()`, `AssignmentDelete()`.
- L'action **`UserDetails()` GET JSON** : CONSERVÉE 100% INTACTE (sert au bouton 👁).

---

### PHASE 3 — Refactorisation `Views/Users/Index.cshtml` (Modales Identité)

**Objectif** : CRUD Identité Utilisateur (via des `template` AJAX format OLT). Plus d'affectations.

1. **Supprimer de la page :**
   - `<div id="mode-gestion">` et le bouton `#btn-toggle-mode`.
   - `<template id="template-create-assignment">`.
   - L'appel JS de création d'affectation (`openCreateAssignmentModal()`, `submitForm()` s'il est mal lié, `deleteAssignment()`).
   - Mettre à la poubelle le bouton 🔗 `<button onclick="showUserAssignments(...)">` sur chaque ligne.

2. **Conserver / Adapter (Format OLT) :**
   - Vérifier la présence en bas de page du Wrapper Global HTML (`<div id="sg-modal-overlay">...<form id="sg-active-form">...</div>`) comme dans `OLTs/Index.cshtml`.
   - Avoir `<template id="template-create-user">` (identique au Create existant).
   - Avoir `<template id="template-edit-user">` (identique à l'Edit existant).
   - Conserver un handler générique `document.addEventListener('submit', ...)` qui Fetch JSON la création et rafraîchit la page (`window.location.reload()`).

---

### PHASE 4 — Nouveau `AssignmentsController`

**Fichier** : `Controllers/AssignmentsController.cs` (CRÉER)

```csharp
[Authorize(Roles = "Superviseur,Membre")]
public class AssignmentsController : RbacControllerBase
{
    private readonly UserManager<ApplicationUser> _userMgr;
    private readonly IApprovalService _approvalSvc;

    // ── INDEX ──────────────────────────────────────────────────
    public async Task<IActionResult> Index() {
        string currentUserId = CurrentUserId;
        var currentUser = await _userMgr.FindByIdAsync(currentUserId);
        bool isChef = currentUser?.PosteType == PosteType.ChefProjet;
        bool isTech = currentUser?.PosteType == PosteType.TechTerrain || currentUser?.PosteType == PosteType.TechDessin;

        // Limiter visibilité des users à l'équipe + scope RBAC.
    }

    // ── UserAssignmentsJson (pour la popup de gestion des affectations déjà créées)
    [HttpGet]
    public async Task<IActionResult> UserAssignmentsJson(string userId)

    // ── AssignmentCreate (AJAX) ────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignmentCreate(UserProjectAssignmentCreateVM vm) {
        var targetUser = await _userMgr.FindByIdAsync(vm.UserId);
        var currentUser = await _userMgr.FindByIdAsync(CurrentUserId);
        bool isChef = currentUser?.PosteType == PosteType.ChefProjet;

        bool needsApproval = isChef && targetUser.PosteType == PosteType.ChefProjet;

        if (needsApproval) {
            // Encode payload
            await _approvalSvc.CreateAsync(new ApprovalRequest {
                ProjetId = vm.ProjetId,
                RequestedByUserId = CurrentUserId,
                TargetType = "Assignment:Chef",
                ActionType = $"Create:{vm.UserId}:{(int)vm.AssignmentType}:{vm.ZoneId}",
                Status = 0
            });
            return Json(new { success = true, pendingApproval = true, message = "Demande d'affectation envoyée." });
        }
        // Sinon : insertion en BDD et return JSON success
    }

    // ── AssignmentDelete (AJAX) ────────────────────────────────
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignmentDelete(int id)
}
```

---

### PHASE 5 — `Views/Assignments/Index.cshtml` (Modales Affectation Format OLT)

#### Structure de Vue Principale

```html
<!-- Table Principale -->
<table class="sg-table" id="tbl-assignments">
  <!-- ... -->
  <td>
    <div class="d-flex gap-1">
      <button class="btn btn-sm btn-outline-info" onclick="openUserDetailsPopup('@row.UserId')" title="Détails Profil"><i class="bi bi-eye"></i></button>
      <button class="btn btn-sm btn-outline-primary" onclick="openUserAssignmentsPopup('@row.UserId')" title="Gérer Affectations"><i class="bi bi-link-45deg"></i></button>
      
      @if(row.CanManage) {
        <button class="btn btn-sm btn-outline-danger" onclick="deleteAllUserAssignments('@row.UserId')"><i class="bi bi-trash"></i></button>  
      }
    </div>
  </td>
</table>

<!-- MÊME ARCHITECTURE GLOBALE QUE OLT (Le Wrapper caché partagé) -->
<div id="sg-modal-overlay" style="...">
  <div class="gpon-modal" style="max-width:500px;">
    <div class="modal-body"><form id="sg-active-form"></form></div>
    <!-- ... boutons enregistrer / annuler ... -->
  </div>
</div>

<!-- Template AJAX: Nouvelle affection -->
<template id="template-create-assignment">
  <select name="UserId" class="form-select user-autofill-select" onchange="autoFillSpesialteAndPoste(this)">
    @foreach (var u in Model.AssignableUsers) {
        <option value="@u.Id" data-poste="@u.PosteBadge" data-specialite="@(u.Specialite ?? "")">
            @u.FullName
        </option>
    }
  </select>

  <!-- Champs readonly auto-remplis (Classes plutôt que IDs strict) -->
  <input type="text" class="form-control display-poste" readonly />
  <input type="text" class="form-control display-specialite" readonly />

  <select name="AssignmentType" class="form-select" required>
    <option value="@((int)AssignmentType.ChefProjet)">Chef Projet</option>
    <!-- ... -->
  </select>
</template>
```

#### JavaScript Architecture OLT :
```javascript
function closeModal() {
  document.getElementById('sg-modal-overlay').style.display = 'none';
  document.getElementById('sg-active-form').innerHTML = '';
  // Réinitialiser la largeur pour ne pas polluer les autres popups (ex: Détails)
  var modalBox = document.querySelector('.gpon-modal');
  if (modalBox) modalBox.style.maxWidth = '500px';
}

function openCreateModal() {
  var form = document.getElementById('sg-active-form');
  form.innerHTML = document.getElementById('template-create-assignment').innerHTML;
  form.setAttribute('action', '/Assignments/AssignmentCreate');
  
  // Élargir la popup dynamiquement à 600px pour loger les 5 dropdowns de l'affectation
  var modalBox = document.querySelector('.gpon-modal');
  if (modalBox) modalBox.style.maxWidth = '600px';

  document.getElementById('sg-modal-overlay').style.display = 'flex';
}

function openUserAssignmentsPopup(userId) {
  // Configurer le Form / Contenu de la popup
  // ...
  
  // Élargir la popup dynamiquement à 600px
  var modalBox = document.querySelector('.gpon-modal');
  if (modalBox) modalBox.style.maxWidth = '600px';

  document.getElementById('sg-modal-overlay').style.display = 'flex';
}

function autoFillSpesialteAndPoste(sel) {
    var opt = sel.options[sel.selectedIndex];
    // DOM traversal
    var container = sel.closest('form') || sel.closest('.modal-content') || document;
    var inputPoste = container.querySelector('.display-poste');
    var inputSpec = container.querySelector('.display-specialite');
    
    if (inputPoste) inputPoste.value = opt.dataset.poste || '';
    if (inputSpec) inputSpec.value = opt.dataset.specialite || '';
}

// Handler Submit global partagé (architecture OLTs/Index.cshtml)
document.addEventListener('submit', async function(e) {
  if (e.target.id !== 'sg-active-form') return;
  e.preventDefault();
  // ... Submit fetch AJAX standard qui reload si {success:true}
});
```

---

### PHASE 6 — Sidebar `_Layout.cshtml`

**Fichier** : `Views/Shared/_Layout.cshtml`

```razor
<!-- L155 (section Gestion) : AJOUTER /Assignments -->
@if (!User.IsInRole("Visiteur"))
{
  <a asp-controller="Assignments" asp-action="Index" class="@Nav("assignments")">
    <span class="nav-icon"><i class="bi bi-people-fill"></i></span>
    <span class="nav-text">Affectations</span>
  </a>
}

<!-- L195-201 (sidebar-footer) : AJOUTER /Users (si Superviseur) -->
@if (User.IsInRole("Superviseur"))
{
  <a asp-controller="Users" asp-action="Index" class="nav-link-sg">
    <span class="nav-icon"><i class="bi bi-person-gear"></i></span>
    <span class="nav-text">Utilisateurs</span>
  </a>
}
```
