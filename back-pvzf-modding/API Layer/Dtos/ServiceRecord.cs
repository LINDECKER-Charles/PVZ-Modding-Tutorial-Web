namespace BoilerplateJWT.API_Layer.Dtos
{
    /// <summary>
    /// Nature de l'échec d'un <see cref="ServiceResult"/>. Permet à la couche API de
    /// traduire une erreur métier en code HTTP approprié sans coupler le service au
    /// pipeline ASP.NET. <see cref="None"/> = échec métier générique (mappé sur 400).
    /// </summary>
    public enum ServiceErrorKind
    {
        None = 0,

        /// <summary>Throttle anti-spam : l'acteur agit trop vite (mappé sur 429).</summary>
        RateLimited = 1,

        /// <summary>
        /// Ressource absente OU invisible pour l'appelant (brouillon d'un tiers, cf.
        /// <c>ContentVisibility</c>) : mappé sur 404 pour ne pas révéler son existence.
        /// </summary>
        NotFound = 2
    }

    public record ServiceResult(bool Success, string Message, ServiceErrorKind ErrorKind = ServiceErrorKind.None)
    {
        public static ServiceResult Ok(string message) => new(true, message);
        public static ServiceResult Fail(string message) => new(false, message);
        public static ServiceResult Fail(string message, ServiceErrorKind kind) => new(false, message, kind);
        public static ServiceResult NotFound(string message) => new(false, message, ServiceErrorKind.NotFound);
    }

    public record ServiceResult<T>(bool Success, string Message, T? Data, ServiceErrorKind ErrorKind = ServiceErrorKind.None)
    {
        public static ServiceResult<T> Ok(string message, T data) => new(true, message, data);
        public static ServiceResult<T> Fail(string message) => new(false, message, default);
        public static ServiceResult<T> Fail(string message, ServiceErrorKind kind) => new(false, message, default, kind);
        public static ServiceResult<T> NotFound(string message) => new(false, message, default, ServiceErrorKind.NotFound);
    }
}
