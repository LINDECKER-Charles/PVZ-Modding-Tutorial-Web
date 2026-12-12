using System.Linq.Expressions;
using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Domain.Entities.Tutorial;

namespace BoilerplateJWT.Domain.Authorization
{
    /// <summary>
    /// Règle unique de visibilité des contenus à statut (modules, mini-cours, sujets du forum).
    /// <para>
    /// Un contenu <b>publié</b> est visible de tous. Un contenu <b>non publié</b> (brouillon,
    /// archivé) n'est visible — donc lisible, listable, éditable, transférable — que par son
    /// <b>auteur</b> et par les rôles <b>ADMIN et au-dessus</b>. Un mini-cours hérite en plus de
    /// la visibilité de son module : il n'est visible que si son module l'est aussi.
    /// </para>
    /// <para>
    /// Les prédicats sont des expressions EF traduisibles par Npgsql (comparaisons de colonnes,
    /// aucun appel de méthode) : on les applique à la requête source (<c>Where</c>), jamais en
    /// mémoire après chargement. Toute lecture ou écriture d'un service applicatif portant sur ces
    /// entités passe par eux, quel que soit le canal d'entrée (HTTP, MCP…).
    /// </para>
    /// </summary>
    public static class ContentVisibility
    {
        public static Expression<Func<Module, bool>> Modules(ContentViewer viewer)
        {
            if (viewer.IsAdmin)
                return m => true;

            if (viewer.UserId is not int userId)
                return m => m.Status == ContentStatus.Published;

            return m => m.Status == ContentStatus.Published || m.AuthorId == userId;
        }

        public static Expression<Func<Lesson, bool>> Lessons(ContentViewer viewer)
        {
            if (viewer.IsAdmin)
                return l => true;

            if (viewer.UserId is not int userId)
                return l => l.Status == ContentStatus.Published
                            && l.Module.Status == ContentStatus.Published;

            return l => (l.Status == ContentStatus.Published || l.AuthorId == userId)
                        && (l.Module.Status == ContentStatus.Published || l.Module.AuthorId == userId);
        }

        /// <summary>
        /// Sujets visibles. Un sujet supprimé par la modération (<c>IsDeleted</c>) n'existe plus
        /// que pour ADMIN+ (lecture de modération), auteur compris : sans ce filtre, ses
        /// commentaires, réactions, votes et liens de traduction restaient atteignables par id.
        /// </summary>
        public static Expression<Func<Topic, bool>> Topics(ContentViewer viewer)
        {
            if (viewer.IsAdmin)
                return t => true;

            if (viewer.UserId is not int userId)
                return t => t.Status == TopicStatus.Published && !t.IsDeleted;

            return t => (t.Status == TopicStatus.Published || t.AuthorId == userId) && !t.IsDeleted;
        }
    }
}
