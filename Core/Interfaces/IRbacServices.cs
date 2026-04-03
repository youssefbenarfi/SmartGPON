// ============================================================
// SmartGPON — Core/Interfaces/IRbacServices.cs — FRESH START
// ============================================================
using SmartGPON.Core.Entities;
using SmartGPON.Core.Enums;
using System.Security.Claims;

namespace SmartGPON.Core.Interfaces
{
    // ── UserProjectAssignment ───────────────────────────────
    public interface IUserProjectAssignmentService
    {
        /// <summary>Get all assignments for a project.</summary>
        Task<List<UserProjectAssignment>> GetByProjetAsync(int projetId);

        /// <summary>Get all assignments for a user.</summary>
        Task<List<UserProjectAssignment>> GetByUserAsync(string userId);

        /// <summary>Check if user is assigned to project with any role.</summary>
        Task<bool> IsAssignedToProjectAsync(string userId, int projetId);

        /// <summary>Check if user is assigned to project with a specific PosteType.</summary>
        Task<bool> IsAssignedToProjectAsync(string userId, int projetId, PosteType posteType);

        /// <summary>Determine if ClaimsPrincipal can write to project scope.</summary>
        Task<bool> CanWriteProjectScopeAsync(ClaimsPrincipal user, int projetId);

        /// <summary>Get all projetIds accessible to user based on role.</summary>
        Task<List<int>> GetAccessibleProjetIdsAsync(ClaimsPrincipal user);

        Task<UserProjectAssignment> CreateAsync(UserProjectAssignment assignment);
        Task DeleteAsync(int id);
    }

    // ── AuditLog ────────────────────────────────────────────
    public interface IAuditLogService
    {
        Task LogAsync(string? userId, int? projetId, string actionType,
                      string entityType, int? entityId, string description,
                      string? nomTech = null, string? prenomTech = null);

        Task<List<AuditLog>> GetLogsAsync(int? projetId = null, int page = 1, int pageSize = 50);
    }

    // ── Approval ────────────────────────────────────────────
    public interface IApprovalService
    {
        Task<List<ApprovalRequest>> GetByProjetAsync(int projetId);
        Task<List<ApprovalRequest>> GetPendingAsync();
        Task<List<ApprovalRequest>> GetAllAsync();
        Task<ApprovalRequest> CreateAsync(ApprovalRequest request);
        Task ApproveAsync(int id, string? commentaire = null);
        Task RejectAsync(int id, string? commentaire = null);
    }

    // ── Notification ────────────────────────────────────────
    public interface INotificationService
    {
        /// <summary>
        /// Envoie une notification à un utilisateur actif.
        /// </summary>
        /// <param name="userId">Identifiant du destinataire.</param>
        /// <param name="title">Titre court affiché dans le panneau.</param>
        /// <param name="message">Message détaillé.</param>
        /// <param name="entityType">Type de l'entité concernée ("Projet", "Zone", "Resource"...).</param>
        /// <param name="entityId">Id de l'entité concernée (optionnel).</param>
        /// <param name="isAcknowledgement">True pour les accusés de réception (ne génèrent pas de nouvel accusé).</param>
        Task SendAsync(string userId, string title, string message,
                       string? entityType = null, int? entityId = null,
                       bool isAcknowledgement = false);

        /// <summary>
        /// Envoie la même notification à plusieurs utilisateurs actifs.
        /// </summary>
        Task SendToManyAsync(IEnumerable<string> userIds, string title, string message,
                             string? entityType = null, int? entityId = null);

        /// <summary>
        /// Récupère les notifications non lues d'un utilisateur (pour le panneau in-app).
        /// </summary>
        Task<List<Notification>> GetUnreadAsync(string userId);

        /// <summary>
        /// Récupère les N notifications les plus récentes d'un utilisateur (lues et non lues).
        /// </summary>
        Task<List<Notification>> GetRecentAsync(string userId, int count = 20);

        /// <summary>
        /// Marque une notification comme lue et enregistre l'heure de lecture.
        /// Déclenche un accusé de réception vers l'émetteur si applicable.
        /// </summary>
        Task MarkAsReadAsync(int notificationId, string userId);

        /// <summary>
        /// Marque toutes les notifications d'un utilisateur comme lues.
        /// </summary>
        Task MarkAllAsReadAsync(string userId);

        /// <summary>
        /// Retourne le nombre de notifications non lues (pour le badge de la cloche).
        /// </summary>
        Task<int> GetUnreadCountAsync(string userId);
    }
}
