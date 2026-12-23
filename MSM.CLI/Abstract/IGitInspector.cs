using MSM.CLI.Git;

namespace MSM.CLI.Abstract;

public interface IGitInspector
{
    Task<RepoContext> InspectAsync(string repoPath, CancellationToken cancellationToken = default);
    Task<RepoContext> InspectIdentityAsync(string repoPath, CancellationToken cancellationToken = default);
}
