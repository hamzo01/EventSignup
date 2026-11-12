using EventSignup.Models;
using Microsoft.EntityFrameworkCore;
namespace EventSignup.Data
{
    public static class DbInitializer
    {
        public static void Initialize(ApplicationDbContext context)
        {
            // Make sure the database is created
            context.Database.Migrate();

            // If events already exist, do not seed again
            if (context.Events.Any())
            {
                return;
            }

            var events = new List<Event>
            {
                new Event
                {
                    Title = "Tech Conference",
                    Description = "A conference about technology and innovation.",
                    Date = new DateTime(2026, 12, 10),
                    Location = "Ottawa",
                    BannerUrl = "",
                    Attendees = new List<Attendee>
                    {
                        new Attendee { Name = "John Smith", Email = "john@example.com" },
                        new Attendee { Name = "Sarah Ali", Email = "sarah@example.com" }
                    }
                },

                new Event
                {
                    Title = "Career Fair",
                    Description = "Meet employers and explore career opportunities.",
                    Date = new DateTime(2026, 12, 15),
                    Location = "Algonquin College",
                    BannerUrl = "",
                    Attendees = new List<Attendee>
                    {
                        new Attendee { Name = "Adam Hassan", Email = "adam@example.com" },
                        new Attendee { Name = "Emma Wilson", Email = "emma@example.com" }
                    }
                },

                new Event
                {
                    Title = "Software Development Workshop",
                    Description = "Learn about modern software development.",
                    Date = new DateTime(2026, 12, 20),
                    Location = "Kanata",
                    BannerUrl = "",
                    Attendees = new List<Attendee>
                    {
                        new Attendee { Name = "Michael Brown", Email = "michael@example.com" },
                        new Attendee { Name = "David Lee", Email = "david@example.com" }
                    }
                }
            };

            context.Events.AddRange(events);
            context.SaveChanges();
        }
    }
}