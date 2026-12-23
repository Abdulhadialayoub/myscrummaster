using MSM.COMMON.Dtos;

namespace MSM.BL.Abstract;

public interface IContextService
{
    Task<ContextResponseDto> GetContextAsync(
        ContextRequestDto request,
        CancellationToken cancellationToken = default);
}
