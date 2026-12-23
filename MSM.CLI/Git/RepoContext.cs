using MSM.COMMON.Dtos;

namespace MSM.CLI.Git;

public sealed record RepoContext(string RepoRoot, string RepositoryName, string Branch, List<ActiveFileDto> ModifiedFiles);
