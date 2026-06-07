namespace BoilerplateJWT.API_Layer.Dtos
{
    public record PagedResult<T>(
        IReadOnlyList<T> Items,
        int Total,
        int Limit,
        int Offset
    );
}
