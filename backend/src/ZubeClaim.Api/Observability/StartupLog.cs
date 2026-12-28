namespace ZubeClaim.Api.Observability;

public static partial class StartupLog
{
    [LoggerMessage(EventId = 1003, Level = LogLevel.Critical,
        Message = "The API cannot start because its configuration is not valid. {Problems}")]
    public static partial void InvalidConfiguration(ILogger logger, string problems);
}
