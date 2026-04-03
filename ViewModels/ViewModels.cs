// ============================================================
// SmartGPON — ViewModels/ViewModels.cs — FRESH START
// ============================================================
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using SmartGPON.Core.Enums;

namespace SmartGPON.Web.ViewModels
{
    // ═══════════════════════════════════════════════════════════
    // CLIENT
    // ═══════════════════════════════════════════════════════════
    public class ClientCreateVM : IValidatableObject
    {
        [Required, MaxLength(200)] public string Nom { get; set; } = string.Empty;
        [Required, MaxLength(50)]  public string Code { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        [Required, MaxLength(100)] public string Representateur { get; set; } = string.Empty;
        [MaxLength(20)] public string? Tel { get; set; }
        [MaxLength(150), EmailAddress] public string? Email { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (string.IsNullOrWhiteSpace(Tel) && string.IsNullOrWhiteSpace(Email))
            {
                yield return new ValidationResult(
                    "Le Téléphone ou l'Email est obligatoire.",
                    new[] { nameof(Tel), nameof(Email) }
                );
            }
        }
    }
    public class ClientUpdateVM : IValidatableObject
    {
        public int Id { get; set; }
        [Required, MaxLength(200)] public string Nom { get; set; } = string.Empty;
        [Required, MaxLength(50)]  public string Code { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        [Required, MaxLength(100)] public string Representateur { get; set; } = string.Empty;
        [MaxLength(20)] public string? Tel { get; set; }
        [MaxLength(150), EmailAddress] public string? Email { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (string.IsNullOrWhiteSpace(Tel) && string.IsNullOrWhiteSpace(Email))
            {
                yield return new ValidationResult(
                    "Le Téléphone ou l'Email est obligatoire.",
                    new[] { nameof(Tel), nameof(Email) }
                );
            }
        }
    }
    public class ClientDisplayVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public string Representateur { get; set; } = string.Empty;
        public string? Tel { get; set; }
        public string? Email { get; set; }
        public int ProjetCount { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // PROJET
    // ═══════════════════════════════════════════════════════════
    public class ProjetCreateVM
    {
        public int ClientId { get; set; }
        [Required, MaxLength(200)] public string Nom { get; set; } = string.Empty;
        public ProjetStatut Statut { get; set; } = ProjetStatut.EnCours;
        public DateTime? DateDebut { get; set; }
        public DateTime? DateFin { get; set; }
    }
    public class ProjetUpdateVM
    {
        public int Id { get; set; }
        public int ClientId { get; set; }
        [Required, MaxLength(200)] public string Nom { get; set; } = string.Empty;
        public ProjetStatut Statut { get; set; }
        public DateTime? DateDebut { get; set; }
        public DateTime? DateFin { get; set; }
    }
    public class ProjetDisplayVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public ProjetStatut Statut { get; set; }
        public string ClientNom { get; set; } = string.Empty;
        public int ClientId { get; set; }
        public int ZoneCount { get; set; }
        public decimal Progression { get; set; }
        public DateTime? DateDebut { get; set; }
        public DateTime? DateFin { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // ZONE
    // ═══════════════════════════════════════════════════════════
    public class ZoneCreateVM
    {
        public int ProjetId { get; set; }
        [Required, MaxLength(200)] public string Nom { get; set; } = string.Empty;
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public DateTime? DateDebut { get; set; }
        public DateTime? DateFin { get; set; }
    }
    public class ZoneUpdateVM
    {
        public int Id { get; set; }
        public int ProjetId { get; set; }
        [Required, MaxLength(200)] public string Nom { get; set; } = string.Empty;
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public DateTime? DateDebut { get; set; }
        public DateTime? DateFin { get; set; }
    }
    public class ZoneDisplayVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public string ProjetNom { get; set; } = string.Empty;
        public int ProjetId { get; set; }
        public int OltCount { get; set; }
        public decimal Progression { get; set; }
        public DateTime? DateDebut { get; set; }
        public DateTime? DateFin { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // OLT
    // ═══════════════════════════════════════════════════════════
    public class OltCreateVM
    {
        public int ZoneId { get; set; }
        [Required, MaxLength(100)] public string Nom { get; set; } = string.Empty;
        [MaxLength(50)] public string? IpAddress { get; set; }
        public int NbrePorts { get; set; }
        public bool IsTracked { get; set; } = false;
    }
    public class OltUpdateVM
    {
        public int Id { get; set; }
        public int ZoneId { get; set; }
        [Required, MaxLength(100)] public string Nom { get; set; } = string.Empty;
        [MaxLength(50)] public string? IpAddress { get; set; }
        public int NbrePorts { get; set; }
        public bool IsTracked { get; set; } = false;
    }
    public class OltDisplayVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public string? IpAddress { get; set; }
        public int NbrePorts { get; set; }
        public string ZoneNom { get; set; } = string.Empty;
        public int ZoneId { get; set; }
        public int FdtCount { get; set; }
        public bool IsTracked { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // FDT
    // ═══════════════════════════════════════════════════════════
    public class FdtCreateVM
    {
        public int OltId { get; set; }
        [Required, MaxLength(100)] public string Nom { get; set; } = string.Empty;
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public bool IsTracked { get; set; } = true;
    }
    public class FdtUpdateVM
    {
        public int Id { get; set; }
        public int OltId { get; set; }
        [Required, MaxLength(100)] public string Nom { get; set; } = string.Empty;
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public bool IsTracked { get; set; } = true;
    }
    public class FdtDisplayVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public string OltNom { get; set; } = string.Empty;
        public int OltId { get; set; }
        public int SplitterCount { get; set; }
        public int FatCount { get; set; }
        public int BpiCount { get; set; }
        public bool IsTracked { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // SPLITTER
    // ═══════════════════════════════════════════════════════════
    public class SplitterCreateVM
    {
        public int FdtId { get; set; }
        [Required] public TypeSplitter TypeSplitter { get; set; }
        [Required] public int Quantite { get; set; }
    }
    public class SplitterUpdateVM
    {
        public int Id { get; set; }
        public int FdtId { get; set; }
        [Required] public TypeSplitter TypeSplitter { get; set; }
        [Required] public int Quantite { get; set; }
        public bool IsActive { get; set; }
    }
    public class SplitterDisplayVM
    {
        public int Id { get; set; }
        public TypeSplitter TypeSplitter { get; set; }
        public int Quantite { get; set; }
        public bool IsActive { get; set; }
        public string FdtNom { get; set; } = string.Empty;
        public int FdtId { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // FAT
    // ═══════════════════════════════════════════════════════════
    public class FatCreateVM
    {
        public int FdtId { get; set; }
        [Required, MaxLength(100)] public string Nom { get; set; } = string.Empty;
        public int Capacite { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public bool IsTracked { get; set; } = true;
    }
    public class FatUpdateVM
    {
        public int Id { get; set; }
        public int FdtId { get; set; }
        [Required, MaxLength(100)] public string Nom { get; set; } = string.Empty;
        public int Capacite { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public bool IsTracked { get; set; } = true;
    }
    public class FatDisplayVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public int Capacite { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public string FdtNom { get; set; } = string.Empty;
        public int FdtId { get; set; }
        public bool IsTracked { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // BPI
    // ═══════════════════════════════════════════════════════════
    public class BpiCreateVM
    {
        public int FdtId { get; set; }
        [Required, MaxLength(100)] public string Nom { get; set; } = string.Empty;
        public int Capacite { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public bool IsTracked { get; set; } = true;
    }
    public class BpiUpdateVM
    {
        public int Id { get; set; }
        public int FdtId { get; set; }
        [Required, MaxLength(100)] public string Nom { get; set; } = string.Empty;
        public int Capacite { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public bool IsTracked { get; set; } = true;
    }
    public class BpiDisplayVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public int Capacite { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public string FdtNom { get; set; } = string.Empty;
        public int FdtId { get; set; }
        public bool IsTracked { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // BOITIER ETAGE
    // ═══════════════════════════════════════════════════════════
    public class BoitierEtageCreateVM
    {
        [Required] public int BpiId { get; set; }
        [Required, MaxLength(100)] public string Nom { get; set; } = string.Empty;
        [Required, Range(0, 99)] public int Etage { get; set; }
        [Required, Range(1, 999)] public int Capacite { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public bool IsTracked { get; set; } = true;
    }
    public class BoitierEtageUpdateVM
    {
        public int Id { get; set; }
        [Required] public int BpiId { get; set; }
        [Required, MaxLength(100)] public string Nom { get; set; } = string.Empty;
        [Required, Range(0, 99)] public int Etage { get; set; }
        [Required, Range(1, 999)] public int Capacite { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public bool IsTracked { get; set; } = true;
    }
    public class BoitierEtageDisplayVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public int BpiId { get; set; }
        public string BpiNom { get; set; } = string.Empty;
        public int Etage { get; set; }
        public int Capacite { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public bool IsTracked { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // FIBRE
    // ═══════════════════════════════════════════════════════════
    public class FibreCreateVM
    {
        public int ZoneId { get; set; }
        [Required] public TypeFibre TypeFibre { get; set; }
        [Range(0.01, double.MaxValue, ErrorMessage = "La longueur doit être supérieure à 0")] public decimal Longueur { get; set; }
        [MaxLength(300)] public string? Label { get; set; }
        public bool IsTracked { get; set; } = true;
    }
    public class FibreUpdateVM
    {
        public int Id { get; set; }
        public int ZoneId { get; set; }
        [Required] public TypeFibre TypeFibre { get; set; }
        [Range(0.01, double.MaxValue, ErrorMessage = "La longueur doit être supérieure à 0")] public decimal Longueur { get; set; }
        [MaxLength(300)] public string? Label { get; set; }
        public bool IsTracked { get; set; } = true;
    }
    public class FibreDisplayVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public string? Label { get; set; }
        public TypeFibre TypeFibre { get; set; }
        public int Indice { get; set; }
        public decimal Longueur { get; set; }
        public bool IsTracked { get; set; }
        public int ZoneId { get; set; }
        public string ZoneNom { get; set; } = string.Empty;
    }

    // ═══════════════════════════════════════════════════════════
    // CHAMBRE
    // ═══════════════════════════════════════════════════════════
    public class ChambreCreateVM
    {
        public int ZoneId { get; set; }
        public decimal Latitude { get; set; }
        public decimal Longitude { get; set; }
    }
    public class ChambreUpdateVM
    {
        public int Id { get; set; }
        public int ZoneId { get; set; }
        public decimal Latitude { get; set; }
        public decimal Longitude { get; set; }
    }
    public class ChambreDisplayVM
    {
        public int Id { get; set; }
        public decimal Latitude { get; set; }
        public decimal Longitude { get; set; }
        public int ZoneId { get; set; }
        public string ZoneNom { get; set; } = string.Empty;
    }

    // ═══════════════════════════════════════════════════════════
    // VALIDATION
    // ═══════════════════════════════════════════════════════════
    public class ValidationCreateVM
    {
        public int ProjetId { get; set; }
        [Required] public EquipementType EquipementType { get; set; }
        public int EquipementId { get; set; }
        public ValidationStatut Statut { get; set; } = ValidationStatut.EnAttente;
        [MaxLength(500)] public string? Commentaire { get; set; }
    }
    public class ValidationUpdateVM
    {
        public int Id { get; set; }
        public int ProjetId { get; set; }
        public ValidationStatut Statut { get; set; }
        [MaxLength(500)] public string? Commentaire { get; set; }
    }
    public class ValidationDisplayVM
    {
        public int Id { get; set; }
        public int ProjetId { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string TechNom { get; set; } = string.Empty;      // snapshot
        public string TechPrenom { get; set; } = string.Empty;    // snapshot
        public EquipementType EquipementType { get; set; }
        public int EquipementId { get; set; }
        public ValidationStatut Statut { get; set; }
        public string? Commentaire { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // AUDIT LOG
    // ═══════════════════════════════════════════════════════════
    public class AuditLogDisplayVM
    {
        public int Id { get; set; }
        public string? UserId { get; set; }
        public int? ProjetId { get; set; }
        public string ActionType { get; set; } = string.Empty;
        public string EntityType { get; set; } = string.Empty;
        public int? EntityId { get; set; }
        public string? NomTech { get; set; }       // snapshot
        public string? PrenomTech { get; set; }     // snapshot
        public string Description { get; set; } = string.Empty;
        public DateTime OccurredAt { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // RESOURCE
    // ═══════════════════════════════════════════════════════════
    public class ResourceCreateVM
    {
        public int ProjetId { get; set; }
        public int? ZoneId { get; set; }
        [Required, MaxLength(255)] public string NomFichier { get; set; } = string.Empty;
        [Required, MaxLength(500)] public string CheminFichier { get; set; } = string.Empty;
    }
    public class ResourceUpdateVM
    {
        public int Id { get; set; }
        public int ProjetId { get; set; }
        public int? ZoneId { get; set; }
        [Required, MaxLength(255)] public string NomFichier { get; set; } = string.Empty;
        [Required, MaxLength(500)] public string CheminFichier { get; set; } = string.Empty;
    }
    public class ResourceDisplayVM
    {
        public int Id { get; set; }
        public string NomFichier { get; set; } = string.Empty;
        public string CheminFichier { get; set; } = string.Empty;
        public int ProjetId { get; set; }
        public int? ZoneId { get; set; }
        public string ProjetNom { get; set; } = string.Empty;
        public string? ZoneNom { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // APPROVAL REQUEST
    // ═══════════════════════════════════════════════════════════
    public class ApprovalRequestDisplayVM
    {
        public int Id { get; set; }
        public int ProjetId { get; set; }
        public string ProjetNom { get; set; } = string.Empty;
        public string RequestedByUserId { get; set; } = string.Empty;
        public string TargetType { get; set; } = string.Empty;
        public string ActionType { get; set; } = string.Empty;
        public int Status { get; set; }
        public string? Commentaire { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // ATTACK SIMULATION
    // ═══════════════════════════════════════════════════════════
    public class AttackSimulationCreateVM
    {
        public int? OltId { get; set; }
        [Required, MaxLength(2000)] public string Description { get; set; } = string.Empty;
        public NiveauRisque NiveauRisque { get; set; } = NiveauRisque.Moyen;
        // A1 — champs injectés par le controller (non modifiables par l'utilisateur)
        public string LaunchedByUserId { get; set; } = string.Empty;
        public SimulationStatut Statut { get; set; } = SimulationStatut.EnAttente;
        [MaxLength(2000)] public string? ResultatDetails { get; set; }
        public DateTime DateLancement { get; set; }
    }
    public class AttackSimulationDisplayVM
    {
        public int Id { get; set; }
        public int? OltId { get; set; }
        public string? OltNom { get; set; }
        public string LaunchedByUserId { get; set; } = string.Empty;
        public SimulationStatut Statut { get; set; }
        public NiveauRisque NiveauRisque { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? ResultatDetails { get; set; }
        public DateTime DateLancement { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // NETWORK ALERT
    // ═══════════════════════════════════════════════════════════
    public class NetworkAlertDisplayVM
    {
        public int Id { get; set; }
        public int? OltId { get; set; }
        public string? OltNom { get; set; }
        public string Message { get; set; } = string.Empty;
        public AlertSeverite Severite { get; set; }
        public DateTime OccurredAt { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // MALICIOUS OLT
    // ═══════════════════════════════════════════════════════════
    public class MaliciousOltDisplayVM
    {
        public int Id { get; set; }
        public int? OltId { get; set; }
        public string? OltNom { get; set; }
        public string Reason { get; set; } = string.Empty;
        public DateTime DetectedAt { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // USER PROJECT ASSIGNMENT
    // ═══════════════════════════════════════════════════════════
    public class UserProjectAssignmentCreateVM
    {
        [Required] public string UserId { get; set; } = string.Empty;
        public int ProjetId { get; set; }
        public int? ZoneId { get; set; }
    }
    public class UserProjectAssignmentCreateManyVM
    {
        [Required] public string UserId { get; set; } = string.Empty;
        public int ProjetId { get; set; }
        public List<int>? ZoneIds { get; set; }
        public bool IsAllZones { get; set; }
    }
    public class UserProjectAssignmentDisplayVM
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        /// <summary>Auto-chargé depuis ApplicationUser.Specialite, affiché readonly dans les popups.</summary>
        public string? Specialite { get; set; }
        public int ProjetId { get; set; }
        public string ProjetNom { get; set; } = string.Empty;
        public PosteType PosteType { get; set; }
        public int? ZoneId { get; set; }
        public string? ZoneNom { get; set; }
        public bool IsActive { get; set; }
        public DateTime AssignedAt { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // RESOURCE — FILE UPLOAD SYSTEM (P4)
    // ═══════════════════════════════════════════════════════════

    /// <summary>Upload d'un nouveau fichier.</summary>
    public class ResourceUploadVM
    {
        public int ProjetId { get; set; }
        public int? ZoneId  { get; set; }
        [Required] public IFormFile File { get; set; } = null!;
    }

    /// <summary>Renommage d'un fichier existant (Edit A5).</summary>
    public class ResourceRenameVM
    {
        public int Id       { get; set; }
        public int ProjetId { get; set; }
        [Required, MaxLength(255)] public string NomFichier { get; set; } = string.Empty;
    }

    /// <summary>Affichage d'un fichier dans _FileList.</summary>
    public class ResourceFileVM
    {
        public int      Id              { get; set; }
        public int      ProjetId        { get; set; }
        public int?     ZoneId          { get; set; }
        public string   NomFichier      { get; set; } = string.Empty;
        public string   FileExtension   { get; set; } = string.Empty;
        public string   ContentType     { get; set; } = string.Empty;
        public long     FileSize        { get; set; }
        public string?  UploadedByNom   { get; set; }
        public DateTime UploadedAt      { get; set; }
        // Droits calculés (jamais de valeur numérique enum)
        public bool CanDeleteDirect    { get; set; }
        public bool CanRequestDelete   { get; set; }
        public bool HasPendingDeletion { get; set; }
    }

    /// <summary>Demande de suppression en attente (PendingDeletions).</summary>
    public class DeletionRequestVM
    {
        public int      Id             { get; set; }
        public int      ResourceId     { get; set; }
        public int      ProjetId       { get; set; }
        public string   NomFichier     { get; set; } = string.Empty;
        public string   RequestedByNom { get; set; } = string.Empty;
        public DateTime RequestedAt    { get; set; }
        public string?  CommentaireRejet { get; set; }
    }

    /// <summary>Page de détail d'un Projet avec fichiers (P8).</summary>
    public class ProjetDetailsVM
    {
        public int    Id        { get; set; }
        public string Nom       { get; set; } = string.Empty;
        public string ClientNom { get; set; } = string.Empty;
        public SmartGPON.Core.Enums.ProjetStatut Statut { get; set; }
        public IEnumerable<ResourceFileVM>    Files            { get; set; } = Enumerable.Empty<ResourceFileVM>();
        public IEnumerable<DeletionRequestVM> PendingDeletions { get; set; } = Enumerable.Empty<DeletionRequestVM>();
        public bool CanUpload { get; set; }
        public bool CanReview { get; set; }
    }

    /// <summary>Page de détail d'une Zone avec fichiers (P8).</summary>
    public class ZoneDetailsVM
    {
        public int      Id        { get; set; }
        public string   Nom       { get; set; } = string.Empty;
        public string   ProjetNom { get; set; } = string.Empty;
        public int      ProjetId  { get; set; }
        public decimal? Latitude  { get; set; }
        public decimal? Longitude { get; set; }
        public IEnumerable<ResourceFileVM>    Files            { get; set; } = Enumerable.Empty<ResourceFileVM>();
        public IEnumerable<DeletionRequestVM> PendingDeletions { get; set; } = Enumerable.Empty<DeletionRequestVM>();
        public bool CanUpload { get; set; }
        public bool CanReview { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // TODO + PROGRESSION ViewModels
    // ═══════════════════════════════════════════════════════════
    public class TodoProjetVM
    {
        public int ProjetId { get; set; }
        public string ProjetNom { get; set; } = string.Empty;
        public decimal Progression { get; set; }
        public SmartGPON.Core.Enums.ProjetStatut Statut { get; set; }
        public bool CanUpdate { get; set; }
        public List<TodoZoneItemVM> Zones { get; set; } = new();
    }
    public class TodoZoneItemVM
    {
        public int TodoId { get; set; }
        public int ZoneId { get; set; }
        public string ZoneNom { get; set; } = string.Empty;
        public decimal Progression { get; set; }
        public SmartGPON.Core.Enums.TacheStatut Statut { get; set; }
        public bool CanUpdate { get; set; }
    }
    public class TodoZoneVM
    {
        public int ZoneId { get; set; }
        public string ZoneNom { get; set; } = string.Empty;
        public decimal Progression { get; set; }
        public bool CanUpdate { get; set; }
        public List<TodoEntiteVM> Entites { get; set; } = new();
    }
    public class TodoEntiteVM
    {
        public int TodoId { get; set; }
        public SmartGPON.Core.Enums.EquipementType Type { get; set; }
        public string Nom { get; set; } = string.Empty;
        public SmartGPON.Core.Enums.TacheStatut Statut { get; set; }
        public bool IsOlt { get; set; }
        public bool IsTracked { get; set; }
        public bool CanUpdate { get; set; }
    }
    public class NotifPopupVM
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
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

    // Progression display dans Index Projets/Zones
    public class ProjetDisplayProgVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public decimal Progression { get; set; }
        public SmartGPON.Core.Enums.ProjetStatut Statut { get; set; }
    }
    public class ZoneDisplayProgVM
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public decimal Progression { get; set; }
        public int ProjetId { get; set; }
        public string ProjetNom { get; set; } = string.Empty;
    }
}
