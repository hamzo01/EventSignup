using EventSignup.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EventSignup.Data
{
    public static class DbInitializer
    {
        public static async Task SeedAsync(IServiceProvider serviceProvider)
        {
            var context = serviceProvider.GetRequiredService<ApplicationDbContext>();
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = serviceProvider.GetRequiredService<UserManager<IdentityUser>>();

            // Apply pending migrations
            await context.Database.MigrateAsync();

            // 1. Seed Roles (idempotent)
            string[] roles = { "Organizer", "Attendee" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // 2. Seed Users (idempotent)
            var organizerUser = await SeedUserAsync(userManager, "organizer@example.com", "Organizer123!", "Organizer");
            await SeedUserAsync(userManager, "attendee@example.com", "Attendee123!", "Attendee");

            // 3. Seed Events (idempotent)
            if (!context.Events.Any())
            {
                var events = new List<Event>
                {
                    new Event
                    {
                        Title = "Tech Conference",
                        Description = "A conference about technology and innovation.",
                        Date = new DateTime(2026, 12, 10),
                        Location = "Ottawa",
                        BannerUrl = "",
                        OrganizerUserId = organizerUser.Id,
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
                        OrganizerUserId = organizerUser.Id,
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
                        OrganizerUserId = organizerUser.Id,
                        Attendees = new List<Attendee>
                        {
                            new Attendee { Name = "Michael Brown", Email = "michael@example.com" },
                            new Attendee { Name = "David Lee", Email = "david@example.com" }
                        }
                    }
                };

                context.Events.AddRange(events);
                await context.SaveChangesAsync();
            }
            else
            {
                // Backfill OrganizerUserId on existing events created before Assignment 3
                var unownedEvents = await context.Events
                    .Where(e => string.IsNullOrEmpty(e.OrganizerUserId))
                    .ToListAsync();

                if (unownedEvents.Any())
                {
                    foreach (var ev in unownedEvents)
                    {
                        ev.OrganizerUserId = organizerUser.Id;
                    }

                    await context.SaveChangesAsync();
                }
            }
        }

        private static async Task<IdentityUser> SeedUserAsync(
            UserManager<IdentityUser> userManager,
            string email,
            string password,
            string role)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user == null)
            {
                user = new IdentityUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(user, password);
                if (!result.Succeeded)
                {
                    var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to seed user '{email}': {errors}");
                }
            }

            if (!await userManager.IsInRoleAsync(user, role))
            {
                await userManager.AddToRoleAsync(user, role);
            }

            return user;
        }
    }
}
