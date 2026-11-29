
using EventSignup.Data;
using EventSignup.Models;
using EventSignup.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventSignup.Controllers
{
    [Authorize]
    public class EventController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly BlobStorageService _blobStorageService;

        public EventController(
            ApplicationDbContext context,
            BlobStorageService blobStorageService)
        {
            _context = context;
            _blobStorageService = blobStorageService;
        }

        // Display all events (publicly accessible)
        [AllowAnonymous]
        public IActionResult Index()
        {
            ViewData["Title"] = "Event Manager";

            var events = _context.Events
                .Include(e => e.Attendees)
                .ToList();

            return View(events);
        }

        // Display the Create Event form
        [HttpGet]
        [Authorize(Roles = "Organizer")]
        public IActionResult Create()
        {
            ViewData["Title"] = "Create Event";
            return View();
        }

        // Save a new event and upload its banner
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Organizer")]
        public async Task<IActionResult> Create(Event newEvent, IFormFile? bannerFile)
        {
            if (ModelState.IsValid)
            {
                if (bannerFile != null && bannerFile.Length > 0)
                {
                    newEvent.BannerUrl =
                        await _blobStorageService.UploadAsync(bannerFile);
                }

                _context.Events.Add(newEvent);
                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            ViewData["Title"] = "Create Event";
            return View(newEvent);
        }

        // Display event details (publicly accessible; attendee list gated in view)
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Details(int id)
        {
            Event? selectedEvent = _context.Events
                .Include(e => e.Attendees)
                .FirstOrDefault(e => e.Id == id);

            if (selectedEvent == null)
            {
                return NotFound();
            }

            ViewData["Title"] = "Event Details";
            return View(selectedEvent);
        }

        // Display the Edit Event form
        [HttpGet]
        [Authorize(Roles = "Organizer")]
        public IActionResult Edit(int id)
        {
            Event? selectedEvent = _context.Events.Find(id);

            if (selectedEvent == null)
            {
                return NotFound();
            }

            ViewData["Title"] = "Edit Event";
            return View(selectedEvent);
        }

        // Update an event and optionally replace its banner
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Organizer")]
        public async Task<IActionResult> Edit(
            int id, Event updatedEvent, IFormFile? bannerFile)
        {
            if (id != updatedEvent.Id)
            {
                return BadRequest();
            }

            if (ModelState.IsValid)
            {
                Event? existingEvent = await _context.Events.FindAsync(id);

                if (existingEvent == null)
                {
                    return NotFound();
                }

                existingEvent.Title = updatedEvent.Title;
                existingEvent.Description = updatedEvent.Description;
                existingEvent.Date = updatedEvent.Date;
                existingEvent.Location = updatedEvent.Location;

                if (bannerFile != null && bannerFile.Length > 0)
                {
                    existingEvent.BannerUrl =
                        await _blobStorageService.UploadAsync(bannerFile);
                }

                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            ViewData["Title"] = "Edit Event";
            return View(updatedEvent);
        }

        // Display the Delete confirmation page
        [HttpGet]
        [Authorize(Roles = "Organizer")]
        public IActionResult Delete(int id)
        {
            Event? selectedEvent = _context.Events
                .Include(e => e.Attendees)
                .FirstOrDefault(e => e.Id == id);

            if (selectedEvent == null)
            {
                return NotFound();
            }

            ViewData["Title"] = "Delete Event";
            return View(selectedEvent);
        }

        // Delete an event from Azure SQL
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Organizer")]
        public IActionResult DeleteConfirmed(int id)
        {
            Event? selectedEvent = _context.Events.Find(id);

            if (selectedEvent == null)
            {
                return NotFound();
            }

            _context.Events.Remove(selectedEvent);
            _context.SaveChanges();

            return RedirectToAction(nameof(Index));
        }

        // Display one event and its attendees for management (Organizer only)
        [HttpGet("/events/{eventId:int}/attendees")]
        [Authorize(Roles = "Organizer")]
        public IActionResult Manage(int eventId)
        {
            Event? selectedEvent = _context.Events
                .Include(e => e.Attendees)
                .FirstOrDefault(e => e.Id == eventId);

            if (selectedEvent == null)
            {
                return NotFound();
            }

            ViewData["Title"] = "Manage Attendees";
            return View(selectedEvent);
        }

        // Register an attendee (Organizer only in Lab 6)
        [HttpPost("/events/{eventId:int}/attendees/create")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Organizer")]
        public IActionResult CreateAttendee(int eventId, Attendee attendee)
        {
            Event? selectedEvent = _context.Events
                .FirstOrDefault(e => e.Id == eventId);

            if (selectedEvent == null)
            {
                return NotFound();
            }

            if (!string.IsNullOrWhiteSpace(attendee.Name) &&
                !string.IsNullOrWhiteSpace(attendee.Email))
            {
                attendee.EventId = eventId;

                _context.Attendees.Add(attendee);
                _context.SaveChanges();
            }

            return Redirect($"/events/{eventId}/attendees");
        }

        // Display the Edit Attendee form (Organizer only)
        [HttpGet("/events/{eventId:int}/attendees/{attendeeId}/edit")]
        [Authorize(Roles = "Organizer")]
        public IActionResult EditAttendee(int eventId, string attendeeId)
        {
            Attendee? attendee = _context.Attendees
                .FirstOrDefault(a => a.Id == attendeeId &&
                                     a.EventId == eventId);

            if (attendee == null)
            {
                return NotFound();
            }

            ViewBag.EventId = eventId;
            ViewData["Title"] = "Edit Attendee";

            return View(attendee);
        }

        // Save changes to an attendee (Organizer only)
        [HttpPost("/events/{eventId:int}/attendees/{attendeeId}/edit")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Organizer")]
        public IActionResult EditAttendee(
            int eventId, string attendeeId, Attendee updatedAttendee)
        {
            Attendee? attendee = _context.Attendees
                .FirstOrDefault(a => a.Id == attendeeId &&
                                     a.EventId == eventId);

            if (attendee == null)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                attendee.Name = updatedAttendee.Name;
                attendee.Email = updatedAttendee.Email;

                _context.SaveChanges();

                return RedirectToAction(nameof(Manage), new { eventId });
            }

            ViewBag.EventId = eventId;
            ViewData["Title"] = "Edit Attendee";

            return View(updatedAttendee);
        }

        // Delete an attendee (Organizer only in Lab 6)
        [HttpPost("/events/{eventId:int}/attendees/{attendeeId}/delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Organizer")]
        public IActionResult DeleteAttendee(int eventId, string attendeeId)
        {
            Attendee? attendee = _context.Attendees
                .FirstOrDefault(a => a.Id == attendeeId &&
                                     a.EventId == eventId);

            if (attendee == null)
            {
                return NotFound();
            }

            _context.Attendees.Remove(attendee);
            _context.SaveChanges();

            return RedirectToAction(nameof(Manage), new { eventId });
        }
    }
}
