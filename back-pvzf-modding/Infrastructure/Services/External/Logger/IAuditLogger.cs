namespace BoilerplateJWT.Infrastructure.Services.External.Logger
{
    public interface IAuditLogger
    {
        Task LogAsync(
            string action,
            int? userId,
            string message
        );

        Task LogAsync(AuditLogEntry entry);
    }
}
