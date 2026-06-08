using System.Text.RegularExpressions;
using BoilerplateJWT.Domain.Entities.Tutorial;

namespace BoilerplateJWT.Infrastructure.Services.Application.Tutorial
{
    /// <summary>Résultat de l'analyse d'une URL vidéo : provider, id extrait et URL canonique.</summary>
    public readonly record struct VideoEmbed(VideoProvider Provider, string VideoId, string CanonicalUrl);

    /// <summary>
    /// Valide et normalise les URL vidéo YouTube / Vimeo, et en extrait l'identifiant.
    /// Le backend ne fait que la validation + extraction : le front construit l'iframe
    /// finale à partir du couple (provider, id).
    /// </summary>
    public static class VideoEmbedParser
    {
        private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

        // youtube.com/watch?v=ID, youtu.be/ID, youtube.com/embed/ID, youtube.com/shorts/ID
        private static readonly Regex YouTube = new(
            @"^(?:https?://)?(?:www\.|m\.)?(?:youtube\.com/(?:watch\?(?:.*&)?v=|embed/|shorts/|v/)|youtu\.be/)(?<id>[A-Za-z0-9_-]{11})(?:[?&#].*)?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        // vimeo.com/ID, player.vimeo.com/video/ID
        private static readonly Regex Vimeo = new(
            @"^(?:https?://)?(?:www\.)?(?:player\.)?vimeo\.com/(?:video/|channels/[A-Za-z0-9_-]+/|groups/[A-Za-z0-9_-]+/videos/)?(?<id>\d{6,12})(?:[?&#/].*)?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);

        /// <summary>
        /// Tente d'analyser <paramref name="url"/> en exigeant le <paramref name="expectedProvider"/>.
        /// Retourne <c>false</c> si l'URL est vide, ne correspond pas à une forme connue,
        /// ou ne correspond pas au provider annoncé.
        /// </summary>
        public static bool TryParse(VideoProvider expectedProvider, string? url, out VideoEmbed embed)
        {
            embed = default;
            if (string.IsNullOrWhiteSpace(url))
                return false;

            string trimmed = url.Trim();

            try
            {
                return expectedProvider switch
                {
                    VideoProvider.Youtube => TryMatch(YouTube, trimmed, VideoProvider.Youtube,
                        id => $"https://www.youtube.com/watch?v={id}", out embed),
                    VideoProvider.Vimeo => TryMatch(Vimeo, trimmed, VideoProvider.Vimeo,
                        id => $"https://vimeo.com/{id}", out embed),
                    _ => false
                };
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        }

        private static bool TryMatch(
            Regex regex, string url, VideoProvider provider,
            Func<string, string> canonical, out VideoEmbed embed)
        {
            Match match = regex.Match(url);
            if (!match.Success)
            {
                embed = default;
                return false;
            }

            string id = match.Groups["id"].Value;
            embed = new VideoEmbed(provider, id, canonical(id));
            return true;
        }
    }
}
