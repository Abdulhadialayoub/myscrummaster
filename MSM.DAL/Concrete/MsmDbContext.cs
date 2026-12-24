using Microsoft.EntityFrameworkCore;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete;

public class MsmDbContext(DbContextOptions<MsmDbContext> options) : DbContext(options)
{
    public DbSet<DeveloperEntity> Developers => Set<DeveloperEntity>();
    public DbSet<PersonalAccessTokenEntity> PersonalAccessTokens => Set<PersonalAccessTokenEntity>();
    public DbSet<PasswordResetCodeEntity> PasswordResetCodes => Set<PasswordResetCodeEntity>();
    public DbSet<ProjectEntity> Projects => Set<ProjectEntity>();
    public DbSet<ProjectMemberEntity> ProjectMembers => Set<ProjectMemberEntity>();
    public DbSet<ProjectPlanItemEntity> ProjectPlanItems => Set<ProjectPlanItemEntity>();
    public DbSet<ProjectDiagramEntity> ProjectDiagrams => Set<ProjectDiagramEntity>();
    public DbSet<ProjectMessageEntity> ProjectMessages => Set<ProjectMessageEntity>();
    public DbSet<RepositoryActivityEventEntity> RepositoryActivityEvents => Set<RepositoryActivityEventEntity>();
    public DbSet<TaskClaimEntity> TaskClaims => Set<TaskClaimEntity>();
    public DbSet<ArchitecturalMemoryEntity> ArchitecturalMemories => Set<ArchitecturalMemoryEntity>();
    public DbSet<SystemSettingsEntity> SystemSettings => Set<SystemSettingsEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.Entity<DeveloperEntity>(entity =>
        {
            entity.ToTable("developers");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Email).HasMaxLength(320).IsRequired();
            entity.Property(e => e.DisplayName).HasMaxLength(200);
            entity.Property(e => e.AzureUniqueName).HasMaxLength(320);
            entity.Property(e => e.Role).HasMaxLength(50).IsRequired();
            entity.Property(e => e.PasswordHash).HasMaxLength(500);
            entity.Property(e => e.ExternalSubjectId).HasMaxLength(200);
            entity.Property(e => e.TwoFactorSecretProtected).HasMaxLength(512);
            entity.Property(e => e.TwoFactorPendingSecretProtected).HasMaxLength(512);
            entity.Property(e => e.TwoFactorRecoveryCodesJson).HasMaxLength(4000);
            entity.HasIndex(e => e.Email).IsUnique();
        });

        modelBuilder.Entity<PasswordResetCodeEntity>(entity =>
        {
            entity.ToTable("password_reset_codes");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Email).HasMaxLength(320).IsRequired();
            entity.Property(e => e.CodeHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(e => e.Email);
            entity.HasIndex(e => e.DeveloperId);
        });

        modelBuilder.Entity<PersonalAccessTokenEntity>(entity =>
        {
            entity.ToTable("personal_access_tokens");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DeveloperEmail).HasMaxLength(320).IsRequired();
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.TokenPrefix).HasMaxLength(30).IsRequired();
            entity.Property(e => e.TokenHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => e.DeveloperId);
        });

        modelBuilder.Entity<ProjectEntity>(entity =>
        {
            entity.ToTable("projects");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).HasMaxLength(150).IsRequired();
            entity.Property(e => e.RepositoryName).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(1000);
            entity.Property(e => e.InviteCode).HasMaxLength(40).IsRequired();
            entity.Property(e => e.AzureDevOpsOrgUrl).HasMaxLength(500);
            entity.Property(e => e.AzureDevOpsProject).HasMaxLength(200);
            entity.Property(e => e.AzureDevOpsRepository).HasMaxLength(200);
            entity.Property(e => e.AzureDevOpsPat).HasMaxLength(500);
            entity.HasIndex(e => e.InviteCode).IsUnique();
            entity.HasIndex(e => e.RepositoryName);
        });

        modelBuilder.Entity<ProjectMemberEntity>(entity =>
        {
            entity.ToTable("project_members");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Email).HasMaxLength(320).IsRequired();
            entity.Property(e => e.DisplayName).HasMaxLength(200);
            entity.Property(e => e.Role).HasMaxLength(30).IsRequired();
            entity.Property(e => e.Status).HasMaxLength(30).IsRequired();
            entity.HasIndex(e => new { e.ProjectId, e.Email }).IsUnique();
            entity.HasIndex(e => e.Email);
            entity.HasIndex(e => e.DeveloperId);
        });

        modelBuilder.Entity<ProjectPlanItemEntity>(entity =>
        {
            entity.ToTable("project_plan_items");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.RepositoryName).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(4000);
            entity.Property(e => e.AcceptanceCriteria).HasMaxLength(4000);
            entity.Property(e => e.Milestone).HasMaxLength(200);
            entity.Property(e => e.Section).HasMaxLength(200);
            entity.Property(e => e.Priority).HasMaxLength(30).IsRequired();
            entity.Property(e => e.AssigneeEmail).HasMaxLength(320);
            entity.Property(e => e.AssigneeName).HasMaxLength(200);
            entity.Property(e => e.LinkedBranch).HasMaxLength(300);
            entity.Property(e => e.LinkedPrUrl).HasMaxLength(1000);
            entity.Property(e => e.UpdatedByEmail).HasMaxLength(320);
            entity.Property(e => e.TargetFilesJson).IsRequired();
            entity.HasIndex(e => new { e.ProjectId, e.Status });
            entity.HasIndex(e => e.RepositoryName);
        });

        modelBuilder.Entity<ProjectDiagramEntity>(entity =>
        {
            entity.ToTable("project_diagrams");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).HasMaxLength(120).IsRequired();
            entity.Property(e => e.Source).HasMaxLength(10000).IsRequired();
            entity.Property(e => e.UpdatedByEmail).HasMaxLength(320);
            entity.HasIndex(e => new { e.ProjectId, e.Title }).IsUnique();
        });

        modelBuilder.Entity<ProjectMessageEntity>(entity =>
        {
            entity.ToTable("project_messages");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.AuthorEmail).HasMaxLength(320).IsRequired();
            entity.Property(e => e.AuthorName).HasMaxLength(200);
            // The encrypted form of 2000 characters.
            entity.Property(e => e.Text).HasMaxLength(8100).IsRequired();
            entity.HasIndex(e => new { e.ProjectId, e.PlanItemId, e.CreatedAtUtc });
        });

        modelBuilder.Entity<RepositoryActivityEventEntity>(entity =>
        {
            entity.ToTable("repository_activity_events");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.RepositoryName).HasMaxLength(200).IsRequired();
            entity.Property(e => e.ExternalId).HasMaxLength(200);
            entity.Property(e => e.ExternalUrl).HasMaxLength(1000);
            entity.Property(e => e.AuthorEmail).HasMaxLength(320);
            entity.Property(e => e.AuthorName).HasMaxLength(200);
            entity.Property(e => e.SourceBranch).HasMaxLength(300);
            entity.Property(e => e.TargetBranch).HasMaxLength(300);
            entity.Property(e => e.Title).HasMaxLength(500).IsRequired();
            entity.Property(e => e.Summary).HasMaxLength(4000).IsRequired();
            entity.Property(e => e.ChangedFilesJson).IsRequired();
            entity.HasIndex(e => new { e.RepositoryName, e.OccurredAtUtc });
        });

        modelBuilder.Entity<TaskClaimEntity>(entity =>
        {
            entity.ToTable("task_claims");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DeveloperEmail).HasMaxLength(320).IsRequired();
            entity.Property(e => e.DeveloperName).HasMaxLength(200);
            entity.Property(e => e.RepositoryName).HasMaxLength(200).IsRequired();
            entity.Property(e => e.ActiveBranch).HasMaxLength(300).IsRequired();
            entity.Property(e => e.Summary).HasMaxLength(2000).IsRequired();
            entity.Property(e => e.PlannedFilesJson).IsRequired();
            entity.HasIndex(e => new { e.RepositoryName, e.IsActive, e.ExpiresAtUtc });
        });

        modelBuilder.Entity<ArchitecturalMemoryEntity>(entity =>
        {
            entity.ToTable("architectural_memories");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.RepositoryName).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Title).HasMaxLength(500).IsRequired();
            entity.Property(e => e.Content).IsRequired();
            entity.Property(e => e.RelatedFilesJson).IsRequired();
            entity.Property(e => e.SourceReference).HasMaxLength(300);
            entity.Property(e => e.Embedding).HasColumnType("vector(1536)");
            entity.HasIndex(e => e.RepositoryName);
        });

        modelBuilder.Entity<SystemSettingsEntity>(entity =>
        {
            entity.ToTable("system_settings");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
        });
    }
}
