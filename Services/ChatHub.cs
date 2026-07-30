using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Threading.Tasks;

namespace Demo.Services
{
    /// <summary>
    /// Real-time chat hub using SignalR for instant messaging
    /// Handles user connections, message sending, and real-time communication
    /// </summary>
    [Authorize] // Require signed-in users for chat functionality
    public class ChatHub : Hub
    {
        private readonly DB _database;
        private static readonly Dictionary<string, string> _userConnections = new(); // Track user connections

        public ChatHub(DB database) 
        { 
            _database = database; 
        }

        /// <summary>
        /// Called when a user connects to the chat hub
        /// Adds user to their personal group and notifies others of their online status
        /// </summary>
        public override async Task OnConnectedAsync()
        {
            try
            {
                var currentUserEmail = Context.User?.Identity?.Name;
                
                if (!string.IsNullOrEmpty(currentUserEmail))
                {
                    // Add user to their personal group for receiving messages
                    await Groups.AddToGroupAsync(Context.ConnectionId, currentUserEmail);
                    
                    // Track user connection
                    _userConnections[currentUserEmail] = Context.ConnectionId;
                    
                    // Notify other users that this user is now online
                    await NotifyUserStatusChange(currentUserEmail, true);
                    
                    Console.WriteLine($"✅ User {currentUserEmail} connected with connection ID {Context.ConnectionId}");
                }
                else
                {
                    Console.WriteLine($"❌ Anonymous connection attempt with ID {Context.ConnectionId}");
                }
                
                await base.OnConnectedAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error in OnConnectedAsync: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Called when a user disconnects from the chat hub
        /// Removes user from their group and notifies others of their offline status
        /// </summary>
        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            try
            {
                var currentUserEmail = Context.User?.Identity?.Name;
                
                if (!string.IsNullOrEmpty(currentUserEmail))
                {
                    // Remove user from their personal group
                    await Groups.RemoveFromGroupAsync(Context.ConnectionId, currentUserEmail);
                    
                    // Remove user connection tracking
                    _userConnections.Remove(currentUserEmail);
                    
                    // Notify other users that this user is now offline
                    await NotifyUserStatusChange(currentUserEmail, false);
                    
                    Console.WriteLine($"👋 User {currentUserEmail} disconnected. Connection ID: {Context.ConnectionId}");
                }
                
                await base.OnDisconnectedAsync(exception);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error in OnDisconnectedAsync: {ex.Message}");
            }
        }

        /// <summary>
        /// Helper method to notify other users about a user's online/offline status
        /// </summary>
        private async Task NotifyUserStatusChange(string userEmail, bool isOnline)
        {
            try
            {
                // Get all users that can chat with this user
                var contacts = GetUserContacts(userEmail);
                
                foreach (var contact in contacts)
                {
                    await Clients.Group(contact).SendAsync("UserStatusChanged", userEmail, isOnline);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error notifying user status change: {ex.Message}");
            }
        }

        /// <summary>
        /// Get list of users that the specified user can chat with
        /// </summary>
        private List<string> GetUserContacts(string userEmail)
        {
            try
            {
                var user = _database.Users.Find(userEmail);
                if (user == null) return new List<string>();

                var userRole = user.Role;
                var contacts = new List<string>();

                if (userRole == nameof(Admin))
                {
                    // Admin can chat with everyone except other admins
                    // Use ToList() first to evaluate in memory since Role is a computed property
                    contacts = _database.Users
                                             .ToList()
                                             .Where(u => u.Email != userEmail && u.Role != nameof(Admin))
                                             .Select(u => u.Email)
                                             .ToList();
                }
                else if (userRole == nameof(Employer))
                {
                    // Employer can chat with admins and applicants of their jobs
                    var applicants = _database.Applications
                        .Where(a => _database.Jobs.Any(j => j.Id == a.JobId && j.EmployerEmail == userEmail))
                        .Select(a => a.JobSeekerEmail);
                    
                    // Use ToList() first to evaluate in memory since Role is a computed property
                    var memberAdminEmails = _database.Users
                                              .ToList()
                                              .Where(u => u.Role == nameof(Admin))
                                              .Select(u => u.Email)
                                              .ToList();
                                              
                    contacts = memberAdminEmails
                                              .Union(applicants)
                                              .Distinct()
                                              .ToList();
                }
                else if (userRole == nameof(Member))
                {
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
                                              .ToList();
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
        /// Check if two users are allowed to chat with each other based on their roles and relationships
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
                var isRecipientAdmin = users.Any(u => u.Email == recipientEmail && u.Role == nameof(Admin));

                // Employer can chat with admins or applicants of their jobs
                if (senderRole == nameof(Employer))
                {
                    return isRecipientAdmin ||
                           _database.Applications.Any(a => a.JobSeekerEmail == recipientEmail && 
                                                          _database.Jobs.Any(j => j.Id == a.JobId && j.EmployerEmail == senderEmail));
                }

                // Member can chat with admins or employers they've applied to
                if (senderRole == nameof(Member))
                {
                    return isRecipientAdmin ||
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
        /// Send a message to another user
        /// Includes validation, persistence, and real-time delivery
        /// </summary>
        public async Task SendMessage(string recipientEmail, string messageText)
        {
            try
            {
                var senderEmail = Context.User!.Identity!.Name!;
                
                // Validate input
                if (string.IsNullOrWhiteSpace(recipientEmail) || string.IsNullOrWhiteSpace(messageText))
                {
                    await Clients.Caller.SendAsync("ErrorMessage", "Invalid message data");
                    return;
                }

                // Check if users can chat
                if (!CanUsersChat(senderEmail, recipientEmail))
                {
                    Console.WriteLine($"🚫 Message blocked: {senderEmail} cannot chat with {recipientEmail}");
                    await Clients.Caller.SendAsync("ErrorMessage", "You are not allowed to chat with this user");
                    return;
                }

                // Create and save message to database
                var chatMessage = new ChatMessage 
                { 
                    From = senderEmail, 
                    To = recipientEmail, 
                    Text = messageText.Trim(),
                    SentAt = DateTime.UtcNow
                };
                
                _database.ChatMessages.Add(chatMessage);
                await _database.SaveChangesAsync();
                
                // Format timestamp for display
                var formattedTimestamp = chatMessage.SentAt.ToLocalTime().ToString("dd/MM/yyyy h:mm tt");
                
                Console.WriteLine($"📤 Message sent: {senderEmail} → {recipientEmail} (ID: {chatMessage.Id})");
                
                // Send message to recipient
                await Clients.Group(recipientEmail).SendAsync("ReceiveMessage", senderEmail, messageText, formattedTimestamp, chatMessage.Id);
                
                // Send confirmation back to sender
                await Clients.Caller.SendAsync("ReceiveMessage", senderEmail, messageText, formattedTimestamp, chatMessage.Id);
                
                // Notify recipient if they're online
                if (_userConnections.ContainsKey(recipientEmail))
                {
                    await Clients.Group(recipientEmail).SendAsync("MessageNotification", senderEmail, messageText);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error sending message: {ex.Message}");
                await Clients.Caller.SendAsync("ErrorMessage", "Failed to send message. Please try again.");
            }
        }

        /// <summary>
        /// Delete a message for everyone (only sender can do this)
        /// </summary>
        public async Task DeleteMessage(int messageId)
        {
            try
            {
                var currentUserEmail = Context.User!.Identity!.Name!;
                var message = await _database.ChatMessages.FindAsync(messageId);
                
                if (message == null)
                {
                    await Clients.Caller.SendAsync("ErrorMessage", "Message not found");
                    return;
                }
                
                // Only the sender can delete the message for everyone
                if (message.From != currentUserEmail)
                {
                    await Clients.Caller.SendAsync("ErrorMessage", "You can only delete your own messages");
                    return;
                }
                
                // Remove message from database
                _database.ChatMessages.Remove(message);
                await _database.SaveChangesAsync();
                
                Console.WriteLine($"🗑️ Message {messageId} deleted by {currentUserEmail}");
                
                // Notify both sender and recipient that message was deleted
                await Clients.Group(message.To).SendAsync("MessageDeleted", messageId);
                await Clients.Caller.SendAsync("MessageDeleted", messageId);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error deleting message: {ex.Message}");
                await Clients.Caller.SendAsync("ErrorMessage", "Failed to delete message");
            }
        }

        /// <summary>
        /// Hide a message for the current user only (doesn't delete for others)
        /// </summary>
        public async Task HideMessage(int messageId)
        {
            try
            {
                var currentUserEmail = Context.User!.Identity!.Name!;
                
                // Check if message is already hidden for this user
                var existingHide = _database.ChatHides
                    .FirstOrDefault(h => h.MessageId == messageId && h.UserEmail == currentUserEmail);
                
                if (existingHide == null)
                {
                    // Add hide record for this user
                    var hideRecord = new ChatHide 
                    { 
                        MessageId = messageId, 
                        UserEmail = currentUserEmail 
                    };
                    
                    _database.ChatHides.Add(hideRecord);
                    await _database.SaveChangesAsync();
                    
                    Console.WriteLine($"👁️ Message {messageId} hidden for user {currentUserEmail}");
                }
                
                // Remove message from current user's view
                await Clients.Caller.SendAsync("MessageDeleted", messageId);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error hiding message: {ex.Message}");
                await Clients.Caller.SendAsync("ErrorMessage", "Failed to hide message");
            }
        }

        /// <summary>
        /// Broadcast typing indicator to the recipient
        /// </summary>
        public async Task BroadcastTyping(string recipientEmail)
        {
            try
            {
                var senderEmail = Context.User!.Identity!.Name;
                
                if (string.IsNullOrEmpty(senderEmail) || string.IsNullOrEmpty(recipientEmail))
                {
                    return;
                }
                
                // Check if users can chat before sending typing indicator
                if (CanUsersChat(senderEmail, recipientEmail))
                {
                    await Clients.Group(recipientEmail).SendAsync("UserTyping", senderEmail);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error broadcasting typing indicator: {ex.Message}");
            }
        }

        /// <summary>
        /// Mark a message as read by the current user
        /// </summary>
        public async Task MarkMessageAsRead(int messageId)
        {
            try
            {
                var currentUserEmail = Context.User!.Identity!.Name!;
                var message = await _database.ChatMessages.FindAsync(messageId);
                
                if (message == null || message.To != currentUserEmail)
                {
                    return; // Message doesn't exist or doesn't belong to current user
                }
                
                // Notify sender that their message was read
                await Clients.Group(message.From).SendAsync("MessageRead", messageId, currentUserEmail);
                
                Console.WriteLine($"✅ Message {messageId} marked as read by {currentUserEmail}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error marking message as read: {ex.Message}");
            }
        }

        /// <summary>
        /// Get online status of a user
        /// </summary>
        public Task<bool> IsUserOnline(string userEmail)
        {
            return Task.FromResult(_userConnections.ContainsKey(userEmail));
        }
    }
}