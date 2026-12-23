using MSM.COMMON.Dtos;

namespace MSM.BL.Abstract;

public interface IOverlapEngine
{
    Task<OverlapCheckResponseDto> CheckOverlapAsync(
        OverlapCheckRequestDto request,
        CancellationToken cancellationToken = default);
}
