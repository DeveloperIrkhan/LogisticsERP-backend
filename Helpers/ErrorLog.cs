using Microsoft.Extensions.Logging;

namespace LogisticsERP.API.Helpers
{
    /// <summary>
    /// Central place for services to record unexpected exceptions without
    /// leaking internal details (SQL text, stack traces, etc.) to API clients.
    /// Initialised once during application startup with the host logger factory.
    /// </summary>
    public static class ErrorLog
    {
        private static ILogger? _logger;

        public static void Initialize(ILogger logger) => _logger = logger;

        public static void Log(Exception exception, string? context = null)
        {
            if (_logger is null) return;
            _logger.LogError(exception, "Unhandled service error in {Context}", context ?? "unknown");
        }
    }
}
