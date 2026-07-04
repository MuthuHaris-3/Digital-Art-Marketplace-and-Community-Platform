using Microsoft.AspNetCore.Mvc;
using heart.Models;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.SqlClient;
using System.Threading.Tasks;
using System;
using System.Linq;

namespace heart.Controllers
{
    public class MessageController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly heart.Services.NotificationService _notificationService;

        public MessageController(IConfiguration configuration, heart.Services.NotificationService notificationService)
        {
            _configuration = configuration;
            _notificationService = notificationService;
        }

        public IActionResult Index(int? userId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return RedirectToPage("/Login");

            ViewBag.DirectUserId = userId;
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> GetTotalUnreadCount()
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false });

            int currentUserId = int.Parse(currentUserIdClaim.Value);
            int count = 0;

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                var query = @"
                    SELECT COUNT(DISTINCT m.ConversationId)
                    FROM Messages m
                    INNER JOIN ConversationParticipants cp ON m.ConversationId = cp.ConversationId
                    WHERE cp.UserId = @UserId 
                    AND m.SenderId != @UserId 
                    AND m.IsRead = 0";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    count = (int)await cmd.ExecuteScalarAsync();
                }
            }

            return Json(new { success = true, count });
        }

        [HttpGet]
        public async Task<IActionResult> GetConversations(string folder = "Primary")
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false });

            int currentUserId = int.Parse(currentUserIdClaim.Value);
            var conversations = new List<ConversationViewModel>();

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                
                var query = @"
                    SELECT c.ConversationId, c.LastMessageAt, cp.Folder, cp.IsMuted,
                           (SELECT TOP 1 MessageText FROM Messages WHERE ConversationId = c.ConversationId ORDER BY CreatedAt DESC) as LastMessage,
                           u.UserId as OtherUserId, u.UserName as OtherUserName, u.ProfileImage as OtherProfileImage,
                           CASE WHEN EXISTS (
                               SELECT 1 FROM Messages m 
                               WHERE m.ConversationId = c.ConversationId 
                               AND m.SenderId != @UserId 
                               AND m.IsRead = 0
                           ) THEN 1 ELSE 0 END as IsUnread
                    FROM Conversations c
                    INNER JOIN ConversationParticipants cp ON c.ConversationId = cp.ConversationId
                    INNER JOIN ConversationParticipants cp2 ON c.ConversationId = cp2.ConversationId AND cp2.UserId != cp.UserId
                    INNER JOIN Users u ON cp2.UserId = u.UserId
                    WHERE cp.UserId = @UserId AND cp.Folder = @Folder
                    ORDER BY c.LastMessageAt DESC";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    cmd.Parameters.AddWithValue("@Folder", folder);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            conversations.Add(new ConversationViewModel
                            {
                                ConversationId = (int)reader["ConversationId"],
                                OtherUserId = (int)reader["OtherUserId"],
                                OtherUserName = reader["OtherUserName"].ToString(),
                                OtherProfileImage = reader["OtherProfileImage"] != DBNull.Value ? reader["OtherProfileImage"].ToString() : "",
                                LastMessage = reader["LastMessage"] != DBNull.Value ? reader["LastMessage"].ToString() : "Shared a post",
                                LastMessageAt = (DateTime)reader["LastMessageAt"],
                                IsUnread = (int)reader["IsUnread"] == 1
                            });
                        }
                    }
                }
            }

            return Json(new { success = true, conversations });
        }

        [HttpGet]
        public async Task<IActionResult> GetMessages(int conversationId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false });

            int currentUserId = int.Parse(currentUserIdClaim.Value);
            var messages = new List<MessageViewModel>();

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                var query = @"
                    SELECT m.MessageId, m.SenderId, m.MessageText, m.PostId, m.CreatedAt, m.IsRead,
                           p.Title as PostTitle, p.ImageUrl as PostImageUrl, p.PostType
                    FROM Messages m
                    LEFT JOIN Posts p ON m.PostId = p.PostId
                    WHERE m.ConversationId = @ConversationId
                    ORDER BY m.CreatedAt ASC";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@ConversationId", conversationId);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            messages.Add(new MessageViewModel
                            {
                                MessageId = (int)reader["MessageId"],
                                SenderId = (int)reader["SenderId"],
                                MessageText = reader["MessageText"] != DBNull.Value ? reader["MessageText"].ToString() : null,
                                PostId = reader["PostId"] != DBNull.Value ? (int?)reader["PostId"] : null,
                                PostTitle = reader["PostTitle"] != DBNull.Value ? reader["PostTitle"].ToString() : null,
                                PostImageUrl = reader["PostImageUrl"] != DBNull.Value ? reader["PostImageUrl"].ToString() : null,
                                PostType = reader["PostType"] != DBNull.Value ? reader["PostType"].ToString() : null,
                                CreatedAt = (DateTime)reader["CreatedAt"],
                                IsMine = (int)reader["SenderId"] == currentUserId,
                                IsRead = (bool)reader["IsRead"]
                            });
                        }
                    }
                }
            }

            return Json(new { success = true, messages });
        }

        [HttpPost]
        public async Task<IActionResult> MarkAsRead(int conversationId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                var query = "UPDATE Messages SET IsRead = 1 WHERE ConversationId = @ConversationId AND SenderId != @UserId AND IsRead = 0";
                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@ConversationId", conversationId);
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> SendMessage([FromBody] SendMessageModel model)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // If conversation doesn't exist between these two, create it
                if (model.ConversationId == 0 && model.ReceiverId > 0)
                {
                    model.ConversationId = await GetOrCreateConversation(currentUserId, model.ReceiverId, connection);
                }

                var query = "INSERT INTO Messages (ConversationId, SenderId, MessageText, PostId) VALUES (@ConversationId, @SenderId, @MessageText, @PostId); SELECT SCOPE_IDENTITY();";
                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@ConversationId", model.ConversationId);
                    cmd.Parameters.AddWithValue("@SenderId", currentUserId);
                    cmd.Parameters.AddWithValue("@MessageText", (object)model.MessageText ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@PostId", (object)model.PostId ?? DBNull.Value);

                    var messageId = await cmd.ExecuteScalarAsync();

                    // Update last message time in conversation
                    var updateConversationQuery = "UPDATE Conversations SET LastMessageAt = GETDATE() WHERE ConversationId = @ConversationId";
                    using (var updateCmd = new SqlCommand(updateConversationQuery, connection))
                    {
                        updateCmd.Parameters.AddWithValue("@ConversationId", model.ConversationId);
                        await updateCmd.ExecuteNonQueryAsync();
                    }

                    // Notification: You have a new message
                    int receiverId = model.ReceiverId;
                    if (receiverId == 0)
                    {
                        // Find the other participant in the conversation
                        var otherParticipantQuery = "SELECT UserId FROM ConversationParticipants WHERE ConversationId = @ConversationId AND UserId != @CurrentUserId";
                        using (var otherCmd = new SqlCommand(otherParticipantQuery, connection))
                        {
                            otherCmd.Parameters.AddWithValue("@ConversationId", model.ConversationId);
                            otherCmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                            var result = await otherCmd.ExecuteScalarAsync();
                            if (result != null) receiverId = (int)result;
                        }
                    }

                    if (receiverId > 0)
                    {
                        // Check if this conversation is in the receiver's 'Requests' folder
                        string receiverFolder = "Primary";
                        var folderQuery = "SELECT Folder FROM ConversationParticipants WHERE ConversationId = @ConversationId AND UserId = @ReceiverId";
                        using (var folderCmd = new SqlCommand(folderQuery, connection))
                        {
                            folderCmd.Parameters.AddWithValue("@ConversationId", model.ConversationId);
                            folderCmd.Parameters.AddWithValue("@ReceiverId", receiverId);
                            var folderResult = await folderCmd.ExecuteScalarAsync();
                            if (folderResult != null)
                            {
                                receiverFolder = folderResult.ToString();
                            }
                        }

                        string notifyMessage = receiverFolder == "Requests" 
                            ? $"{User.Identity.Name} sent you a message request" 
                            : $"{User.Identity.Name} sent you a message";

                        string notifyLink = $"/Message?userId={currentUserId}";

                        await _notificationService.AddNotificationAsync(receiverId, "Message", notifyMessage, notifyLink, currentUserId);
                    }

                    return Json(new { success = true, messageId });
                }
            }
        }

        private async Task<int> GetOrCreateConversation(int userId1, int userId2, SqlConnection connection)
        {
            var findQuery = @"
                SELECT cp1.ConversationId 
                FROM ConversationParticipants cp1
                INNER JOIN ConversationParticipants cp2 ON cp1.ConversationId = cp2.ConversationId
                INNER JOIN Conversations c ON cp1.ConversationId = c.ConversationId
                WHERE cp1.UserId = @UserId1 AND cp2.UserId = @UserId2 AND c.IsGroup = 0";

            using (var cmd = new SqlCommand(findQuery, connection))
            {
                cmd.Parameters.AddWithValue("@UserId1", userId1);
                cmd.Parameters.AddWithValue("@UserId2", userId2);
                var result = await cmd.ExecuteScalarAsync();
                if (result != null) return (int)result;
            }

            // Check receiver's message settings
            string allowMessagesFrom = "Everyone";
            using (var cmd = new SqlCommand("SELECT AllowMessagesFrom FROM Users WHERE UserId = @UserId", connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId2);
                var result = await cmd.ExecuteScalarAsync();
                if (result != null) allowMessagesFrom = result.ToString();
            }

            if (allowMessagesFrom == "NoOne") throw new Exception("This user has disabled direct messages.");
            
            if (allowMessagesFrom == "Following")
            {
                // Check if receiver (userId2) follows sender (userId1)
                using (var cmd = new SqlCommand("SELECT COUNT(*) FROM Follows WHERE FollowerId = @UserId2 AND FollowingId = @UserId1", connection))
                {
                    cmd.Parameters.AddWithValue("@UserId1", userId1);
                    cmd.Parameters.AddWithValue("@UserId2", userId2);
                    int isFollowing = (int)await cmd.ExecuteScalarAsync();
                    if (isFollowing == 0) throw new Exception("This user only allows messages from people they follow.");
                }
            }

            // Create new conversation
            var insertQuery = "INSERT INTO Conversations (IsGroup) VALUES (0); SELECT SCOPE_IDENTITY();";
            int conversationId;
            using (var cmd = new SqlCommand(insertQuery, connection))
            {
                conversationId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            }

            // Add participants
            var participantQuery = "INSERT INTO ConversationParticipants (ConversationId, UserId, Folder) VALUES (@ConversationId, @UserId, @Folder)";
            
            // For sender, folder is Primary
            using (var cmd = new SqlCommand(participantQuery, connection))
            {
                cmd.Parameters.AddWithValue("@ConversationId", conversationId);
                cmd.Parameters.AddWithValue("@UserId", userId1);
                cmd.Parameters.AddWithValue("@Folder", "Primary");
                await cmd.ExecuteNonQueryAsync();
            }

            // For receiver, check if they follow the sender
            string receiverFolder = "Primary";
            using (var cmd = new SqlCommand("SELECT COUNT(*) FROM Follows WHERE FollowerId = @UserId2 AND FollowingId = @UserId1", connection))
            {
                cmd.Parameters.AddWithValue("@UserId1", userId1);
                cmd.Parameters.AddWithValue("@UserId2", userId2);
                int receiverFollowsSender = (int)await cmd.ExecuteScalarAsync();
                if (receiverFollowsSender == 0) receiverFolder = "Requests";
            }

            using (var cmd = new SqlCommand(participantQuery, connection))
            {
                cmd.Parameters.AddWithValue("@ConversationId", conversationId);
                cmd.Parameters.AddWithValue("@UserId", userId2);
                cmd.Parameters.AddWithValue("@Folder", receiverFolder);
                await cmd.ExecuteNonQueryAsync();
            }

            return conversationId;
        }

        [HttpGet]
        public async Task<IActionResult> GetInteractedUsers()
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false });

            int currentUserId = int.Parse(currentUserIdClaim.Value);
            var users = new List<UserShortViewModel>();

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Get users you follow or who follow you or you have messaged
                var query = @"
                    SELECT DISTINCT u.UserId, u.UserName, u.ProfileImage
                    FROM Users u
                    WHERE u.UserId != @UserId AND (
                        EXISTS (SELECT 1 FROM Follows WHERE (FollowerId = @UserId AND FollowingId = u.UserId) OR (FollowerId = u.UserId AND FollowingId = @UserId))
                        OR EXISTS (SELECT 1 FROM Conversations c 
                                   INNER JOIN ConversationParticipants cp1 ON c.ConversationId = cp1.ConversationId
                                   INNER JOIN ConversationParticipants cp2 ON c.ConversationId = cp2.ConversationId
                                   WHERE cp1.UserId = @UserId AND cp2.UserId = u.UserId)
                    )";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            users.Add(new UserShortViewModel
                            {
                                UserId = (int)reader["UserId"],
                                UserName = reader["UserName"].ToString(),
                                ProfileImage = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : ""
                            });
                        }
                    }
                }
            }

            return Json(new { success = true, users });
        }

        [HttpGet]
        public async Task<IActionResult> GetUserInfo(int userId)
        {
            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                var query = "SELECT UserId, UserName, ProfileImage FROM Users WHERE UserId = @UserId";
                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            return Json(new { 
                                success = true, 
                                user = new {
                                    userId = (int)reader["UserId"],
                                    userName = reader["UserName"].ToString(),
                                    profileImage = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : ""
                                }
                            });
                        }
                    }
                }
            }
            return Json(new { success = false });
        }

        [HttpPost]
        public async Task<IActionResult> MoveConversation(int conversationId, string folder)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                var query = "UPDATE ConversationParticipants SET Folder = @Folder WHERE ConversationId = @ConversationId AND UserId = @UserId";
                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@Folder", folder);
                    cmd.Parameters.AddWithValue("@ConversationId", conversationId);
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> DeleteConversation(int conversationId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                
                // For 'Delete', we just remove the participant's record in Instagram-like behavior (or hide it)
                // Here we remove the participant entry for this user.
                var query = "DELETE FROM ConversationParticipants WHERE ConversationId = @ConversationId AND UserId = @UserId";
                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@ConversationId", conversationId);
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // If no participants left, delete messages and conversation
                var checkQuery = "SELECT COUNT(*) FROM ConversationParticipants WHERE ConversationId = @ConversationId";
                int count = 0;
                using (var cmd = new SqlCommand(checkQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@ConversationId", conversationId);
                    count = (int)await cmd.ExecuteScalarAsync();
                }

                if (count == 0)
                {
                    using (var cmd = new SqlCommand("DELETE FROM Messages WHERE ConversationId = @ConversationId", connection))
                    {
                        cmd.Parameters.AddWithValue("@ConversationId", conversationId);
                        await cmd.ExecuteNonQueryAsync();
                    }
                    using (var cmd = new SqlCommand("DELETE FROM Conversations WHERE ConversationId = @ConversationId", connection))
                    {
                        cmd.Parameters.AddWithValue("@ConversationId", conversationId);
                        await cmd.ExecuteNonQueryAsync();
                    }
                }
            }
            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> ToggleBlockUser(int targetUserId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                var checkQuery = "SELECT COUNT(*) FROM Blocks WHERE BlockerId = @BlockerId AND BlockedId = @BlockedId";
                int isBlocked = 0;
                using (var cmd = new SqlCommand(checkQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@BlockerId", currentUserId);
                    cmd.Parameters.AddWithValue("@BlockedId", targetUserId);
                    isBlocked = (int)await cmd.ExecuteScalarAsync();
                }

                if (isBlocked > 0)
                {
                    var unblockQuery = "DELETE FROM Blocks WHERE BlockerId = @BlockerId AND BlockedId = @BlockedId";
                    using (var cmd = new SqlCommand(unblockQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@BlockerId", currentUserId);
                        cmd.Parameters.AddWithValue("@BlockedId", targetUserId);
                        await cmd.ExecuteNonQueryAsync();
                    }
                    return Json(new { success = true, blocked = false });
                }
                else
                {
                    var blockQuery = "INSERT INTO Blocks (BlockerId, BlockedId) VALUES (@BlockerId, @BlockedId)";
                    using (var cmd = new SqlCommand(blockQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@BlockerId", currentUserId);
                        cmd.Parameters.AddWithValue("@BlockedId", targetUserId);
                        await cmd.ExecuteNonQueryAsync();
                    }
                    return Json(new { success = true, blocked = true });
                }
            }
        }
    }

    public class ConversationViewModel
    {
        public int ConversationId { get; set; }
        public int OtherUserId { get; set; }
        public string OtherUserName { get; set; }
        public string OtherProfileImage { get; set; }
        public string LastMessage { get; set; }
        public DateTime LastMessageAt { get; set; }
        public bool IsUnread { get; set; }
    }

    public class MessageViewModel
    {
        public int MessageId { get; set; }
        public int SenderId { get; set; }
        public string MessageText { get; set; }
        public int? PostId { get; set; }
        public string PostTitle { get; set; }
        public string PostImageUrl { get; set; }
        public string PostType { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool IsMine { get; set; }
        public bool IsRead { get; set; }
    }

    public class SendMessageModel
    {
        public int ConversationId { get; set; }
        public int ReceiverId { get; set; }
        public string MessageText { get; set; }
        public int? PostId { get; set; }
    }

    public class UserShortViewModel
    {
        public int UserId { get; set; }
        public string UserName { get; set; }
        public string ProfileImage { get; set; }
    }
}
