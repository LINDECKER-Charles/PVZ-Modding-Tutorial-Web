namespace BoilerplateJWT.API_Layer.Dtos.I18n
{
    /// <summary>Une langue supportée, pour alimenter le switcher front.</summary>
    public record LanguageDto(string Code, string NativeName, string EnglishName);

    /// <summary>Langue résolue pour la requête courante.</summary>
    public record DetectedLanguageResponse(string Language);
}
