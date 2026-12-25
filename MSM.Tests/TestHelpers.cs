using MSM.BL.Abstract;
using MSM.CLI.Abstract;
using MSM.CLI.Git;
using MSM.COMMON.Dtos;
using MSM.COMMON.Results;

namespace MSM.Tests;

internal static class TestSecrets
{
    private static readonly string RunId = Guid.NewGuid().ToString("N");

    // Generated per run: password-like literals in the repository trigger secret scanners.
    public static string Get(string label) => $"Aa1!-{label}-{RunId}";
}

internal sealed class FakeTimeProvider(DateTimeOffset initialUtc) : TimeProvider
{
    private DateTimeOffset _utcNow = initialUtc;

    public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);

    public override DateTimeOffset GetUtcNow() => _utcNow;
}

internal sealed class FakeGitInspector(RepoContext context) : IGitInspector
{
    public Task<RepoContext> InspectAsync(string repoPath, CancellationToken cancellationToken = default)
        => Task.FromResult(context);

    public Task<RepoContext> InspectIdentityAsync(string repoPath, CancellationToken cancellationToken = default)
        => Task.FromResult(context with { ModifiedFiles = [] });
}

internal sealed class FakeMsmApiClient : IMsmApiClient
{
    public OverlapCheckRequestDto? LastOverlapRequest { get; private set; }

    public OverlapCheckResponseDto OverlapResponse { get; set; } = new(
        false,
        MSM.COMMON.Enums.OverlapStatus.Clear,
        [],
        "Clear");

    public Task<UserProfileDto> GetMeAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(new UserProfileDto(
            Guid.NewGuid(),
            "mehmet@company.com",
            "Mehmet",
            "Developer",
            "pat"));

    public Task<List<PatSummaryDto>> GetTokensAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(new List<PatSummaryDto>());

