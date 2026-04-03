// ============================================================
// SmartGPON — Infrastructure/Data/DatabaseInitializer.cs
// SQL DDL idempotent — IF NOT EXISTS par colonne/table
// Zéro migration EF — appliqué au démarrage via Program.cs
// ============================================================
using Microsoft.EntityFrameworkCore;

namespace SmartGPON.Infrastructure.Data
{
    public static class DatabaseInitializer
    {
        public static async Task InitializeAsync(ApplicationDbContext db)
        {
            await AddClientContactColumns(db);
            await AddResourceMetadataColumns(db);
            await CreateDeletionRequestsTable(db);
            await AddProjetProgression(db);
            await AddZoneProgression(db);
            await CreateTodoListeProjetTable(db);
            await CreateTodoListeZoneTable(db);
            await AddIsTrackedColumns(db);
            await AddUserPosteType(db);
            await CreateNotificationsTable(db);
            await CreateGreetingsTable(db);
            await AddApprovalCommentaireColumn(db);
        }

        private static async Task AddClientContactColumns(ApplicationDbContext db)
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Clients' AND COLUMN_NAME='Representateur')
                BEGIN
                    ALTER TABLE Clients ADD Representateur nvarchar(100) NOT NULL DEFAULT ''
                    ALTER TABLE Clients ADD Tel nvarchar(20) NULL
                    ALTER TABLE Clients ADD Email nvarchar(150) NULL
                END
                """);
        }

        private static async Task AddIsTrackedColumns(ApplicationDbContext db)
        {
            // Olts.IsTracked — DEFAULT 0 (Pré-installé par défaut)
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Olts' AND COLUMN_NAME='IsTracked')
                BEGIN
                    ALTER TABLE Olts
                    ADD IsTracked bit NOT NULL DEFAULT 0
                END
                """);

