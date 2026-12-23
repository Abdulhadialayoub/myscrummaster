using MSM.COMMON.Dtos;

namespace MSM.CLI.Abstract;

public interface IMsmApiClient
{
    Task<UserProfileDto> GetMeAsync(CancellationToken cancellationToken = default);
    Task<List<PatSummaryDto>> GetTokensAsync(CancellationToken cancellationToken = default);
    Task RevokeTokenAsync(Guid tokenId, CancellationToken cancellationToken = default);
    Task<CreatedPatResponseDto> ConnectDeviceAsync(ConnectDeviceRequestDto request, CancellationToken cancellationToken = default);
    Task<List<ProjectSummaryDto>> GetProjectsAsync(CancellationToken cancellationToken = default);
    Task<ProjectDetailDto> CreateProjectAsync(CreateProjectRequestDto request, CancellationToken cancellationToken = default);
    Task<DeveloperActivitySummaryDto> SendHeartbeatAsync(DeveloperHeartbeatDto heartbeat, CancellationToken cancellationToken = default);
    Task<OverlapCheckResponseDto> CheckOverlapAsync(OverlapCheckRequestDto request, CancellationToken cancellationToken = default);
    Task<TaskClaimResponseDto> ClaimTaskAsync(TaskClaimRequestDto request, CancellationToken cancellationToken = default);
    Task<TeamActivityResponseDto> GetTeamActivityAsync(string? repository, string? branch, CancellationToken cancellationToken = default);
    Task<ContextResponseDto> GetContextAsync(ContextRequestDto request, CancellationToken cancellationToken = default);
    Task<List<PlanItemDto>> GetProjectPlanAsync(string repository, CancellationToken cancellationToken = default);
    Task<List<PlanItemDto>> SyncProjectPlanAsync(string repository, string markdown, CancellationToken cancellationToken = default);
    Task<PlanItemDto> CreatePlanItemAsync(Guid projectId, CreatePlanItemRequestDto request, CancellationToken cancellationToken = default);
    Task<PlanItemDto> UpdatePlanItemAsync(Guid itemId, UpdatePlanItemRequestDto request, CancellationToken cancellationToken = default);
}
