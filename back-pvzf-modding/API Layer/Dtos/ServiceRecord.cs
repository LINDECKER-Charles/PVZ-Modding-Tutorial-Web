namespace BoilerplateJWT.API_Layer.Dtos
{
    public record ServiceResult(bool Success, string Message)
    {
        public static ServiceResult Ok(string message) => new(true, message);
        public static ServiceResult Fail(string message) => new(false, message);
    }

    public record ServiceResult<T>(bool Success, string Message, T? Data)
    {
        public static ServiceResult<T> Ok(string message, T data) => new(true, message, data);
        public static ServiceResult<T> Fail(string message) => new(false, message, default);
    }
}