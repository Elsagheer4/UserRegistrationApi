using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserRegistrationApi.Data;
using UserRegistrationApi.Models;
using UserRegistrationApi.Services;



namespace UserRegistrationApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class UsersController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IEmailService _emailService;
        private readonly ILogger<UsersController> _logger;

        public UsersController(
            AppDbContext context,
            IEmailService emailService,
            ILogger<UsersController> logger)
        {
            _context = context;
            _emailService = emailService;
            _logger = logger;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register(User user)
        {
            try
            {
                if (!ModelState.IsValid)
                    return BadRequest(ModelState);

                if (string.IsNullOrWhiteSpace(user.Email) ||
                    string.IsNullOrWhiteSpace(user.FirstName) ||
                    string.IsNullOrWhiteSpace(user.LastName))
                {
                    return BadRequest(new { Message = "Email, First Name, and Last Name are required" });
                }

                if (await _context.Users.AnyAsync(u => u.Email == user.Email))
                    return Conflict(new { Message = "Email already exists" });

                user.CreatedAt = DateTime.UtcNow;
                user.LastEditedAt = DateTime.UtcNow;

                _context.Users.Add(user);
                await _context.SaveChangesAsync();

                try
                {
                    var body = $"Thank you {user.FirstName}, your registration is complete. Your ID is {user.Id}";
                    await _emailService.SendEmailAsync(user.Email, "Registration Confirmation", body);
                }
                catch (Exception emailEx)
                {
                    _logger.LogError(emailEx, "Email sending failed for user {UserId}", user.Id);
                }

                return Ok(new
                {
                    Message = "User registered successfully",
                    user.Id,
                    user.Email
                });
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database error during registration");
                return StatusCode(500, new
                {
                    Message = "Database update failed",
                    Error = dbEx.InnerException?.Message ?? dbEx.Message
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during registration");
                return StatusCode(500, new
                {
                    Message = "Unexpected server error",
                    Error = ex.Message
                });
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetUser(int id)
        {
            try
            {
                var user = await _context.Users.FindAsync(id);
                if (user == null)
                    return NotFound(new { Message = $"User with ID {id} not found" });

                return Ok(user);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user {UserId}", id);
                return StatusCode(500, new
                {
                    Message = "Error retrieving user",
                    Error = ex.Message
                });
            }
        }

        [HttpGet("email/{email}")]
        public async Task<IActionResult> GetUserByEmail(string email)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(email))
                    return BadRequest(new { Message = "Email is required" });

                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Email == email);

                if (user == null)
                    return NotFound(new { Message = $"User with email {email} not found" });

                return Ok(user);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving user by email {Email}", email);
                return StatusCode(500, new
                {
                    Message = "Error retrieving user",
                    Error = ex.Message
                });
            }
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, User updatedUser)
        {
            try
            {
                var existingUser = await _context.Users.FindAsync(id);
                if (existingUser == null)
                    return NotFound(new { Message = $"User with ID {id} not found" });

                // Validate model
                var validationResults = new List<ValidationResult>();
                if (!Validator.TryValidateObject(updatedUser, new ValidationContext(updatedUser), validationResults, true))
                {
                    return BadRequest(validationResults.Select(e => e.ErrorMessage));
                }

                // Track changes
                var changes = new List<UserUpdateHistory>();
                var properties = new[] { "FirstName", "LastName", "DateOfBirth", "RequestedService", "Email" };

                foreach (var prop in properties)
                {
                    var oldValue = existingUser.GetType().GetProperty(prop)?.GetValue(existingUser)?.ToString();
                    var newValue = updatedUser.GetType().GetProperty(prop)?.GetValue(updatedUser)?.ToString();

                    if (oldValue != newValue)
                    {
                        changes.Add(new UserUpdateHistory
                        {
                            UserId = id,
                            UpdatedField = prop,
                            OldValue = oldValue,
                            NewValue = newValue,
                            UpdatedAt = DateTime.UtcNow
                        });
                    }
                }

                // Apply updates
                existingUser.FirstName = updatedUser.FirstName;
                existingUser.LastName = updatedUser.LastName;
                existingUser.DateOfBirth = updatedUser.DateOfBirth;
                existingUser.RequestedService = updatedUser.RequestedService;
                existingUser.Email = updatedUser.Email; // Update email if changed
                existingUser.LastEditedAt = DateTime.UtcNow;

                // Save changes
                if (changes.Any())
                {
                    _context.UserUpdateHistories.AddRange(changes);
                }

                await _context.SaveChangesAsync();

                // Send update notification
                try
                {
                    var body = $"Your profile has been updated. New details:\n\n" +
                               $"Name: {existingUser.FirstName} {existingUser.LastName}\n" +
                               $"Email: {existingUser.Email}\n" +
                               $"Service: {existingUser.RequestedService}";

                    await _emailService.SendEmailAsync(existingUser.Email, "Profile Updated", body);
                }
                catch (Exception emailEx)
                {
                    _logger.LogError(emailEx, "Update email failed for user {UserId}", id);
                }

                return Ok(new
                {
                    Message = "User updated successfully",
                    Changes = changes.Select(c => new { c.UpdatedField, c.OldValue, c.NewValue })
                });
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database error during update");
                return StatusCode(500, new { Message = "Database update failed", Error = dbEx.InnerException?.Message ?? dbEx.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating user {UserId}", id);
                return StatusCode(500, new { Message = "Error updating user", Error = ex.Message });
            }
        }
    }
}
