namespace SimpleAudio.Core.Models;

public enum AudioErrorCode
{
    None = 0,
    DeviceNotFound = 1,
    DeviceDisconnected = 2,
    DeviceInUse = 3,
    InvalidFormat = 4,
    ProfileNotFound = 5,
    ProfileCorrupted = 6,
    InvalidOperation = 7,
    EngineFault = 8,
}

public readonly record struct AudioError(AudioErrorCode Code, string MessageKey, string? Details = null);

public readonly record struct OperationResult
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public AudioError? Error { get; }

    private OperationResult(bool isSuccess, AudioError? error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public static OperationResult Success() => new(true, null);

    public static OperationResult Failure(AudioErrorCode code, string messageKey, string? details = null)
    {
        if (code == AudioErrorCode.None)
        {
            throw new ArgumentException("A failure result must specify a non-None error code.", nameof(code));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(messageKey);
        return new(false, new AudioError(code, messageKey, details));
    }

    public static OperationResult<T> Success<T>(T value) => new(true, value, null);

    public static OperationResult<T> Failure<T>(AudioErrorCode code, string messageKey, string? details = null)
    {
        if (code == AudioErrorCode.None)
        {
            throw new ArgumentException("A failure result must specify a non-None error code.", nameof(code));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(messageKey);
        return new(false, default, new AudioError(code, messageKey, details));
    }
}

public readonly record struct OperationResult<T>
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public T? Value { get; }
    public AudioError? Error { get; }

    internal OperationResult(bool isSuccess, T? value, AudioError? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }
}
