using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MSM.CLI.Config;
using MSM.CLI.Abstract;
using MSM.COMMON.Dtos;
using MSM.COMMON.Errors;

namespace MSM.CLI.Concrete;

public class MsmApiClient : IMsmApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient;

    public MsmApiClient(HttpClient httpClient, CliConfig config)
    {
        _httpClient = httpClient;
        var baseUrl = string.IsNullOrWhiteSpace(config.ServerUrl)
            ? "http://localhost:5126"
            : config.ServerUrl.TrimEnd('/');
        _httpClient.BaseAddress = new Uri($"{baseUrl}/");

        _httpClient.DefaultRequestHeaders.Authorization = null;
        _httpClient.DefaultRequestHeaders.Remove("X-MSM-Api-Key");

        if (!string.IsNullOrWhiteSpace(config.PersonalAccessToken))
        {
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", config.PersonalAccessToken.Trim());
        }
        else if (!string.IsNullOrWhiteSpace(config.ApiKey))
        {
            _httpClient.DefaultRequestHeaders.Add("X-MSM-Api-Key", config.ApiKey.Trim());
        }
    }

    public async Task<UserProfileDto> GetMeAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync("api/auth/me", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        return await response.Content.ReadFromJsonAsync<UserProfileDto>(JsonOptions, cancellationToken)
               ?? throw new InvalidOperationException("Empty response from /api/auth/me.");
    }

    public Task<List<PatSummaryDto>> GetTokensAsync(CancellationToken cancellationToken = default)
        => GetListAsync<PatSummaryDto>("api/auth/tokens", cancellationToken);

    public async Task RevokeTokenAsync(Guid tokenId, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.DeleteAsync($"api/auth/tokens/{tokenId}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public Task<CreatedPatResponseDto> ConnectDeviceAsync(ConnectDeviceRequestDto request, CancellationToken cancellationToken = default)
        => PostAsync<ConnectDeviceRequestDto, CreatedPatResponseDto>("api/auth/device/token", request, cancellationToken);

    public Task<List<ProjectSummaryDto>> GetProjectsAsync(CancellationToken cancellationToken = default)
        => GetListAsync<ProjectSummaryDto>("api/projects", cancellationToken);

    public async Task<ProjectDetailDto> GetProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync($"api/projects/{projectId}", cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<ProjectDetailDto>(JsonOptions, cancellationToken)
               ?? throw new InvalidOperationException($"Empty response for project {projectId}.");
    }

    public Task<ProjectDetailDto> CreateProjectAsync(CreateProjectRequestDto request, CancellationToken cancellationToken = default)
        => PostAsync<CreateProjectRequestDto, ProjectDetailDto>("api/projects", request, cancellationToken);

    public Task<List<ProjectDiagramDto>> GetDiagramsAsync(Guid projectId, CancellationToken cancellationToken = default)
        => GetListAsync<ProjectDiagramDto>($"api/projects/{projectId}/diagrams", cancellationToken);

    public Task<ProjectDiagramDto> SaveDiagramAsync(Guid projectId, SaveDiagramRequestDto request, CancellationToken cancellationToken = default)
        => PostAsync<SaveDiagramRequestDto, ProjectDiagramDto>($"api/projects/{projectId}/diagrams", request, cancellationToken);

    public Task<List<ProjectMessageDto>> GetMessagesAsync(Guid projectId, Guid? planItemId, CancellationToken cancellationToken = default)
        => GetListAsync<ProjectMessageDto>($"api/projects/{projectId}/messages{(planItemId is null ? "" : $"?planItemId={planItemId}")}", cancellationToken);

    public Task<ProjectMessageDto> PostMessageAsync(Guid projectId, PostMessageRequestDto request, CancellationToken cancellationToken = default)
        => PostAsync<PostMessageRequestDto, ProjectMessageDto>($"api/projects/{projectId}/messages", request, cancellationToken);

    public Task<DeveloperActivitySummaryDto> SendHeartbeatAsync(DeveloperHeartbeatDto heartbeat, CancellationToken cancellationToken = default)
        => PostAsync<DeveloperHeartbeatDto, DeveloperActivitySummaryDto>("api/team/heartbeat", heartbeat, cancellationToken);

    public Task<OverlapCheckResponseDto> CheckOverlapAsync(OverlapCheckRequestDto request, CancellationToken cancellationToken = default)
        => PostAsync<OverlapCheckRequestDto, OverlapCheckResponseDto>("api/team/overlap/check", request, cancellationToken);

    public Task<TaskClaimResponseDto> ClaimTaskAsync(TaskClaimRequestDto request, CancellationToken cancellationToken = default)
        => PostAsync<TaskClaimRequestDto, TaskClaimResponseDto>("api/team/tasks/claim", request, cancellationToken);

    public async Task<TeamActivityResponseDto> GetTeamActivityAsync(string? repository, string? branch, CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(repository))
            query.Add($"repository={Uri.EscapeDataString(repository)}");
        if (!string.IsNullOrWhiteSpace(branch))
            query.Add($"branch={Uri.EscapeDataString(branch)}");

        var uri = query.Count > 0 ? $"api/team/activity?{string.Join('&', query)}" : "api/team/activity";
        using var response = await _httpClient.GetAsync(uri, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        return await response.Content.ReadFromJsonAsync<TeamActivityResponseDto>(JsonOptions, cancellationToken)
               ?? throw new InvalidOperationException("Empty response from /api/team/activity.");
    }

    public Task<ContextResponseDto> GetContextAsync(ContextRequestDto request, CancellationToken cancellationToken = default)
        => PostAsync<ContextRequestDto, ContextResponseDto>("api/team/context", request, cancellationToken);

    public Task<List<PlanItemDto>> GetProjectPlanAsync(string repository, CancellationToken cancellationToken = default)
        => GetListAsync<PlanItemDto>($"api/team/plan?repository={Uri.EscapeDataString(repository)}", cancellationToken);

    public Task<List<PlanItemDto>> SyncProjectPlanAsync(string repository, string markdown, CancellationToken cancellationToken = default)
        => PostAsync<ImportMarkdownPlanRequestDto, List<PlanItemDto>>(
            $"api/team/plan/sync?repository={Uri.EscapeDataString(repository)}",
            new ImportMarkdownPlanRequestDto(markdown),
            cancellationToken);

    public Task<PlanItemDto> CreatePlanItemAsync(Guid projectId, CreatePlanItemRequestDto request, CancellationToken cancellationToken = default)
        => PostAsync<CreatePlanItemRequestDto, PlanItemDto>($"api/projects/{projectId}/plan", request, cancellationToken);

    public async Task<PlanItemDto> UpdatePlanItemAsync(
        Guid itemId,
        UpdatePlanItemRequestDto request,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PatchAsJsonAsync($"api/team/plan/{itemId}", request, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<PlanItemDto>(JsonOptions, cancellationToken)
               ?? throw new InvalidOperationException($"Empty response from /api/team/plan/{itemId}.");
    }

    private async Task<List<T>> GetListAsync<T>(string uri, CancellationToken cancellationToken)
    {
        using var response = await _httpClient.GetAsync(uri, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<T>>(JsonOptions, cancellationToken) ?? [];
    }

    private async Task<TResponse> PostAsync<TRequest, TResponse>(
        string uri,
        TRequest payload,
        CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PostAsJsonAsync(uri, payload, JsonOptions, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        return await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken)
               ?? throw new InvalidOperationException($"Empty response from /{uri}.");
    }

    /// <summary>The server refused the token because an Admin disabled the account. The message of the exception holds the answer.</summary>
    public static bool IsAccountDisabled(HttpRequestException ex)
        => ex.Message.Contains(ApiErrorCodes.AuthAccountDisabled, StringComparison.Ordinal);

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new HttpRequestException(
            $"MSM API returned {(int)response.StatusCode} ({response.ReasonPhrase}): {body}",
            null,
            response.StatusCode);
    }
}
