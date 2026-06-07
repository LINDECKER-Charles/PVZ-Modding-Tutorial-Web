namespace BoilerplateJWT.Infrastructure.Services.External.Logger
{
    public interface IAsyncAuditLogger
    {
        void Log(string action, int? userId, string message);
    }
}