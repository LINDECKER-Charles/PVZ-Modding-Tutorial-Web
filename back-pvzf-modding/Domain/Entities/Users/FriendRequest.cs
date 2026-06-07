using System.ComponentModel.DataAnnotations;

namespace BoilerplateJWT.Domain.Entities.Users
{
    public class FriendRequest
    {
        public int RequestSenderId { get; set; }
        public User RequestSender { get; set; }  = null!;

        public int RequestGetterId { get; set; }
        public User RequestGetter { get; set; }  = null!;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public bool? IsAccepted { get; set; }
    }
}