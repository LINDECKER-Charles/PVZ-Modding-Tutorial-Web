namespace BoilerplateJWT.Domain.Entities.Forum
{
    public class TopicTag   // table de jointure many-to-many
    {
        public int TopicId { get; set; }
        public Topic Topic { get; set; } = null!;

        public int TagId { get; set; }
        public Tag Tag { get; set; } = null!;
    }
}
