using System.ComponentModel.DataAnnotations;

namespace EventSignup.Models
{
    public class Event
    {
        public int Id { get; set; }

        [Required]
        public string Title { get; set; } = "";

        [Required]
        public string Description { get; set; } = "";

        public DateTime Date { get; set; }

        [Required]
        public string Location { get; set; } = "";

        public string BannerUrl { get; set; } = "";

        public string? OrganizerUserId { get; set; }

        public List<Attendee> Attendees { get; set; } = new List<Attendee>();
    }
}