namespace BoilerplateJWT.Infrastructure.Services.External.Notification
{
    /// <summary>
    /// Catalogue des clés de type de notification. Ces valeurs sont des clés i18n
    /// consommées par le front (et persistées dans <c>Notification.Type</c>) : elles
    /// ne doivent jamais changer sans migration de données sous peine de casser
    /// l'historique et la traduction côté client.
    /// </summary>
    public static class NotificationTypes
    {
        public const string TopicComment = "topic_comment";
        public const string CommentReply = "comment_reply";
        public const string TopicVote = "topic_vote";
        public const string FriendRequest = "friend_request";
        public const string FriendAccept = "friend_accept";
        public const string NewMessage = "new_message";
    }
}
