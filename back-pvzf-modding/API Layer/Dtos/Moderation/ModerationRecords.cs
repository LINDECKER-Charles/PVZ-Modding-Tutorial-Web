namespace BoilerplateJWT.API_Layer.Dtos.Moderation
{
    /// <summary>Corps des actions de modération exigeant un motif (freeze / hide).</summary>
    public record ModerationReasonRequest(string? Reason);
}
