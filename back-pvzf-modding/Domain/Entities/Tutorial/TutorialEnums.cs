namespace BoilerplateJWT.Domain.Entities.Tutorial
{
    /// <summary>
    /// Cycle de vie d'un contenu pédagogique (module ou mini-cours).
    /// <c>Archived</c> = retiré de l'affichage public sans suppression.
    /// </summary>
    public enum ContentStatus
    {
        Draft,
        Published,
        Archived
    }
}
