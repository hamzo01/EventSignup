using System.ComponentModel.DataAnnotations;

namespace EventSignup.Models
{
    public class Attendee
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        public string Name { get; set; } = "";

        [Required]
        [EmailAddress]
        public string Email { get; set; } = "";

        public string? UserId { get; set; }

        public int EventId { get; set; }

        public Event? Event { get; set; }
    }
}