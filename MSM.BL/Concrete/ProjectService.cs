using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using MSM.BL.Abstract;
using MSM.BL.Helpers;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.BL.Concrete;

public class ProjectService(
    IProjectRepository projectRepository,
    IDeveloperRepository developerRepository,
    ITeamNotificationPublisher notificationPublisher,
    IActiveWorkStore activeWorkStore,
    IOptions<MsmOptions> options,
    TimeProvider timeProvider) : IProjectService
{
    public static readonly Guid DefaultProjectId = Guid.Parse("00000000-0000-0000-0000-000000000101");
    private const string InviteAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private readonly MsmOptions _options = options.Value;

    public async Task<ServiceResult<ProjectDetailDto>> CreateProjectAsync(
        Guid creatorDeveloperId,
        string creatorEmail,
        string? creatorDisplayName,
        CreateProjectRequestDto request,
        CancellationToken cancellationToken = default)
    {
        // Repository access is granted by name, so a second project with the same name would expose the first one's data.
        if (await projectRepository.GetByRepositoryNameAsync(request.RepositoryName, cancellationToken) is not null)
        {
            return ServiceResult<ProjectDetailDto>.Conflict(
                ApiErrorCodes.ProjectRepositoryTaken,
                "This repository is already linked to another project. Ask its owner for an invite code.");
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var project = new ProjectEntity
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            RepositoryName = request.RepositoryName.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            InviteCode = GenerateInviteCode(),
            CreatedByDeveloperId = creatorDeveloperId,
            CreatedAtUtc = utcNow
        };

        var ownerMember = new ProjectMemberEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = project.Id,
            DeveloperId = creatorDeveloperId,
            Email = creatorEmail.Trim().ToLowerInvariant(),
            DisplayName = string.IsNullOrWhiteSpace(creatorDisplayName) ? null : creatorDisplayName.Trim(),
            Role = "Owner",
            Status = "Active",
            JoinedAtUtc = utcNow
        };

        await projectRepository.CreateProjectAsync(project, ownerMember, cancellationToken);
        return ServiceResult<ProjectDetailDto>.Ok(ToDetailDto(project, "Owner", [ownerMember]));
    }

    public async Task<List<ProjectSummaryDto>> GetMyProjectsAsync(
        Guid developerId,
        string email,
        string? displayName,
        CancellationToken cancellationToken = default)
    {
        var items = await projectRepository.GetProjectsForDeveloperAsync(developerId, email, cancellationToken);
        return items
            .Select(x => new ProjectSummaryDto(
                x.Project.Id,
                x.Project.Name,
                x.Project.RepositoryName,
                x.Project.Description,
                x.Project.InviteCode,
                x.Membership?.Role ?? "Member",
                x.MemberCount,
                x.Project.CreatedAtUtc))
            .ToList();
    }

    public async Task<ServiceResult<ProjectDetailDto>> GetProjectDetailAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default)
    {
        var project = await projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
            return ServiceResult<ProjectDetailDto>.NotFound(ApiErrorCodes.ProjectNotFound, "Project not found.");

        var members = await projectRepository.GetMembersAsync(projectId, cancellationToken);
        var currentMembership = members.FindActiveMember(requesterDeveloperId, requesterEmail);

        if (currentMembership is null && !isGlobalAdmin)
        {
            return ServiceResult<ProjectDetailDto>.Forbidden(
                ApiErrorCodes.ProjectAccessDenied,
                "You are not a member of this project.");
        }

        return ServiceResult<ProjectDetailDto>.Ok(ToDetailDto(project, currentMembership?.Role ?? "Admin", members));
    }

    public async Task<ServiceResult<ProjectMemberDto>> AddMemberAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        AddProjectMemberRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var project = await projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
            return ServiceResult<ProjectMemberDto>.NotFound(ApiErrorCodes.ProjectNotFound, "Project not found.");

        var members = await projectRepository.GetMembersAsync(project.Id, cancellationToken);
        var requesterMember = members.FindActiveMember(requesterDeveloperId, requesterEmail);

        var canManage = isGlobalAdmin
                        || (requesterMember is not null
                            && requesterMember.Role is "Owner" or "Maintainer");

        if (!canManage)
        {
            return ServiceResult<ProjectMemberDto>.Forbidden(
                ApiErrorCodes.ProjectAccessDenied,
                "Only project Owners, Maintainers, or Admins can add members.");
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var existingDeveloper = await developerRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        var normalizedRole = NormalizeRole(request.Role);
        var isOwnerOrAdmin = isGlobalAdmin || requesterMember?.Role == "Owner";
        var existingTarget = members.FirstOrDefault(m =>
            string.Equals(m.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase));

        if (normalizedRole == "Owner" && !isOwnerOrAdmin)
        {
            return ServiceResult<ProjectMemberDto>.Forbidden(
                ApiErrorCodes.ProjectAccessDenied,
                "Only project Owners or Admins can assign the Owner role.");
        }

        if (existingTarget?.Role == "Owner")
        {
            if (!isOwnerOrAdmin)
            {
                return ServiceResult<ProjectMemberDto>.Forbidden(
                    ApiErrorCodes.ProjectAccessDenied,
                    "Only project Owners or Admins can modify an Owner.");
            }

            if (normalizedRole != "Owner" && !HasOtherOwner(members, existingTarget))
            {
                return ServiceResult<ProjectMemberDto>.Conflict(
                    ApiErrorCodes.ProjectOwnerCannotBeRemoved,
                    "Cannot demote the last Owner of the project.");
            }
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var memberEntity = new ProjectMemberEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = project.Id,
            DeveloperId = existingDeveloper?.Id,
            Email = normalizedEmail,
            DisplayName = !string.IsNullOrWhiteSpace(request.DisplayName)
                ? request.DisplayName.Trim()
                : existingDeveloper?.DisplayName,
            Role = normalizedRole,
            // Emails are not verified at sign-up, so only the invite code proves this is the invited person.
            Status = existingTarget?.Status ?? "Invited",
            JoinedAtUtc = utcNow
        };

        var saved = await projectRepository.UpsertMemberAsync(memberEntity, cancellationToken);
        var dto = ToMemberDto(saved);
        await notificationPublisher.PublishMemberJoinedAsync(
            new ProjectMemberEventDto(project.Id, project.Name, project.RepositoryName, dto),
            cancellationToken);
        return ServiceResult<ProjectMemberDto>.Ok(dto);
    }

    public async Task<ServiceResult> RemoveMemberAsync(
        Guid projectId,
        Guid memberId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default)
    {
        var project = await projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
            return ServiceResult.NotFound(ApiErrorCodes.ProjectNotFound, "Project not found.");

        var members = await projectRepository.GetMembersAsync(projectId, cancellationToken);
        var requesterMember = members.FindActiveMember(requesterDeveloperId, requesterEmail);
        var targetMember = members.FirstOrDefault(m => m.Id == memberId);
        if (targetMember is null)
            return ServiceResult.NotFound(ApiErrorCodes.ProjectMemberNotFound, "Project member not found.");

        var canManage = isGlobalAdmin
                        || (requesterMember is not null
                            && requesterMember.Role is "Owner" or "Maintainer");

        // Everyone may leave.
        var isLeaving = targetMember.Id == requesterMember?.Id;
        if (!canManage && !isLeaving)
        {
            return ServiceResult.Forbidden(
                ApiErrorCodes.ProjectAccessDenied,
                "Only project Owners, Maintainers, or Admins can remove members.");
        }

        if (targetMember.Role == "Owner" && !isGlobalAdmin && requesterMember?.Role != "Owner")
        {
            return ServiceResult.Forbidden(
                ApiErrorCodes.ProjectAccessDenied,
                "Only project Owners or Admins can remove an Owner.");
        }

        if (targetMember.Role == "Owner" && !HasOtherOwner(members, targetMember))
        {
            return ServiceResult.Conflict(
                ApiErrorCodes.ProjectOwnerCannotBeRemoved,
                "Cannot remove the last Owner of the project.");
        }

        await projectRepository.RemoveMemberAsync(projectId, memberId, cancellationToken);
        await activeWorkStore.RemoveDeveloperAsync(project.RepositoryName, targetMember.Email, cancellationToken);
        // A person who was only invited never had access, so nobody needs to hear about it.
        if (string.Equals(targetMember.Status, "Active", StringComparison.OrdinalIgnoreCase))
        {
            await notificationPublisher.PublishMemberLeftAsync(
                new ProjectMemberLeftDto(project.Id, project.Name, project.RepositoryName, ToMemberDto(targetMember), isLeaving ? null : requesterEmail),
                members.Where(m => m.Id != memberId).ToList().GetActiveDeveloperIds(),
                cancellationToken);
        }
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> DeleteProjectAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default)
    {
        var project = await projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
            return ServiceResult.NotFound(ApiErrorCodes.ProjectNotFound, "Project not found.");

        var members = await projectRepository.GetMembersAsync(projectId, cancellationToken);
        if (!isGlobalAdmin && members.FindActiveMember(requesterDeveloperId, requesterEmail)?.Role != "Owner")
        {
            return ServiceResult.Forbidden(
                ApiErrorCodes.ProjectAccessDenied,
                "Only project Owners or Admins can delete a project.");
        }

        // Deleting frees the repository name, so nothing stored under that name may survive for its next owner.
        await projectRepository.DeleteProjectAsync(project, cancellationToken);
        await activeWorkStore.RemoveRepositoryAsync(project.RepositoryName, cancellationToken);
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult<string>> RegenerateInviteCodeAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default)
    {
        var project = await projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
            return ServiceResult<string>.NotFound(ApiErrorCodes.ProjectNotFound, "Project not found.");

        var members = await projectRepository.GetMembersAsync(projectId, cancellationToken);
        var requesterMember = members.FindActiveMember(requesterDeveloperId, requesterEmail);

        if (!isGlobalAdmin && requesterMember?.Role != "Owner")
        {
            return ServiceResult<string>.Forbidden(
                ApiErrorCodes.ProjectAccessDenied,
                "Only project Owners or Admins can regenerate invite codes.");
        }

        var newCode = GenerateInviteCode();
        await projectRepository.UpdateInviteCodeAsync(projectId, newCode, cancellationToken);
        return ServiceResult<string>.Ok(newCode);
    }

    public async Task<ServiceResult<ProjectDetailDto>> JoinByInviteCodeAsync(
        Guid developerId,
        string email,
        string? displayName,
        string inviteCode,
        CancellationToken cancellationToken = default)
    {
        var project = await projectRepository.GetByInviteCodeAsync(inviteCode, cancellationToken);
        if (project is null)
        {
            return ServiceResult<ProjectDetailDto>.NotFound(
                ApiErrorCodes.ProjectInvalidInviteCode,
                "Invalid invite code.");
        }

        var members = await projectRepository.GetMembersAsync(project.Id, cancellationToken);
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var existing = members.FirstOrDefault(m =>
            m.DeveloperId == developerId
            || string.Equals(m.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase));

        var joinedOrActivated = false;

        if (existing is null)
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            var newMember = new ProjectMemberEntity
            {
                Id = Guid.NewGuid(),
                ProjectId = project.Id,
                DeveloperId = developerId,
                Email = normalizedEmail,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim(),
                Role = "Member",
                Status = "Active",
                JoinedAtUtc = utcNow
            };
            await projectRepository.UpsertMemberAsync(newMember, cancellationToken);
            members = await projectRepository.GetMembersAsync(project.Id, cancellationToken);
            existing = newMember;
            joinedOrActivated = true;
        }
        else if (existing.Status == "Invited" || existing.DeveloperId is null)
        {
            var activated = new ProjectMemberEntity
            {
                Id = existing.Id,
                ProjectId = project.Id,
                DeveloperId = developerId,
                Email = existing.Email,
                DisplayName = string.IsNullOrWhiteSpace(existing.DisplayName)
                    ? (string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim())
                    : existing.DisplayName,
                Role = existing.Role,
                Status = "Active",
                JoinedAtUtc = existing.JoinedAtUtc
            };
            existing = await projectRepository.UpsertMemberAsync(activated, cancellationToken);
            members = await projectRepository.GetMembersAsync(project.Id, cancellationToken);
            joinedOrActivated = true;
        }

        if (joinedOrActivated)
        {
            await notificationPublisher.PublishMemberJoinedAsync(
                new ProjectMemberEventDto(project.Id, project.Name, project.RepositoryName, ToMemberDto(existing)),
                cancellationToken);
        }

        return ServiceResult<ProjectDetailDto>.Ok(ToDetailDto(project, existing.Role, members));
    }

    public async Task<ServiceResult<AzureDevOpsConfigSummaryDto>> UpdateAzureDevOpsConfigAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        AzureDevOpsConfigRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var project = await projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
            return ServiceResult<AzureDevOpsConfigSummaryDto>.NotFound(ApiErrorCodes.ProjectNotFound, "Project not found.");

        var members = await projectRepository.GetMembersAsync(projectId, cancellationToken);
        var requesterMember = members.FindActiveMember(requesterDeveloperId, requesterEmail);
        var canManage = isGlobalAdmin
                        || (requesterMember is not null && requesterMember.Role is "Owner" or "Maintainer");

        if (!canManage)
        {
            return ServiceResult<AzureDevOpsConfigSummaryDto>.Forbidden(
                ApiErrorCodes.ProjectAccessDenied,
                "Only project Owners, Maintainers, or Admins can configure Azure DevOps.");
        }

        var protectedPat = string.IsNullOrWhiteSpace(request.PersonalAccessToken)
            ? null
            : TotpHelper.ProtectSecret(request.PersonalAccessToken.Trim(), _options.GetSecretEncryptionKey());

        var updated = await projectRepository.UpdateAzureDevOpsConfigAsync(
            project.Id,
            request.OrganizationUrl.Trim().TrimEnd('/'),
            request.ProjectName.Trim(),
            request.RepositoryName.Trim(),
            protectedPat,
            lastSyncedAtUtc: null,
            cancellationToken) ?? project;

        return ServiceResult<AzureDevOpsConfigSummaryDto>.Ok(BuildAzureDevOpsSummary(updated));
    }

    public async Task EnsureDefaultProjectForAdminAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.SeedDefaultAdmin)
            return;

        var admin = await developerRepository.GetByEmailAsync(_options.DefaultAdminEmail, cancellationToken);
        if (admin is null)
            return;

        var existingProjects = await projectRepository.GetProjectsForDeveloperAsync(
            admin.Id,
            admin.Email,
            cancellationToken);

        if (existingProjects.Count > 0
            || await projectRepository.GetByRepositoryNameAsync("MyScrumMasterApi", cancellationToken) is not null)
            return;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var project = new ProjectEntity
        {
            Id = DefaultProjectId,
            Name = "MyScrumMaster",
            RepositoryName = "MyScrumMasterApi",
            Description = "AI Team Project Hub primary development project",
            InviteCode = GenerateInviteCode(),
            CreatedByDeveloperId = admin.Id,
            CreatedAtUtc = utcNow
        };

        var ownerMember = new ProjectMemberEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = project.Id,
            DeveloperId = admin.Id,
            Email = admin.Email,
            DisplayName = admin.DisplayName,
            Role = "Owner",
            Status = "Active",
            JoinedAtUtc = utcNow
        };

        await projectRepository.CreateProjectAsync(project, ownerMember, cancellationToken);
    }

    private static string NormalizeRole(string role)
    {
        if (string.Equals(role, "Owner", StringComparison.OrdinalIgnoreCase)) return "Owner";
        if (string.Equals(role, "Maintainer", StringComparison.OrdinalIgnoreCase)) return "Maintainer";
        return "Member";
    }

    private static string GenerateInviteCode()
    {
        Span<char> chars = stackalloc char[8];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = InviteAlphabet[RandomNumberGenerator.GetInt32(InviteAlphabet.Length)];

        return $"MSM-{new string(chars[..4])}-{new string(chars[4..])}";
    }

    private static ProjectDetailDto ToDetailDto(
        ProjectEntity project,
        string currentUserRole,
        List<ProjectMemberEntity> members)
        => new(
            project.Id,
            project.Name,
            project.RepositoryName,
            project.Description,
            project.InviteCode,
            currentUserRole,
            project.CreatedAtUtc,
            members.Select(ToMemberDto).ToList(),
            BuildAzureDevOpsSummary(project));

    private static AzureDevOpsConfigSummaryDto BuildAzureDevOpsSummary(ProjectEntity project)
    {
        var configured = !string.IsNullOrWhiteSpace(project.AzureDevOpsOrgUrl)
                         && !string.IsNullOrWhiteSpace(project.AzureDevOpsProject)
                         && !string.IsNullOrWhiteSpace(project.AzureDevOpsRepository);
        return new AzureDevOpsConfigSummaryDto(
            configured,
            project.AzureDevOpsOrgUrl,
            project.AzureDevOpsProject,
            project.AzureDevOpsRepository,
            !string.IsNullOrWhiteSpace(project.AzureDevOpsPat),
            project.LastDevOpsSyncAtUtc);
    }

    /// <summary>An invited Owner does not count: they may never join, and the project would have nobody to manage it.</summary>
    private static bool HasOtherOwner(IEnumerable<ProjectMemberEntity> members, ProjectMemberEntity member)
        => members.Any(m => m.Id != member.Id && m.Role == "Owner" && string.Equals(m.Status, "Active", StringComparison.OrdinalIgnoreCase));

    private static ProjectMemberDto ToMemberDto(ProjectMemberEntity m)
        => new(m.Id, m.DeveloperId, m.Email, m.DisplayName, m.Role, m.Status, m.JoinedAtUtc);
}
