// ============================================================
// SmartGPON — ViewModels/UserManagementViewModels.cs — FRESH START
// ============================================================
using System.ComponentModel.DataAnnotations;
using SmartGPON.Core.Enums;

namespace SmartGPON.Web.ViewModels
{
    public class UserListItemViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string FullName => $"{FirstName} {LastName}".Trim();
        public string Role { get; set; } = string.Empty;
        public string? Specialite { get; set; }
        public int? ClientId { get; set; }
        public bool IsActive { get; set; }
        public PosteType PosteType { get; set; }
        public string PosteBadge => PosteType switch
        {
            PosteType.Administrateur => "Admin",
            PosteType.ChefProjet => "Chef",
            PosteType.TechTerrain => "T.Terrain",
            PosteType.TechDessin => "T.Dessin",
            PosteType.Lecteur => "Lec",
            _ => "?"
        };
        public string PosteBadgeCss => PosteType switch
        {
            PosteType.Administrateur => "status-online",
            PosteType.ChefProjet => "status-warning",
            PosteType.TechTerrain => "status-info",
            PosteType.TechDessin => "status-info",
            PosteType.Lecteur => "status-offline",
            _ => ""
        };
    }

    public class UserCreateViewModel
    {
        [Required, MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string LastName { get; set; } = string.Empty;

        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required, DataType(DataType.Password), MinLength(8)]
        public string Password { get; set; } = string.Empty;

        [Required, DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "La confirmation ne correspond pas.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        public string Role { get; set; } = string.Empty;

        [Required]
        public PosteType PosteType { get; set; } = PosteType.Lecteur;

        [MaxLength(100)]
        public string? Specialite { get; set; }

        public int? ClientId { get; set; }

        public bool IsActive { get; set; } = true;

        public List<string> AvailableRoles { get; set; } = new();
    }

    public class UserEditViewModel
    {
        [Required]
        public string Id { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string LastName { get; set; } = string.Empty;

        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        public string Role { get; set; } = string.Empty;

        [Required]
        public PosteType PosteType { get; set; }

        [MaxLength(100)]
        public string? Specialite { get; set; }

        public int? ClientId { get; set; }

        public bool IsActive { get; set; } = true;

        [DataType(DataType.Password), MinLength(8)]
        public string? NewPassword { get; set; }

        [DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "La confirmation ne correspond pas.")]
        public string? ConfirmNewPassword { get; set; }

        public List<string> AvailableRoles { get; set; } = new();
    }

    public class UserDetailsViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string FullName => $"{FirstName} {LastName}".Trim();
        public string Role { get; set; } = string.Empty;
        public string? Specialite { get; set; }
        public int? ClientId { get; set; }
        public bool IsActive { get; set; }
        public bool EmailConfirmed { get; set; }
        public PosteType PosteType { get; set; }
    }

    public class UsersIndexViewModel
    {
        public List<UserListItemViewModel> Users { get; set; } = new();
        // Assignments/Projets/Zones retirés → gérés par AssignmentsIndexViewModel
    }

    public class ProjetSimpleVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
    }

    public class ZoneSimpleVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public int ProjetId { get; set; }
    }

    // ── Assignments Page ViewModels ─────────────────────────────

    /// <summary>Représente une ligne dans la table /Assignments (1 ligne = 1 utilisateur).</summary>
    public class AssignmentUserRowVM
    {
        public string UserId { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string FullName => $"{FirstName} {LastName}".Trim();
        public PosteType PosteType { get; set; }
        public string PosteBadge => PosteType switch
        {
            PosteType.ChefProjet  => "Chef",
            PosteType.TechTerrain => "T.Terrain",
            PosteType.TechDessin  => "T.Dessin",
            _ => "?"
        };
        public string PosteBadgeCss => PosteType switch
        {
            PosteType.ChefProjet  => "status-warning",
            PosteType.TechTerrain => "status-info",
            PosteType.TechDessin  => "status-info",
            _ => ""
        };
        public string? Specialite { get; set; }
        public List<string> ProjetsNoms { get; set; } = new();
        public List<string> ZonesNoms { get; set; } = new();
        public List<UserProjectAssignmentDisplayVM> Assignments { get; set; } = new();
        /// <summary>false si Tech — lecture seule, aucun bouton d'action.</summary>
        public bool CanManage { get; set; }
        /// <summary>true si ChefProjet tente d'affecter/désaffecter un autre Chef → ApprovalRequest.</summary>
        public bool RequiresApproval { get; set; }
    }

    public class AssignmentsIndexViewModel
    {
        public List<AssignmentUserRowVM> UserRows { get; set; } = new();
        public List<ProjetSimpleVM> Projets { get; set; } = new();
        public List<ZoneSimpleVM> Zones { get; set; } = new();
        /// <summary>Liste des utilisateurs sélectionnables dans le popup "Nouvelle affectation".</summary>
        public List<UserListItemViewModel> AssignableUsers { get; set; } = new();
        public bool IsSuperviseur { get; set; }
        public bool IsChef { get; set; }
        public bool IsTech { get; set; }
    }
}