            // Fdts.IsTracked — DEFAULT 1
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Fdts' AND COLUMN_NAME='IsTracked')
                BEGIN
                    ALTER TABLE Fdts
                    ADD IsTracked bit NOT NULL DEFAULT 1
                END
                """);

            // Fats.IsTracked — DEFAULT 1
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Fats' AND COLUMN_NAME='IsTracked')
                BEGIN
                    ALTER TABLE Fats
                    ADD IsTracked bit NOT NULL DEFAULT 1
                END
                """);

            // Bpis.IsTracked — DEFAULT 1
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Bpis' AND COLUMN_NAME='IsTracked')
                BEGIN
                    ALTER TABLE Bpis
                    ADD IsTracked bit NOT NULL DEFAULT 1
                END
                """);

            // BoitiersEtage.IsTracked — DEFAULT 1
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='BoitiersEtage' AND COLUMN_NAME='IsTracked')
                BEGIN
                    ALTER TABLE BoitiersEtage
                    ADD IsTracked bit NOT NULL DEFAULT 1
                END
                """);
        }

        private static async Task AddResourceMetadataColumns(ApplicationDbContext db)
        {
            // Colonne 1 — UploadedByUserId
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Resources' AND COLUMN_NAME='UploadedByUserId')
                BEGIN
                    ALTER TABLE Resources
                    ADD UploadedByUserId nvarchar(450) NOT NULL DEFAULT ''
                END
                """);

            // Colonne 2 — UploadedAt
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Resources' AND COLUMN_NAME='UploadedAt')
                BEGIN
                    ALTER TABLE Resources
                    ADD UploadedAt datetime2 NOT NULL DEFAULT GETUTCDATE()
                END
                """);

            // Colonne 3 — FileSize
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Resources' AND COLUMN_NAME='FileSize')
                BEGIN
                    ALTER TABLE Resources
                    ADD FileSize bigint NOT NULL DEFAULT 0
                END
                """);

            // Colonne 4 — FileExtension
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Resources' AND COLUMN_NAME='FileExtension')
                BEGIN
                    ALTER TABLE Resources
                    ADD FileExtension nvarchar(10) NOT NULL DEFAULT ''
                END
                """);

            // Colonne 5 — ContentType
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Resources' AND COLUMN_NAME='ContentType')
                BEGIN
                    ALTER TABLE Resources
                    ADD ContentType nvarchar(100) NOT NULL DEFAULT ''
                END
                """);
        }

        private static async Task CreateDeletionRequestsTable(ApplicationDbContext db)
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.TABLES
                    WHERE TABLE_NAME='DeletionRequests')
                BEGIN
                    CREATE TABLE DeletionRequests (
                        Id                int           IDENTITY(1,1) PRIMARY KEY,
                        ResourceId        int           NOT NULL,
                        RequestedByUserId nvarchar(450) NOT NULL,
                        ProjetId          int           NOT NULL,
                        Statut            tinyint       NOT NULL DEFAULT 0,
                        RequestedAt       datetime2     NOT NULL DEFAULT GETUTCDATE(),
                        ReviewedByUserId  nvarchar(450) NULL,
                        ReviewedAt        datetime2     NULL,
                        CommentaireRejet  nvarchar(500) NULL,
                        CONSTRAINT FK_DeletionRequests_Resources
                            FOREIGN KEY (ResourceId) REFERENCES Resources(Id)
                            ON DELETE NO ACTION,
                        CONSTRAINT FK_DeletionRequests_Projets
                            FOREIGN KEY (ProjetId) REFERENCES Projets(Id)
                            ON DELETE NO ACTION
                    )
                    CREATE INDEX IX_DeletionRequests_ResourceId
                        ON DeletionRequests(ResourceId)
                    CREATE INDEX IX_DeletionRequests_ProjetId_Statut
                        ON DeletionRequests(ProjetId, Statut)
                END
                """);
        }

        private static async Task AddProjetProgression(ApplicationDbContext db)
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Projets' AND COLUMN_NAME='Progression')
                BEGIN
                    ALTER TABLE Projets
                    ADD Progression decimal(5,2) NOT NULL DEFAULT 0
                END
                """);
        }

        private static async Task AddZoneProgression(ApplicationDbContext db)
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='Zones' AND COLUMN_NAME='Progression')
                BEGIN
                    ALTER TABLE Zones
                    ADD Progression decimal(5,2) NOT NULL DEFAULT 0
                END
                """);
        }

        private static async Task CreateTodoListeProjetTable(ApplicationDbContext db)
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.TABLES
                    WHERE TABLE_NAME='TodoListesProjets')
                BEGIN
                    CREATE TABLE TodoListesProjets (
                        Id        int      IDENTITY(1,1) PRIMARY KEY,
                        ProjetId  int      NOT NULL,
                        ZoneId    int      NOT NULL,
                        Statut    tinyint  NOT NULL DEFAULT 0,
                        UpdatedAt datetime2 NOT NULL DEFAULT GETUTCDATE(),
                        CONSTRAINT FK_TodoListesProjets_Projets
                            FOREIGN KEY (ProjetId) REFERENCES Projets(Id)
                            ON DELETE CASCADE,
                        CONSTRAINT FK_TodoListesProjets_Zones
                            FOREIGN KEY (ZoneId) REFERENCES Zones(Id)
                            ON DELETE NO ACTION
                    )
                    CREATE INDEX IX_TodoListesProjets_ProjetId
                        ON TodoListesProjets(ProjetId)
                    CREATE INDEX IX_TodoListesProjets_ZoneId
                        ON TodoListesProjets(ZoneId)
                END
                """);
        }

        private static async Task CreateTodoListeZoneTable(ApplicationDbContext db)
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.TABLES
                    WHERE TABLE_NAME='TodoListesZones')
                BEGIN
                    CREATE TABLE TodoListesZones (
                        Id             int           IDENTITY(1,1) PRIMARY KEY,
                        ZoneId         int           NOT NULL,
                        EquipementType tinyint       NOT NULL,
                        EquipementId   int           NOT NULL,
                        EquipementNom  nvarchar(100) NOT NULL,
                        Statut         tinyint       NOT NULL DEFAULT 0,
                        UpdatedAt      datetime2     NOT NULL DEFAULT GETUTCDATE(),
                        CONSTRAINT FK_TodoListesZones_Zones
                            FOREIGN KEY (ZoneId) REFERENCES Zones(Id)
                            ON DELETE CASCADE
                    )
                    CREATE INDEX IX_TodoListesZones_ZoneId
                        ON TodoListesZones(ZoneId)
                    CREATE INDEX IX_TodoListesZones_ZoneId_Statut
                        ON TodoListesZones(ZoneId, Statut)
                END
                """);
        }
        private static async Task AddUserPosteType(ApplicationDbContext db)
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='AspNetUsers' AND COLUMN_NAME='PosteType')
                BEGIN
                    ALTER TABLE AspNetUsers
                    ADD PosteType tinyint NOT NULL DEFAULT 4
                END
                """);
        }

        private static async Task CreateNotificationsTable(ApplicationDbContext db)
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.TABLES
                    WHERE TABLE_NAME='Notifications')
                BEGIN
                    CREATE TABLE Notifications (
                        Id                 int           IDENTITY(1,1) PRIMARY KEY,
                        UserId             nvarchar(450) NOT NULL,
                        Title              nvarchar(150) NOT NULL,
                        Message            nvarchar(500) NOT NULL,
                        EntityType         nvarchar(50)  NULL,
                        EntityId           int           NULL,
                        IsAcknowledgement  bit           NOT NULL DEFAULT 0,
                        IsRead             bit           NOT NULL DEFAULT 0,
                        CreatedAt          datetime2     NOT NULL DEFAULT GETUTCDATE(),
                        ReadAt             datetime2     NULL,
                        CONSTRAINT FK_Notifications_AspNetUsers
                            FOREIGN KEY (UserId) REFERENCES AspNetUsers(Id)
                            ON DELETE CASCADE
                    )
                    CREATE INDEX IX_Notifications_UserId_IsRead
                        ON Notifications(UserId, IsRead)
                    CREATE INDEX IX_Notifications_CreatedAt
                        ON Notifications(CreatedAt)
                END
                """);
        }

        private static async Task CreateGreetingsTable(ApplicationDbContext db)
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.TABLES
                    WHERE TABLE_NAME='Greetings')
                BEGIN
                    CREATE TABLE Greetings (
                        Id          int           IDENTITY(1,1) PRIMARY KEY,
                        FromUserId  nvarchar(450) NOT NULL,
                        ToUserId    nvarchar(450) NOT NULL,
                        GreetedAt   datetime2     NOT NULL DEFAULT GETUTCDATE(),
                        CONSTRAINT FK_Greetings_FromUser
                            FOREIGN KEY (FromUserId) REFERENCES AspNetUsers(Id)
                            ON DELETE NO ACTION,
                        CONSTRAINT FK_Greetings_ToUser
                            FOREIGN KEY (ToUserId) REFERENCES AspNetUsers(Id)
                            ON DELETE NO ACTION
                    )
                    CREATE INDEX IX_Greetings_ToUserId
                        ON Greetings(ToUserId)
                    CREATE INDEX IX_Greetings_FromUserId_ToUserId
                        ON Greetings(FromUserId, ToUserId)
                END
                """);
        }

        private static async Task AddApprovalCommentaireColumn(ApplicationDbContext db)
        {
            await db.Database.ExecuteSqlRawAsync("""
                IF NOT EXISTS (
                    SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME='ApprovalRequests' AND COLUMN_NAME='Commentaire')
                BEGIN
                    ALTER TABLE ApprovalRequests ADD Commentaire nvarchar(500) NULL
                END
                """);
        }
    }
}
