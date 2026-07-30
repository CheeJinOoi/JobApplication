using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Demo.Controllers
{
    /// <summary>
    /// Controller for handling chat-related operations
    /// Manages chat interface, message history, and user interactions
    /// </summary>
    [Authorize] // Require authentication for all chat operations
    public class ChatController : Controller
    {
        private readonly DB _database;
        
        public ChatController(DB database) 
        { 
            _database = database; 
        }

        /// <summary>
        /// Main chat page - displays chat interface with contacts and conversation
        /// </summary>
        public IActionResult Index(string? with)
        {
            try
            {
                var currentUserEmail = User.Identity!.Name!;
                var currentUser = _database.Users.Find(currentUserEmail);
                
                if (currentUser == null)
                {
                    return RedirectToAction("Login", "Account");
                }

                // Get contacts based on user role and permissions
                var userContacts = GetUserContacts(currentUserEmail, currentUser.Role);
                
                // Determine which contact to open chat with
                var targetContact = DetermineTargetContact(with, currentUserEmail, userContacts);
                
                // Pass data to view
                ViewBag.With = targetContact;
                ViewBag.Contacts = userContacts;
                ViewBag.CurrentUser = currentUserEmail;
                ViewBag.UserRole = currentUser.Role;
                
                return View();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error in Chat Index: {ex.Message}");
                TempData["Error"] = "Unable to load chat. Please try again.";
                return RedirectToAction("Index", "Home");
            }
        }

        /// <summary>
        /// Get list of users that the current user can chat with based on their role
        /// </summary>
        private List<string> GetUserContacts(string userEmail, string userRole)
        {
            try
            {
                var contacts = new List<string>();

                switch (userRole)
                {
                    case nameof(Admin):
                        // Admin can chat with everyone except themselves and other admins
                        // Use ToList() first to evaluate in memory since Role is a computed property
                        contacts = _database.Users
                            .ToList()
                            .Where(u => u.Email != userEmail && u.Role != nameof(Admin))
                            .Select(u => u.Email)
                            .OrderBy(email => email)
                            .ToList();
                        break;

                    case nameof(Employer):
                        // Employer can chat with admins and applicants of their jobs
                        var applicants = _database.Applications
                            .Where(a => _database.Jobs.Any(j => j.Id == a.JobId && j.EmployerEmail == userEmail))
                            .Select(a => a.JobSeekerEmail);
                        
                        // Use ToList() first to evaluate in memory since Role is a computed property
                        var adminEmails = _database.Users
                            .ToList()
                            .Where(u => u.Role == nameof(Admin))
                            .Select(u => u.Email)
                            .ToList();
                            
                        contacts = adminEmails
                            .Union(applicants)
                            .Distinct()
                            .OrderBy(email => email)
                            .ToList();
                        break;

                    case nameof(Member):
                        // Member can chat with admins and employers they've applied to
                        var employers = _database.Applications
                            .Where(a => a.JobSeekerEmail == userEmail)
                            .Join(_database.Jobs, a => a.JobId, j => j.Id, (a, j) => j.EmployerEmail);
                        
                        // Use ToList() first to evaluate in memory since Role is a computed property
                        var memberAdminEmails = _database.Users
                            .ToList()
                            .Where(u => u.Role == nameof(Admin))
                            .Select(u => u.Email)
                            .ToList();
                            
                        contacts = memberAdminEmails
                            .Union(employers)
                            .Distinct()
                            .OrderBy(email => email)
                            .ToList();
                        break;

                    default:
                        Console.WriteLine($"❌ Unknown user role: {userRole}");
                        break;
                }

                return contacts;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error getting user contacts: {ex.Message}");
                return new List<string>();
            }
        }

        /// <summary>
        /// Determine which contact to open chat with
        /// </summary>
        private string? DetermineTargetContact(string? requestedContact, string currentUserEmail, List<string> availableContacts)
        {
            // Don't allow chatting with yourself
            if (!string.IsNullOrWhiteSpace(requestedContact) && requestedContact == currentUserEmail)
            {
                requestedContact = null;
            }

            // If no specific contact requested, use the first available contact
            if (string.IsNullOrWhiteSpace(requestedContact))
            {
                requestedContact = availableContacts.FirstOrDefault();
            }

            // Validate that the requested contact is in the available contacts list
            if (!string.IsNullOrWhiteSpace(requestedContact) && !availableContacts.Contains(requestedContact))
            {
                Console.WriteLine($"❌ User {currentUserEmail} attempted to chat with unauthorized user {requestedContact}");
                requestedContact = availableContacts.FirstOrDefault();
            }

            return requestedContact;
        }

        /// <summary>
        /// Check if two users are allowed to chat with each other
        /// </summary>
        private bool CanUsersChat(string senderEmail, string recipientEmail)
        {
            try
            {
                var sender = _database.Users.Find(senderEmail);
                if (sender == null) return false;

                var senderRole = sender.Role;

                // Admin can chat with anyone
                if (senderRole == nameof(Admin)) return true;

                // Use ToList() first to evaluate in memory since Role is a computed property
                var users = _database.Users.ToList();
                var admins = users.Where(u => u.Role == nameof(Admin)).Select(u => u.Email).ToList();

                // Employer can chat with admins or applicants of their jobs
                if (senderRole == nameof(Employer))
                {
                    return admins.Contains(recipientEmail) ||
                           _database.Applications.Any(a => a.JobSeekerEmail == recipientEmail && 
                                                          _database.Jobs.Any(j => j.Id == a.JobId && j.EmployerEmail == senderEmail));
                }

                // Member can chat with admins or employers they've applied to
                if (senderRole == nameof(Member))
                {
                    return admins.Contains(recipientEmail) ||
                           _database.Applications.Any(a => a.JobSeekerEmail == senderEmail && 
                                                          _database.Jobs.Any(j => j.Id == a.JobId && j.EmployerEmail == recipientEmail));
                }

                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error checking chat permissions: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Load chat history between current user and specified contact
        /// Returns last 50 messages, excluding hidden ones
        /// </summary>
        [HttpGet]
        public IActionResult History(string with)
        {
            try
            {
                var currentUserEmail = User.Identity!.Name!;
                
                // Validate input
                if (string.IsNullOrWhiteSpace(with))
                {
                    return BadRequest("Contact email is required");
                }

                // Check if users can chat
                if (!CanUsersChat(currentUserEmail, with))
                {
                    return Forbid("You are not allowed to chat with this user");
                }

                // Get hidden message IDs for current user
                var hiddenMessageIds = _database.ChatHides
                    .Where(h => h.UserEmail == currentUserEmail)
                    .Select(h => h.MessageId)
                    .ToHashSet();

                // Get chat messages between the two users
                var chatHistory = _database.ChatMessages
                    .Where(m => (m.From == currentUserEmail && m.To == with) || 
                               (m.From == with && m.To == currentUserEmail))
                    .Where(m => !hiddenMessageIds.Contains(m.Id))
                    .OrderBy(m => m.SentAt)
                    .Take(50) // Limit to last 50 messages for performance
                    .Select(m => new 
                    { 
                        id = m.Id, 
                        from = m.From, 
                        to = m.To, 
                        text = m.Text, 
                        at = m.SentAt.ToLocalTime().ToString("dd/MM/yyyy h:mm tt"),
                        isRead = false // TODO: Implement read status tracking
                    })
                    .ToList();

                Console.WriteLine($"📜 Loaded {chatHistory.Count} messages for {currentUserEmail} ↔ {with}");
                
                return Json(chatHistory);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error loading chat history: {ex.Message}");
                return StatusCode(500, "Unable to load chat history");
            }
        }
        
        /// <summary>
        /// Search for users that the current user can chat with
        /// Returns filtered list based on search query
        /// </summary>
        [HttpGet]
        public IActionResult SearchUsers(string query)
        {
            try
            {
                var currentUserEmail = User.Identity!.Name!;
                var currentUser = _database.Users.Find(currentUserEmail);
                
                if (currentUser == null)
                {
                    return BadRequest("User not found");
                }

                // Get all users that this user can chat with based on role
                var allowedUsers = GetUserContacts(currentUserEmail, currentUser.Role);
                
                // Filter by search query if provided
                if (!string.IsNullOrWhiteSpace(query))
                {
                    var searchQuery = query.ToLower().Trim();
                    allowedUsers = allowedUsers
                        .Where(email => email.ToLower().Contains(searchQuery))
                        .ToList();
                }
                
                // Limit results for performance
                var searchResults = allowedUsers.Take(20).ToList();
                
                Console.WriteLine($"🔍 Search for '{query}' by {currentUserEmail}: {searchResults.Count} results");
                
                return Json(searchResults);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error searching users: {ex.Message}");
                return StatusCode(500, "Unable to search users");
            }
        }

        /// <summary>
        /// Upload file for sharing in chat
        /// Supports images, documents, and videos
        /// </summary>
        [HttpPost]
        [RequestSizeLimit(25_000_000)] // 25 MB limit
        public async Task<IActionResult> Upload(IFormFile file)
        {
            try
            {
                // Validate file
                if (file == null || file.Length == 0)
                {
                    return BadRequest("No file provided");
                }

                // Check file size (25 MB limit)
                if (file.Length > 25_000_000)
                {
                    return BadRequest("File too large. Maximum size is 25 MB");
                }

                // Validate file extension
                var fileExtension = Path.GetExtension(file.FileName).ToLowerInvariant();
                var allowedExtensions = new[] 
                { 
                    ".png", ".jpg", ".jpeg", ".gif", ".webp", // Images
                    ".pdf", ".doc", ".docx", ".txt", ".rtf",   // Documents
                    ".mp4", ".webm", ".mov", ".avi",           // Videos
                    ".mp3", ".wav", ".ogg"                     // Audio
                };

                if (!allowedExtensions.Contains(fileExtension))
                {
                    return BadRequest($"File type not allowed. Allowed types: {string.Join(", ", allowedExtensions)}");
                }

                // Generate unique filename
                var uniqueFileName = Guid.NewGuid().ToString("n") + fileExtension;
                var uploadsDirectory = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "docs");
                
                // Ensure uploads directory exists
                Directory.CreateDirectory(uploadsDirectory);
                
                var filePath = Path.Combine(uploadsDirectory, uniqueFileName);
                
                // Save file
                using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(fileStream);
                }
                
                // Generate public URL
                var publicUrl = $"https://{Request.Host}/docs/{uniqueFileName}";
                
                Console.WriteLine($"📁 File uploaded: {file.FileName} → {uniqueFileName} ({file.Length} bytes)");
                
                return Json(new { 
                    url = publicUrl,
                    filename = file.FileName,
                    size = file.Length,
                    type = file.ContentType
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error uploading file: {ex.Message}");
                return StatusCode(500, "File upload failed");
            }
        }

        /// <summary>
        /// Get user information for chat display
        /// </summary>
        [HttpGet]
        public IActionResult GetUserInfo(string email)
        {
            try
            {
                var currentUserEmail = User.Identity!.Name!;
                
                // Check if users can chat
                if (!CanUsersChat(currentUserEmail, email))
                {
                    return Forbid("You are not allowed to chat with this user");
                }

                var user = _database.Users.Find(email);
                if (user == null)
                {
                    return NotFound("User not found");
                }

                var userInfo = new
                {
                    email = user.Email,
                    name = user.Name,
                    role = user.Role,
                    isOnline = false, // TODO: Implement real-time online status
                    lastSeen = DateTime.UtcNow // TODO: Track last seen time
                };

                return Json(userInfo);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error getting user info: {ex.Message}");
                return StatusCode(500, "Unable to get user information");
            }
        }
    }
}