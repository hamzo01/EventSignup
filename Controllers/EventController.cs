using EventSignup.Models;
using Microsoft.AspNetCore.Mvc;

namespace EventSignup.Controllers
{
    public class EventController : Controller
    {
        private static List<Event> events = new List<Event>
        {
            new Event
            {
                Id = 1,
                Title = "Tech Conference",
                Date = new DateTime(2026, 10, 10),
                Location = "Ottawa",
                Attendees = new List<Attendee>
                {
                    new Attendee { Name = "John Smith", Email = "john@example.com" },
                    new Attendee { Name = "Sarah Ali", Email = "sarah@example.com" }
                }
            },

            new Event
            {
                Id = 2,
                Title = "Career Fair",
                Date = new DateTime(2026, 10, 20),
                Location = "Algonquin College",
                Attendees = new List<Attendee>
                {
                    new Attendee { Name = "Adam Hassan", Email = "adam@example.com" }
                }
            },

            new Event
            {
                Id = 3,
                Title = "Software Development Workshop",
                Date = new DateTime(2026, 11, 5),
                Location = "Kanata",
                Attendees = new List<Attendee>()
            }
        };

        public IActionResult Index()
        {
            ViewData["Title"] = "Event Manager";

            return View(events);
        }

        [HttpGet]
        public IActionResult Manage(int id)
        {
            Event? selectedEvent = events.FirstOrDefault(e => e.Id == id);

            if (selectedEvent == null)
            {
                return NotFound();
            }

            ViewData["Title"] = "Manage Attendees";

            return View(selectedEvent);
        }

        [HttpPost]
        public IActionResult Manage(int id, Attendee attendee)
        {
            Event? selectedEvent = events.FirstOrDefault(e => e.Id == id);

            if (selectedEvent == null)
            {
                return NotFound();
            }

            if (!string.IsNullOrWhiteSpace(attendee.Name) &&
                !string.IsNullOrWhiteSpace(attendee.Email))
            {
                selectedEvent.Attendees.Add(attendee);
            }

            return RedirectToAction("Manage", new { id = id });
        }
    }
}