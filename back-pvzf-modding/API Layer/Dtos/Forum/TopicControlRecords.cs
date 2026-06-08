namespace BoilerplateJWT.API_Layer.Dtos.Forum
{
    public record PinRequest(bool Pinned);
    public record LockRequest(bool Locked);
    public record AcceptAnswerRequest(int CommentId);
    public record LinkTopicTranslationRequest(string TargetSlug);
}
