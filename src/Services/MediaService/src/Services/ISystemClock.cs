namespace MediaService.Api.Services;

/// <summary>Clock abstraction so upload keys are deterministic in tests.</summary>
public interface ISystemClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : ISystemClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
