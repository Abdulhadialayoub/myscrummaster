namespace MSM.COMMON.Results;

public sealed record ServiceError(string ErrorCode, int StatusCode, string Message);

public sealed record ServiceResult(bool IsSuccess, ServiceError? Error)
{
    public static ServiceResult Ok() => new(true, null);

    public static ServiceResult Fail(string errorCode, int statusCode, string message)
        => new(false, new ServiceError(errorCode, statusCode, message));

    public static ServiceResult Unauthorized(string errorCode, string message)
        => Fail(errorCode, 401, message);

    public static ServiceResult Forbidden(string errorCode, string message)
        => Fail(errorCode, 403, message);

    public static ServiceResult NotFound(string errorCode, string message)
        => Fail(errorCode, 404, message);

    public static ServiceResult Conflict(string errorCode, string message)
        => Fail(errorCode, 409, message);

    public static ServiceResult BadRequest(string errorCode, string message)
        => Fail(errorCode, 400, message);
}

public sealed record ServiceResult<T>(bool IsSuccess, T? Value, ServiceError? Error)
{
    public static ServiceResult<T> Ok(T value) => new(true, value, null);

    public static ServiceResult<T> Fail(string errorCode, int statusCode, string message)
        => new(false, default, new ServiceError(errorCode, statusCode, message));

    public static ServiceResult<T> Unauthorized(string errorCode, string message)
        => Fail(errorCode, 401, message);

    public static ServiceResult<T> Forbidden(string errorCode, string message)
        => Fail(errorCode, 403, message);

    public static ServiceResult<T> NotFound(string errorCode, string message)
        => Fail(errorCode, 404, message);

    public static ServiceResult<T> Conflict(string errorCode, string message)
        => Fail(errorCode, 409, message);

    public static ServiceResult<T> BadRequest(string errorCode, string message)
        => Fail(errorCode, 400, message);
}