    public Task RevokeTokenAsync(Guid tokenId, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public ConnectDeviceRequestDto? LastConnect { get; private set; }

    public Exception? ConnectError { get; init; }

    public Task<CreatedPatResponseDto> ConnectDeviceAsync(ConnectDeviceRequestDto request, CancellationToken cancellationToken = default)
    {
        LastConnect = request;
        if (ConnectError is not null)
            throw ConnectError;
        return Task.FromResult(new CreatedPatResponseDto(
            Guid.NewGuid(), "Tray", "msm_pat_test", TestSecrets.Get("pat"), DateTime.UnixEpoch, DateTime.UnixEpoch.AddDays(90)));
    }

    public Task<List<ProjectSummaryDto>> GetProjectsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(Projects);

    public List<ProjectSummaryDto> Projects { get; } = [];

    public Task<ProjectDetailDto> CreateProjectAsync(CreateProjectRequestDto request, CancellationToken cancellationToken = default)
    {
        var project = new ProjectSummaryDto(Guid.NewGuid(), request.Name, request.RepositoryName, request.Description, "INVITE", "Owner", 1, DateTime.UnixEpoch);
        Projects.Add(project);
        return Task.FromResult(new ProjectDetailDto(
            project.Id, project.Name, project.RepositoryName, project.Description, project.InviteCode, "Owner", project.CreatedAtUtc, []));
    }

    public List<ProjectDiagramDto> Diagrams { get; } = [];

    public Task<List<ProjectDiagramDto>> GetDiagramsAsync(Guid projectId, CancellationToken cancellationToken = default)
        => Task.FromResult(Diagrams);

    public Task<ProjectDiagramDto> SaveDiagramAsync(Guid projectId, SaveDiagramRequestDto request, CancellationToken cancellationToken = default)
    {
        var diagram = new ProjectDiagramDto(Guid.NewGuid(), projectId, request.Title, request.Kind, request.Source, DateTime.UnixEpoch, null);
        Diagrams.Add(diagram);
        return Task.FromResult(diagram);
    }

    public Task<ProjectDetailDto> GetProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public List<ProjectMessageDto> Messages { get; } = [];

    public Task<List<ProjectMessageDto>> GetMessagesAsync(Guid projectId, Guid? planItemId, CancellationToken cancellationToken = default)
        => Task.FromResult(Messages.FindAll(m => m.ProjectId == projectId && m.PlanItemId == planItemId));

    public Task<ProjectMessageDto> PostMessageAsync(Guid projectId, PostMessageRequestDto request, CancellationToken cancellationToken = default)
    {
        var message = new ProjectMessageDto(
            Guid.NewGuid(), projectId, "Shop", request.PlanItemId, null, "me@company.com", "Me", request.Text, DateTime.UnixEpoch, []);
        Messages.Add(message);
        return Task.FromResult(message);
    }

    public (Guid ProjectId, CreatePlanItemRequestDto Request)? LastCreatedItem { get; private set; }

    public Task<PlanItemDto> CreatePlanItemAsync(Guid projectId, CreatePlanItemRequestDto request, CancellationToken cancellationToken = default)
    {
        LastCreatedItem = (projectId, request);
        return Task.FromResult(new PlanItemDto(
            Guid.NewGuid(), projectId, "shop", request.Title, request.Description, request.AcceptanceCriteria,
            MSM.COMMON.Enums.PlanItemStatus.Todo, request.Priority, request.AssigneeEmail, null, null, null,
            request.TargetFiles ?? [], DateTime.UnixEpoch, DateTime.UnixEpoch, request.Milestone, request.Section));
    }

    public Task<DeveloperActivitySummaryDto> SendHeartbeatAsync(DeveloperHeartbeatDto heartbeat, CancellationToken cancellationToken = default)
        => Task.FromResult(new DeveloperActivitySummaryDto(
            heartbeat.DeveloperEmail,
            heartbeat.DeveloperName,
            heartbeat.RepositoryName,
            heartbeat.ActiveBranch,
            MSM.COMMON.Enums.ActivityStatus.Active,
            heartbeat.ModifiedFiles,
            null,
            [],
            heartbeat.TimestampUtc));

    public Task<OverlapCheckResponseDto> CheckOverlapAsync(OverlapCheckRequestDto request, CancellationToken cancellationToken = default)
    {
        LastOverlapRequest = request;
        return Task.FromResult(OverlapResponse);
    }

    public TaskClaimRequestDto? LastClaim { get; private set; }
    public List<PlanItemDto> Plan { get; set; } = [];

    public Task<TaskClaimResponseDto> ClaimTaskAsync(TaskClaimRequestDto request, CancellationToken cancellationToken = default)
    {
        LastClaim = request;
        return Task.FromResult(new TaskClaimResponseDto(
            Guid.NewGuid(),
            request.DeveloperEmail,
            request.DeveloperName,
            request.RepositoryName,
            request.ActiveBranch,
            request.Summary,
            request.PlannedFiles,
            DateTime.UtcNow,
            DateTime.UtcNow.AddHours(8)));
    }

    public Task<TeamActivityResponseDto> GetTeamActivityAsync(string? repository, string? branch, CancellationToken cancellationToken = default)
        => Task.FromResult(new TeamActivityResponseDto(repository, DateTime.UtcNow, []));

    public Task<ContextResponseDto> GetContextAsync(ContextRequestDto request, CancellationToken cancellationToken = default)
        => Task.FromResult(new ContextResponseDto(request.RepositoryName, request.Query, [], []));

    public Task<List<PlanItemDto>> GetProjectPlanAsync(string repository, CancellationToken cancellationToken = default)
        => Task.FromResult(Plan);

    public string? LastSyncedMarkdown { get; private set; }

    public Task<List<PlanItemDto>> SyncProjectPlanAsync(string repository, string markdown, CancellationToken cancellationToken = default)
    {
        LastSyncedMarkdown = markdown;
        return Task.FromResult(new List<PlanItemDto>());
    }

    public UpdatePlanItemRequestDto? LastUpdate { get; private set; }

    public Task<PlanItemDto> UpdatePlanItemAsync(Guid itemId, UpdatePlanItemRequestDto request, CancellationToken cancellationToken = default)
    {
        LastUpdate = request;
        return Task.FromResult(new PlanItemDto(
            itemId,
            Guid.Empty,
            "MyScrumMasterApi",
            "Test",
            null,
            null,
            request.Status ?? MSM.COMMON.Enums.PlanItemStatus.InProgress,
            "Medium",
            null,
            null,
            request.LinkedBranch,
            request.LinkedPrUrl,
            [],
            DateTime.UtcNow,
            DateTime.UtcNow));
    }
}

internal sealed class FakeEmailSender(bool simulateSmtpConfigured = false) : IEmailSender
{
    public List<(string Email, string Code, DateTime ExpiresAtUtc)> SentCodes { get; } = [];

    public Task<ServiceResult<bool>> SendPasswordResetCodeAsync(
        string toEmail,
        string? displayName,
        string code,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        SentCodes.Add((toEmail, code, expiresAtUtc));
        return Task.FromResult(ServiceResult<bool>.Ok(simulateSmtpConfigured));
    }
}
