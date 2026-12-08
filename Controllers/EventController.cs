using System.Security.Claims;
using EventSignup.Data;
using EventSignup.Hubs;
using EventSignup.Models;
using EventSignup.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace EventSignup.Controllers
{
    [Authorize]
    public class EventController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly BlobStorageService _blobStorageService;
        private readonly IHubContext<EventHub> _hubContext;
        private readonly UserManager<IdentityUser> _userManager;

        public EventController(
            ApplicationDbContext context,
            BlobStorageService blobStorageService,
            IHubContext<EventHub> hubContext,
            UserManager<IdentityUser> userManager)
        {
            _context = context;
            _blobStorageService = blobStorageService;
            _hubContext = hubContext;
            _userManager = userManager;
        }

        // Display all events (publicly accessible)
        [AllowAnonymous]
        public IActionResult Index()
        {
            ViewData["Title"] = "Event Manager";
            ViewBag.CurrentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);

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

        // Save a new event, record OrganizerUserId, and upload its banner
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

                newEvent.OrganizerUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);

                _context.Events.Add(newEvent);
                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            ViewData["Title"] = "Create Event";
            return View(newEvent);
        }

        // Display event details (publicly accessible; attendee list & registration gated in view)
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

            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            ViewBag.CurrentUserId = currentUserId;
            ViewBag.IsRegistered = !string.IsNullOrEmpty(currentUserId) &&
                                   selectedEvent.Attendees.Any(a => a.UserId == currentUserId);

            ViewData["Title"] = "Event Details";
            return View(selectedEvent);
        }

        // Self-register the currently logged-in user for an event
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(int eventId, string? displayName)
        {
            Event? selectedEvent = await _context.Events
                .FirstOrDefaultAsync(e => e.Id == eventId);

            if (selectedEvent == null)
            {
                return NotFound();
            }

            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            // Prevent duplicate registration for the same event
            bool alreadyRegistered = await _context.Attendees
                .AnyAsync(a => a.EventId == eventId && a.UserId == userId);

            if (alreadyRegistered)
            {
                TempData["ErrorMessage"] = "You are already registered for this event.";
                return RedirectToAction(nameof(Details), new { id = eventId });
            }

            IdentityUser? user = await _userManager.FindByIdAsync(userId);
            string attendeeEmail = user?.Email
                ?? User.FindFirstValue(ClaimTypes.Email)
                ?? User.Identity?.Name
                ?? "";

            string attendeeName = !string.IsNullOrWhiteSpace(displayName)
                ? displayName.Trim()
                : attendeeEmail;

            var attendee = new Attendee
            {
                Name = attendeeName,
                Email = attendeeEmail,
                UserId = userId,
                EventId = eventId
            };

            _context.Attendees.Add(attendee);
            await _context.SaveChangesAsync();

            int attendeeCount = await _context.Attendees.CountAsync(a => a.EventId == eventId);

            // 1. Live group broadcast to all users viewing this event's Details page
            await _hubContext.Clients
                .Group($"event-{eventId}")
                .SendAsync("ReceiveAttendeeUpdate", new
                {
                    eventId,
                    action = "registered",
                    attendeeId = attendee.Id,
                    attendeeName = attendee.Name,
                    attendeeEmail = attendee.Email,
                    attendeeCount
                });

            // 2. Private SignalR notification to the Organizer who owns this event
            if (!string.IsNullOrEmpty(selectedEvent.OrganizerUserId))
            {
                await _hubContext.Clients
                    .User(selectedEvent.OrganizerUserId)
                    .SendAsync(
                        "ReceiveOrganizerNotification",
                        $"{attendee.Email} just registered for your {selectedEvent.Title}.");
            }

            TempData["SuccessMessage"] = $"You are now registered for {selectedEvent.Title}!";
            return RedirectToAction(nameof(Details), new { id = eventId });
        }

        // Self-unregister the currently logged-in user from an event
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unregister(int eventId)
        {
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            Attendee? attendee = await _context.Attendees
                .FirstOrDefaultAsync(a => a.EventId == eventId && a.UserId == userId);

            if (attendee == null)
            {
                TempData["ErrorMessage"] = "You are not registered for this event.";
                return RedirectToAction(nameof(Details), new { id = eventId });
            }

            _context.Attendees.Remove(attendee);
            await _context.SaveChangesAsync();

            int attendeeCount = await _context.Attendees.CountAsync(a => a.EventId == eventId);

            // Broadcast live unregister update to clients viewing this event
            await _hubContext.Clients
                .Group($"event-{eventId}")
                .SendAsync("ReceiveAttendeeUpdate", new
                {
                    eventId,
                    action = "unregistered",
                    attendeeId = attendee.Id,
                    attendeeName = attendee.Name,
                    attendeeEmail = attendee.Email,
                    attendeeCount
                });

            TempData["SuccessMessage"] = "You have unregistered from this event.";
            return RedirectToAction(nameof(Details), new { id = eventId });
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

        // Add an attendee directly (Organizer only)
        [HttpPost("/events/{eventId:int}/attendees/create")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Organizer")]
        public async Task<IActionResult> CreateAttendee(int eventId, Attendee attendee)
        {
            Event? selectedEvent = await _context.Events
                .FirstOrDefaultAsync(e => e.Id == eventId);

            if (selectedEvent == null)
            {
                return NotFound();
            }

            if (!string.IsNullOrWhiteSpace(attendee.Name) &&
                !string.IsNullOrWhiteSpace(attendee.Email))
            {
                attendee.EventId = eventId;

                _context.Attendees.Add(attendee);
                await _context.SaveChangesAsync();

                int attendeeCount = await _context.Attendees.CountAsync(a => a.EventId == eventId);

                await _hubContext.Clients
                    .Group($"event-{eventId}")
                    .SendAsync("ReceiveAttendeeUpdate", new
                    {
                        eventId,
                        action = "registered",
                        attendeeId = attendee.Id,
                        attendeeName = attendee.Name,
                        attendeeEmail = attendee.Email,
                        attendeeCount
                    });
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

        // Delete an attendee (Organizer only)
        [HttpPost("/events/{eventId:int}/attendees/{attendeeId}/delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Organizer")]
        public async Task<IActionResult> DeleteAttendee(int eventId, string attendeeId)
        {
            Attendee? attendee = await _context.Attendees
                .FirstOrDefaultAsync(a => a.Id == attendeeId &&
                                          a.EventId == eventId);

            if (attendee == null)
            {
                return NotFound();
            }

            _context.Attendees.Remove(attendee);
            await _context.SaveChangesAsync();

            int attendeeCount = await _context.Attendees.CountAsync(a => a.EventId == eventId);

            await _hubContext.Clients
                .Group($"event-{eventId}")
                .SendAsync("ReceiveAttendeeUpdate", new
                {
                    eventId,
                    action = "unregistered",
                    attendeeId = attendee.Id,
                    attendeeName = attendee.Name,
                    attendeeEmail = attendee.Email,
                    attendeeCount
                });

            return RedirectToAction(nameof(Manage), new { eventId });
        }
    }
}
