namespace BoilerplateJWT.Infrastructure.Services.External.Notification
{
    /// <summary>
    /// Liens internes portés par les notifications : chemins du front, sans préfixe de
    /// langue (ajouté côté client). Doivent suivre les routes Angular (<c>/forum/:slug</c>).
    /// </summary>
    public static class NotificationLinks
    {
        public static string Topic(string topicSlug) => $"/forum/{topicSlug}";

        public static string Comment(string topicSlug, int commentId) => $"{Topic(topicSlug)}#c{commentId}";
    }
}
