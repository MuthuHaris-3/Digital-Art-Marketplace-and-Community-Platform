using Microsoft.AspNetCore.Mvc;
using heart.Models;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.SqlClient;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authentication;
using System.Linq;
using System;
using System.ComponentModel.DataAnnotations;

namespace heart.Controllers
{
    public class ProfileController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly heart.Services.NotificationService _notificationService;

        public ProfileController(IConfiguration configuration, heart.Services.NotificationService notificationService)
        {
            _configuration = configuration;
            _notificationService = notificationService;
        }

        public async Task<IActionResult> Index([FromQuery] int? userId)
        {
            // Get Current User ID from Claims (if logged in)
            var currentUserIdClaim = User.FindFirst("UserId");
            int? currentUserId = currentUserIdClaim != null ? int.Parse(currentUserIdClaim.Value) : (int?)null;
            bool isCurrentUserAdmin = User.IsInRole("Admin") || User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Admin";

            // If Admin views their own profile — route to a dedicated ADMIN PROFILE page.
            // Note: Admin UserId claim is stored as NEGATIVE to prevent ID collision with Users table.
            if (userId == null && isCurrentUserAdmin && currentUserId.HasValue)
            {
                int realAdminId = Math.Abs(currentUserId.Value);
                var adminModel = new AdminProfileViewModel();

                using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
                {
                    await connection.OpenAsync();

                    // Admin identity
                    var adminQuery = "SELECT FullName, Email FROM Admins WHERE AdminId = @AdminId";
                    using (var cmd = new SqlCommand(adminQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@AdminId", realAdminId);
                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            if (reader.Read())
                            {
                                adminModel.FullName = reader["FullName"].ToString();
                                adminModel.Email = reader["Email"].ToString();
                                adminModel.UserName = adminModel.Email.Split('@')[0];
                                var profileImgClaim = User.FindFirst("ProfileImage")?.Value;
                                adminModel.ProfileImage = !string.IsNullOrEmpty(profileImgClaim) ? profileImgClaim : heart.Helpers.ProfileHelper.DefaultNeutral;
                            }
                        }
                    }

                    // System stats
                    using (var cmd = new SqlCommand("SELECT COUNT(*) FROM Users WHERE IsActive = 1", connection))
                        adminModel.ActiveUserCount = (int)await cmd.ExecuteScalarAsync();

                    using (var cmd = new SqlCommand("SELECT COUNT(*) FROM Users", connection))
                        adminModel.TotalUserCount = (int)await cmd.ExecuteScalarAsync();

                    using (var cmd = new SqlCommand("SELECT COUNT(*) FROM Posts", connection))
                        adminModel.TotalPostCount = (int)await cmd.ExecuteScalarAsync();

                    using (var cmd = new SqlCommand("SELECT COUNT(*) FROM Orders", connection))
                        adminModel.TotalOrderCount = (int)await cmd.ExecuteScalarAsync();

                    decimal orderRevenue = 0;
                    using (var cmd = new SqlCommand("SELECT ISNULL(SUM(Amount),0) FROM Orders", connection))
                        orderRevenue = (decimal)await cmd.ExecuteScalarAsync();

                    decimal adRevenue = 0;
                    using (var cmd = new SqlCommand("SELECT ISNULL(SUM(CAST(ViewCount AS DECIMAL(18,2))), 0) * 0.1 FROM Posts", connection))
                        adRevenue = (decimal)await cmd.ExecuteScalarAsync();

                    adminModel.TotalRevenue = orderRevenue + adRevenue;

                    using (var cmd = new SqlCommand("SELECT COUNT(*) FROM Notifications WHERE IsRead = 0 AND Type != 'SystemAlert'", connection))
                        adminModel.UnreadNotifications = (int)await cmd.ExecuteScalarAsync();
                }

                return View("AdminProfile", adminModel);
            }
            
            // Determine which profile to show for Users
            // If no userId provided, it means "My Profile". This REQUIRES login.
            if (userId == null)
            {
                if (currentUserId == null) return RedirectToPage("/Login");
                userId = currentUserId;
            }

            int profileUserId = userId.Value;
            // Admins looking at Users are NEVER viewing their own profile, since their ID space conflicts
            bool isOwnProfile = (!isCurrentUserAdmin && currentUserId != null && profileUserId == currentUserId);

            var model = new UserProfileViewModel
            {
                ProfileUserId = profileUserId,
                IsOwnProfile = isOwnProfile
            };

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                
                // Get User Info
                var userQuery = "SELECT UserName, FullName, Role, Bio, WebsiteLink, InstagramUrl, FacebookUrl, YoutubeUrl, ProfileImage, AllowMessagesFrom, ShowReadReceipts, Gender FROM Users WHERE UserId = @UserId";
                using (var cmd = new SqlCommand(userQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", profileUserId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            string userName = reader["UserName"].ToString();
                            string fullNameFromDb = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString() : "";
                            
                            // User Name is the unique identifier (usually email or handle)
                            model.UserName = userName;

                            // Full Name is for display
                            model.FullName = !string.IsNullOrEmpty(fullNameFromDb) ? fullNameFromDb : userName.Split('@')[0];
                            model.Role = reader["Role"].ToString();
                            model.Bio = reader["Bio"] != DBNull.Value ? reader["Bio"].ToString() : "";
                            model.WebsiteLink = reader["WebsiteLink"] != DBNull.Value ? reader["WebsiteLink"].ToString() : "";
                            model.InstagramUrl = reader["InstagramUrl"] != DBNull.Value ? reader["InstagramUrl"].ToString() : "";
                            model.FacebookUrl = reader["FacebookUrl"] != DBNull.Value ? reader["FacebookUrl"].ToString() : "";
                            model.YoutubeUrl = reader["YoutubeUrl"] != DBNull.Value ? reader["YoutubeUrl"].ToString() : "";
                            string gender = reader["Gender"] != DBNull.Value ? reader["Gender"].ToString() : "";
                            string profileImg = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : "";
                            model.ProfileImage = !string.IsNullOrEmpty(profileImg) ? profileImg : heart.Helpers.ProfileHelper.GetDefaultProfileImage(gender);
                            model.AllowMessagesFrom = reader["AllowMessagesFrom"] != DBNull.Value ? reader["AllowMessagesFrom"].ToString() : "Everyone";
                            model.ShowReadReceipts = reader["ShowReadReceipts"] != DBNull.Value ? (bool)reader["ShowReadReceipts"] : true;
                        }
                        else
                        {
                            return NotFound("User not found");
                        }
                    }
                }

                // Get Follower Count
                var followerQuery = "SELECT COUNT(*) FROM Follows WHERE FollowingId = @UserId";
                using (var cmd = new SqlCommand(followerQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", profileUserId);
                    model.Followers = (int)await cmd.ExecuteScalarAsync();
                }

                // Get Following Count
                var followingQuery = "SELECT COUNT(*) FROM Follows WHERE FollowerId = @UserId";
                using (var cmd = new SqlCommand(followingQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", profileUserId);
                    model.Following = (int)await cmd.ExecuteScalarAsync();
                }

                // Get Post Count
                var postCountQuery = "SELECT COUNT(*) FROM Posts WHERE UserId = @UserId";
                using (var cmd = new SqlCommand(postCountQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", profileUserId);
                    model.PostCount = (int)await cmd.ExecuteScalarAsync();
                }

                // Check if current user is following this profile
                if (!isOwnProfile && currentUserId.HasValue)
                {
                    var followCheckQuery = "SELECT COUNT(*) FROM Follows WHERE FollowerId = @CurrentUserId AND FollowingId = @ProfileUserId";
                    using (var cmd = new SqlCommand(followCheckQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId.Value);
                        cmd.Parameters.AddWithValue("@ProfileUserId", profileUserId);
                        model.IsFollowing = (int)await cmd.ExecuteScalarAsync() > 0;
                    }
                }

                // Check if user is monetized (for verified badge)
                model.IsMonetized = false; // Artist role removed


                // Admins viewing a user's profile should NEVER be linked to post like/save state.
                // Pass 0 as the viewer ID so no posts are shown as liked or saved by the admin.
                int viewerIdForPosts = isCurrentUserAdmin ? 0 : (currentUserId ?? 0);

                // Get All Posts for the main tab
                model.Posts = await GetUserPosts(connection, profileUserId, viewerIdForPosts, null);
                
                // Get Reels (Match Instagram by showing ALL video content in the Reels tab)
                model.Reels = model.Posts.Where(p => !string.IsNullOrEmpty(p.VideoUrl) || p.PostType == "Reel" || p.PostType == "Video" || p.PostType == "Tutorial").ToList();
 
                // Get Videos (Empty as they are now in Reels)
                model.Videos = new List<Post>();
                
                // Get Mentions
                model.Mentions = await GetMentionedPosts(connection, profileUserId, viewerIdForPosts);

                // Get Saved Posts (only for own profile)
                if (isOwnProfile)
                {
                    model.SavedPosts = await GetSavedPosts(connection, profileUserId, viewerIdForPosts);
                }
                else
                {
                    model.SavedPosts = new List<Post>();
                }

                // Check if user has active stories
                var storyQuery = "SELECT COUNT(*) FROM Stories WHERE UserId = @UserId AND ExpiresAt > GETDATE()";
                using (var cmd = new SqlCommand(storyQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", profileUserId);
                    model.HasActiveStories = (int)await cmd.ExecuteScalarAsync() > 0;
                }
            }

            return View(model);
        }

        private async Task<List<Post>> GetUserPosts(SqlConnection connection, int userId, int currentUserId, string postType)
        {
            var posts = new List<Post>();
            var query = @"
                SELECT p.PostId, p.Title, p.Description, p.ImageUrl, p.VideoUrl, p.PostType, 
                       p.Category, p.SubCategory, p.Price, p.IsSold, p.StockQuantity, p.LikesCount, p.CommentsCount, p.CreatedAt,
                       u.UserName as ArtistName, u.ProfileImage as ArtistProfileImage,
                       (SELECT ISNULL(SUM(Quantity), 0) FROM Orders WHERE ItemId = p.PostId) as SoldCount,
                       CASE WHEN l.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLiked,
                       CASE WHEN sp.SavedPostId IS NOT NULL THEN 1 ELSE 0 END as IsSaved
                FROM Posts p
                INNER JOIN Users u ON p.UserId = u.UserId
                LEFT JOIN Likes l ON p.PostId = l.PostId AND l.UserId = @CurrentUserId
                LEFT JOIN SavedPosts sp ON p.PostId = sp.PostId AND sp.UserId = @CurrentUserId
                WHERE p.UserId = @UserId AND (@PostType IS NULL OR p.PostType = @PostType)
                ORDER BY p.CreatedAt DESC";

            using (var cmd = new SqlCommand(query, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId);
                cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                cmd.Parameters.AddWithValue("@PostType", (object)postType ?? DBNull.Value);
                
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (reader.Read())
                    {
                        posts.Add(new Post
                        {
                            PostId = (int)reader["PostId"],
                            Title = reader["Title"].ToString(),
                            Description = reader["Description"] != DBNull.Value ? reader["Description"].ToString() : "",
                            ImageUrl = reader["ImageUrl"] != DBNull.Value ? reader["ImageUrl"].ToString() : "",
                            VideoUrl = reader["VideoUrl"] != DBNull.Value ? reader["VideoUrl"].ToString() : "",
                            PostType = reader["PostType"].ToString(),
                            Category = reader["Category"] != DBNull.Value ? reader["Category"].ToString() : "",
                            SubCategory = reader["SubCategory"] != DBNull.Value ? reader["SubCategory"].ToString() : "",
                            Price = reader["Price"] != DBNull.Value ? (decimal)reader["Price"] : 0,
                            IsSold = (bool)reader["IsSold"],
                            StockQuantity = reader["StockQuantity"] != DBNull.Value ? (int)reader["StockQuantity"] : 0,
                            SoldCount = reader["SoldCount"] != DBNull.Value ? (int)reader["SoldCount"] : 0,
                            LikesCount = (int)reader["LikesCount"],
                            CommentsCount = (int)reader["CommentsCount"],
                            CreatedAt = (DateTime)reader["CreatedAt"],
                            ArtistName = reader["ArtistName"].ToString(),
                            ArtistProfileImage = reader["ArtistProfileImage"] != DBNull.Value ? reader["ArtistProfileImage"].ToString() : "",
                            IsLiked = (int)reader["IsLiked"] == 1,
                            IsSaved = (int)reader["IsSaved"] == 1
                        });
                    }
                }
            }

            return posts;
        }

        private async Task<List<Post>> GetMentionedPosts(SqlConnection connection, int userId, int currentUserId)
        {
            var posts = new List<Post>();
            var query = @"
                SELECT p.PostId, p.Title, p.Description, p.ImageUrl, p.VideoUrl, p.PostType, 
                       p.Category, p.SubCategory, p.Price, p.IsSold, p.StockQuantity, p.LikesCount, p.CommentsCount, p.CreatedAt,
                       u.UserName as ArtistName, u.ProfileImage as ArtistProfileImage,
                       (SELECT ISNULL(SUM(Quantity), 0) FROM Orders WHERE ItemId = p.PostId) as SoldCount,
                       CASE WHEN l.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLiked,
                       CASE WHEN sp.SavedPostId IS NOT NULL THEN 1 ELSE 0 END as IsSaved
                FROM Posts p
                INNER JOIN PostMentions pm ON p.PostId = pm.PostId
                INNER JOIN Users u ON p.UserId = u.UserId
                LEFT JOIN Likes l ON p.PostId = l.PostId AND l.UserId = @CurrentUserId
                LEFT JOIN SavedPosts sp ON p.PostId = sp.PostId AND sp.UserId = @CurrentUserId
                WHERE pm.MentionedUserId = @UserId
                ORDER BY p.CreatedAt DESC";

            using (var cmd = new SqlCommand(query, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId);
                cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (reader.Read())
                    {
                        posts.Add(new Post
                        {
                            PostId = (int)reader["PostId"],
                            Title = reader["Title"].ToString(),
                            Description = reader["Description"] != DBNull.Value ? reader["Description"].ToString() : "",
                            ImageUrl = reader["ImageUrl"] != DBNull.Value ? reader["ImageUrl"].ToString() : "",
                            VideoUrl = reader["VideoUrl"] != DBNull.Value ? reader["VideoUrl"].ToString() : "",
                            PostType = reader["PostType"].ToString(),
                            StockQuantity = reader["StockQuantity"] != DBNull.Value ? (int)reader["StockQuantity"] : 0,
                            SoldCount = reader["SoldCount"] != DBNull.Value ? (int)reader["SoldCount"] : 0,
                            LikesCount = (int)reader["LikesCount"],
                            CommentsCount = (int)reader["CommentsCount"],
                            ArtistName = reader["ArtistName"].ToString(),
                            ArtistProfileImage = reader["ArtistProfileImage"] != DBNull.Value ? reader["ArtistProfileImage"].ToString() : "",
                            IsLiked = (int)reader["IsLiked"] == 1,
                            IsSaved = (int)reader["IsSaved"] == 1
                        });
                    }
                }
            }

            return posts;
        }

        private async Task<List<Post>> GetSavedPosts(SqlConnection connection, int userId, int currentUserId)
        {
            var posts = new List<Post>();
            var query = @"
                SELECT p.PostId, p.Title, p.Description, p.ImageUrl, p.VideoUrl, p.PostType, 
                       p.Category, p.SubCategory, p.Price, p.IsSold, p.StockQuantity, p.LikesCount, p.CommentsCount, p.CreatedAt,
                       u.UserName as ArtistName, u.ProfileImage as ArtistProfileImage,
                       (SELECT ISNULL(SUM(Quantity), 0) FROM Orders WHERE ItemId = p.PostId) as SoldCount,
                       CASE WHEN l.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLiked,
                       1 as IsSaved
                FROM Posts p
                INNER JOIN SavedPosts sp ON p.PostId = sp.PostId
                INNER JOIN Users u ON p.UserId = u.UserId
                LEFT JOIN Likes l ON p.PostId = l.PostId AND l.UserId = @CurrentUserId
                WHERE sp.UserId = @UserId
                ORDER BY sp.SavedAt DESC";

            using (var cmd = new SqlCommand(query, connection))
            {
                cmd.Parameters.AddWithValue("@UserId", userId);
                cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    while (reader.Read())
                    {
                        posts.Add(new Post
                        {
                            PostId = (int)reader["PostId"],
                            Title = reader["Title"].ToString(),
                            Description = reader["Description"] != DBNull.Value ? reader["Description"].ToString() : "",
                            ImageUrl = reader["ImageUrl"] != DBNull.Value ? reader["ImageUrl"].ToString() : "",
                            VideoUrl = reader["VideoUrl"] != DBNull.Value ? reader["VideoUrl"].ToString() : "",
                            PostType = reader["PostType"].ToString(),
                            Category = reader["Category"] != DBNull.Value ? reader["Category"].ToString() : "",
                            SubCategory = reader["SubCategory"] != DBNull.Value ? reader["SubCategory"].ToString() : "",
                            Price = reader["Price"] != DBNull.Value ? (decimal)reader["Price"] : 0,
                            IsSold = (bool)reader["IsSold"],
                            StockQuantity = reader["StockQuantity"] != DBNull.Value ? (int)reader["StockQuantity"] : 0,
                            SoldCount = reader["SoldCount"] != DBNull.Value ? (int)reader["SoldCount"] : 0,
                            LikesCount = (int)reader["LikesCount"],
                            CommentsCount = (int)reader["CommentsCount"],
                            CreatedAt = (DateTime)reader["CreatedAt"],
                            ArtistName = reader["ArtistName"].ToString(),
                            ArtistProfileImage = reader["ArtistProfileImage"] != DBNull.Value ? reader["ArtistProfileImage"].ToString() : "",
                            IsLiked = (int)reader["IsLiked"] == 1,
                            IsSaved = true
                        });
                    }
                }
            }

            return posts;
        }

        [HttpPost]
        public async Task<IActionResult> ToggleFollow(int targetUserId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });

            // Admins must not interact with user social features
            bool isAdmin = User.IsInRole("Admin") || User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Admin";
            if (isAdmin) return Json(new { success = false, message = "Admins cannot follow users" });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            if (currentUserId == targetUserId)
                return Json(new { success = false, message = "Cannot follow yourself" });

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Check if already following
                var checkQuery = "SELECT COUNT(*) FROM Follows WHERE FollowerId = @FollowerId AND FollowingId = @FollowingId";
                bool isFollowing;
                using (var cmd = new SqlCommand(checkQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@FollowerId", currentUserId);
                    cmd.Parameters.AddWithValue("@FollowingId", targetUserId);
                    isFollowing = (int)await cmd.ExecuteScalarAsync() > 0;
                }

                if (isFollowing)
                {
                    // Unfollow
                    var deleteQuery = "DELETE FROM Follows WHERE FollowerId = @FollowerId AND FollowingId = @FollowingId";
                    using (var cmd = new SqlCommand(deleteQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@FollowerId", currentUserId);
                        cmd.Parameters.AddWithValue("@FollowingId", targetUserId);
                        await cmd.ExecuteNonQueryAsync();
                    }
                }
                else
                {
                    // Follow
                    var insertQuery = "INSERT INTO Follows (FollowerId, FollowingId) VALUES (@FollowerId, @FollowingId)";
                    using (var cmd = new SqlCommand(insertQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@FollowerId", currentUserId);
                        cmd.Parameters.AddWithValue("@FollowingId", targetUserId);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    // Notification: User followed you
                    await _notificationService.AddNotificationAsync(targetUserId, "Follow", $"{User.Identity.Name} started following you", $"/Profile?userId={currentUserId}", currentUserId);
                }

                // Get updated follower count
                var countQuery = "SELECT COUNT(*) FROM Follows WHERE FollowingId = @UserId";
                int followerCount;
                using (var cmd = new SqlCommand(countQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", targetUserId);
                    followerCount = (int)await cmd.ExecuteScalarAsync();
                }

                // Check eligibility ONLY if it was a follow action (not unfollow)
                if (!isFollowing)
                {
                    await _notificationService.CheckAndNotifyEligibilityAsync(targetUserId);
                }

                return Json(new { success = true, isFollowing = !isFollowing, followerCount });
            }
        }

        [HttpPost]
        public async Task<IActionResult> ToggleSavePost(int postId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });

            // Admins must not interact with user social features
            if (User.IsInRole("Admin") || User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Admin")
                return Json(new { success = false, message = "Admins cannot save posts" });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            // Handle cases where postId might be in the body (from profile.js)
            if (postId == 0)
            {
                // This is a bit of a hack but ensures compatibility with both JS styles in the project
                try {
                    using (var reader = new System.IO.StreamReader(Request.Body))
                    {
                        var body = await reader.ReadToEndAsync();
                        if (!string.IsNullOrEmpty(body))
                        {
                            var data = System.Text.Json.JsonSerializer.Deserialize<ToggleSaveModel>(body, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                            if (data != null) postId = data.PostId;
                        }
                    }
                } catch { }
            }

            if (postId == 0) return Json(new { success = false, message = "Invalid PostId" });

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Check if already saved
                var checkQuery = "SELECT COUNT(*) FROM SavedPosts WHERE UserId = @UserId AND PostId = @PostId";
                bool isSaved;
                using (var cmd = new SqlCommand(checkQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    cmd.Parameters.AddWithValue("@PostId", postId);
                    isSaved = (int)await cmd.ExecuteScalarAsync() > 0;
                }

                if (isSaved)
                {
                    // Unsave
                    var deleteQuery = "DELETE FROM SavedPosts WHERE UserId = @UserId AND PostId = @PostId";
                    using (var cmd = new SqlCommand(deleteQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@UserId", currentUserId);
                        cmd.Parameters.AddWithValue("@PostId", postId);
                        await cmd.ExecuteNonQueryAsync();
                    }
                }
                else
                {
                    // Save
                    var insertQuery = "INSERT INTO SavedPosts (UserId, PostId) VALUES (@UserId, @PostId)";
                    using (var cmd = new SqlCommand(insertQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@UserId", currentUserId);
                        cmd.Parameters.AddWithValue("@PostId", postId);
                        await cmd.ExecuteNonQueryAsync();
                    }
                }

                return Json(new { success = true, isSaved = !isSaved });
            }
        }

        [HttpPost]
        public async Task<IActionResult> ToggleLike(int postId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });

            // Admins must not interact with user social features
            if (User.IsInRole("Admin") || User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Admin")
                return Json(new { success = false, message = "Admins cannot like posts" });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            // Handle cases where postId might be in the body (from profile.js older version or different call)
            if (postId == 0)
            {
                try {
                    using (var reader = new System.IO.StreamReader(Request.Body))
                    {
                        var body = await reader.ReadToEndAsync();
                        if (!string.IsNullOrEmpty(body))
                        {
                            var data = System.Text.Json.JsonSerializer.Deserialize<ToggleSaveModel>(body, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                            if (data != null) postId = data.PostId;
                        }
                    }
                } catch { }
            }

            if (postId == 0) return Json(new { success = false, message = "Invalid PostId" });

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Check if already liked
                var checkQuery = "SELECT COUNT(*) FROM Likes WHERE UserId = @UserId AND PostId = @PostId";
                bool wasLiked;
                using (var cmd = new SqlCommand(checkQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    cmd.Parameters.AddWithValue("@PostId", postId);
                    wasLiked = (int)await cmd.ExecuteScalarAsync() > 0;
                }

                bool finalIsLiked;
                if (wasLiked)
                {
                    // Unlike
                    var deleteQuery = "DELETE FROM Likes WHERE UserId = @UserId AND PostId = @PostId";
                    using (var cmd = new SqlCommand(deleteQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@UserId", currentUserId);
                        cmd.Parameters.AddWithValue("@PostId", postId);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    // Decrement likes count
                    var updateQuery = "UPDATE Posts SET LikesCount = LikesCount - 1 WHERE PostId = @PostId";
                    using (var cmd = new SqlCommand(updateQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@PostId", postId);
                        await cmd.ExecuteNonQueryAsync();
                    }
                    finalIsLiked = false;
                }
                else
                {
                    // Like
                    var insertQuery = "INSERT INTO Likes (UserId, PostId) VALUES (@UserId, @PostId)";
                    using (var cmd = new SqlCommand(insertQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@UserId", currentUserId);
                        cmd.Parameters.AddWithValue("@PostId", postId);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    // Increment likes count
                    var updateQuery = "UPDATE Posts SET LikesCount = LikesCount + 1 WHERE PostId = @PostId";
                    using (var cmd = new SqlCommand(updateQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@PostId", postId);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    // Send Notification
                    try
                    {
                        var infoQuery = @"
                            SELECT p.UserId as OwnerId, p.Title, u.UserName as LikerName 
                            FROM Posts p 
                            CROSS JOIN Users u 
                            WHERE p.PostId = @PostId AND u.UserId = @LikerId";
                        
                        using (var cmd = new SqlCommand(infoQuery, connection))
                        {
                            cmd.Parameters.AddWithValue("@PostId", postId);
                            cmd.Parameters.AddWithValue("@LikerId", currentUserId);
                            using (var reader = await cmd.ExecuteReaderAsync())
                            {
                                if (reader.Read())
                                {
                                    int ownerId = (int)reader["OwnerId"];
                                    string likerName = reader["LikerName"].ToString();
                                    string postTitle = reader["Title"].ToString();

                                    if (ownerId != currentUserId)
                                    {
                                        await _notificationService.AddNotificationAsync(
                                            ownerId, 
                                            "Like", 
                                            $"{likerName} liked your post: {postTitle}", 
                                            $"/Profile/Index?userId={ownerId}&postId={postId}", 
                                            currentUserId
                                        );
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception) { /* Log error if needed */ }
                    
                    finalIsLiked = true;
                }

                // Get updated like count
                var countQuery = "SELECT LikesCount FROM Posts WHERE PostId = @PostId";
                int likeCount;
                using (var cmd = new SqlCommand(countQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", postId);
                    likeCount = (int)await cmd.ExecuteScalarAsync();
                }

                return Json(new { success = true, isLiked = finalIsLiked, likeCount });
            }
        }


        [HttpPost]
        public async Task<IActionResult> AddComment([FromBody] CommentModel data)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            int postId = data.PostId;
            string commentText = data.CommentText;
            int? parentCommentId = data.ParentCommentId;

            if (string.IsNullOrWhiteSpace(commentText))
                return Json(new { success = false, message = "Comment cannot be empty" });

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Insert comment with optional ParentCommentId
                var insertQuery = "INSERT INTO Comments (UserId, PostId, CommentText, ParentCommentId) VALUES (@UserId, @PostId, @CommentText, @ParentCommentId); SELECT SCOPE_IDENTITY();";
                int commentId;
                using (var cmd = new SqlCommand(insertQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    cmd.Parameters.AddWithValue("@PostId", postId);
                    cmd.Parameters.AddWithValue("@CommentText", commentText);
                    cmd.Parameters.AddWithValue("@ParentCommentId", (object)parentCommentId ?? DBNull.Value);
                    commentId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                // Increment comments count (only for top-level comments to match common count logic, or for all?)
                // Usually we increment for all.
                var updateQuery = "UPDATE Posts SET CommentsCount = CommentsCount + 1 WHERE PostId = @PostId";
                using (var cmd = new SqlCommand(updateQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", postId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // Get User Info and Send Notifications
                try
                {
                    var userQuery = "SELECT UserName FROM Users WHERE UserId = @UserId";
                    string commenterName = "";
                    using (var cmd = new SqlCommand(userQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@UserId", currentUserId);
                        commenterName = (await cmd.ExecuteScalarAsync())?.ToString() ?? "Someone";
                    }

                    // 1. Notify Post Owner
                    var postInfoQuery = "SELECT UserId as OwnerId, Title FROM Posts WHERE PostId = @PostId";
                    using (var cmd = new SqlCommand(postInfoQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@PostId", postId);
                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            if (reader.Read())
                            {
                                int ownerId = (int)reader["OwnerId"];
                                string postTitle = reader["Title"].ToString();

                                if (ownerId != currentUserId)
                                {
                                    await _notificationService.AddNotificationAsync(
                                        ownerId,
                                        "Comment",
                                        $"{commenterName} commented on your post: {postTitle}",
                                        $"/Profile/Index?userId={ownerId}&postId={postId}",
                                        currentUserId
                                    );
                                }
                            }
                        }
                    }

                    // 2. Notify Parent Commenter (Reply)
                    if (parentCommentId.HasValue)
                    {
                        var parentInfoQuery = "SELECT UserId as ParentUserId FROM Comments WHERE CommentId = @ParentId";
                        using (var cmd = new SqlCommand(parentInfoQuery, connection))
                        {
                            cmd.Parameters.AddWithValue("@ParentId", parentCommentId.Value);
                            var parentUserIdResult = await cmd.ExecuteScalarAsync();
                            if (parentUserIdResult != null)
                            {
                                int parentUserId = (int)parentUserIdResult;
                                if (parentUserId != currentUserId)
                                {
                                    // Get post owner too to make sure we don't spam if parent commenter is post owner (they already got one notification)
                                    // Actually, it's better to send both or choose one? Instagram sends "replied to your comment".
                                    await _notificationService.AddNotificationAsync(
                                        parentUserId,
                                        "Reply",
                                        $"{commenterName} replied to your comment.",
                                        $"/Profile/Index?postId={postId}",
                                        currentUserId
                                    );
                                }
                            }
                        }
                    }
                }
                catch (Exception) { /* Log error if needed */ }

                // Get user info for the frontend response
                var frontendUserQuery = "SELECT UserName, ProfileImage FROM Users WHERE UserId = @UserId";
                string userName = "";
                string profileImage = "";
                using (var cmd = new SqlCommand(frontendUserQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            userName = reader["UserName"].ToString();
                            profileImage = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : "";
                        }
                    }
                }

                return Json(new
                {
                    success = true,
                    comment = new
                    {
                        commentId,
                        userName,
                        profileImage,
                        commentText,
                        createdAt = DateTime.Now.ToString("MMM dd, yyyy")
                    }
                });
            }
        }

        [HttpPost]
        public async Task<IActionResult> EditComment(int commentId, string commentText)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });
            int currentUserId = int.Parse(currentUserIdClaim.Value);

            if (commentId == 0 || string.IsNullOrEmpty(commentText))
            {
                try {
                    using (var reader = new System.IO.StreamReader(Request.Body)) {
                        var body = await reader.ReadToEndAsync();
                        if (!string.IsNullOrEmpty(body)) {
                            var data = System.Text.Json.JsonSerializer.Deserialize<CommentModel>(body, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                            if (data != null) {
                                if (commentId == 0) commentId = data.CommentId;
                                if (string.IsNullOrEmpty(commentText)) commentText = data.CommentText;
                            }
                        }
                    }
                } catch { }
            }

            if (commentId == 0 || string.IsNullOrWhiteSpace(commentText))
                return Json(new { success = false, message = "Invalid data" });

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                
                // Verify ownership - Only comment owner can edit
                var checkQuery = "SELECT UserId FROM Comments WHERE CommentId = @CommentId";
                using (var cmd = new SqlCommand(checkQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@CommentId", commentId);
                    var ownerId = await cmd.ExecuteScalarAsync();
                    if (ownerId == null || (int)ownerId != currentUserId)
                        return Json(new { success = false, message = "Unauthorized to edit this comment" });
                }

                var updateQuery = "UPDATE Comments SET CommentText = @Text WHERE CommentId = @CommentId";
                using (var cmd = new SqlCommand(updateQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@Text", commentText);
                    cmd.Parameters.AddWithValue("@CommentId", commentId);
                    await cmd.ExecuteNonQueryAsync();
                }

                return Json(new { success = true });
            }
        }

        [HttpPost]
        public async Task<IActionResult> DeleteComment(int commentId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });
            int currentUserId = int.Parse(currentUserIdClaim.Value);

            if (commentId == 0)
            {
                try {
                    using (var reader = new System.IO.StreamReader(Request.Body)) {
                        var body = await reader.ReadToEndAsync();
                        if (!string.IsNullOrEmpty(body)) {
                            var data = System.Text.Json.JsonSerializer.Deserialize<CommentModel>(body, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                            if (data != null) commentId = data.CommentId;
                        }
                    }
                } catch { }
            }

            if (commentId == 0) return Json(new { success = false, message = "Invalid CommentId" });

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Get comment and post owner info
                var infoQuery = @"
                    SELECT c.UserId as CommentOwnerId, p.UserId as PostOwnerId, c.PostId 
                    FROM Comments c
                    INNER JOIN Posts p ON c.PostId = p.PostId
                    WHERE c.CommentId = @CommentId";
                
                int commentOwnerId, postOwnerId, postId;
                using (var cmd = new SqlCommand(infoQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@CommentId", commentId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (!reader.Read()) return Json(new { success = false, message = "Comment not found" });
                        commentOwnerId = (int)reader["CommentOwnerId"];
                        postOwnerId = (int)reader["PostOwnerId"];
                        postId = (int)reader["PostId"];
                    }
                }

                // Authorized if current user is comment owner OR post owner
                if (currentUserId != commentOwnerId && currentUserId != postOwnerId)
                    return Json(new { success = false, message = "Unauthorized to delete this comment" });

                // Delete comment
                var deleteQuery = "DELETE FROM Comments WHERE CommentId = @CommentId";
                using (var cmd = new SqlCommand(deleteQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@CommentId", commentId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // Decrement comment count
                var updateQuery = "UPDATE Posts SET CommentsCount = CommentsCount - 1 WHERE PostId = @PostId";
                using (var cmd = new SqlCommand(updateQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", postId);
                    await cmd.ExecuteNonQueryAsync();
                }

                return Json(new { success = true });
            }
        }

        [HttpPost]
        public async Task<IActionResult> ToggleCommentLike(int commentId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });
            int currentUserId = int.Parse(currentUserIdClaim.Value);

            if (commentId == 0)
            {
                try {
                    using (var reader = new System.IO.StreamReader(Request.Body)) {
                        var body = await reader.ReadToEndAsync();
                        if (!string.IsNullOrEmpty(body)) {
                            var data = System.Text.Json.JsonSerializer.Deserialize<CommentModel>(body, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                            if (data != null) commentId = data.CommentId;
                        }
                    }
                } catch { }
            }

            if (commentId == 0) return Json(new { success = false, message = "Invalid CommentId" });

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Check if already liked
                var checkQuery = "SELECT LikeId FROM CommentLikes WHERE CommentId = @CommentId AND UserId = @UserId";
                int? likeId = null;
                using (var cmd = new SqlCommand(checkQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@CommentId", commentId);
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    var result = await cmd.ExecuteScalarAsync();
                    if (result != null) likeId = (int)result;
                }

                bool isLiked;
                if (likeId.HasValue)
                {
                    // Unlike
                    var deleteQuery = "DELETE FROM CommentLikes WHERE LikeId = @LikeId";
                    using (var cmd = new SqlCommand(deleteQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@LikeId", likeId.Value);
                        await cmd.ExecuteNonQueryAsync();
                    }
                    
                    var updateQuery = "UPDATE Comments SET LikesCount = LikesCount - 1 WHERE CommentId = @CommentId";
                    using (var cmd = new SqlCommand(updateQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@CommentId", commentId);
                        await cmd.ExecuteNonQueryAsync();
                    }
                    isLiked = false;
                }
                else
                {
                    // Like
                    var insertQuery = "INSERT INTO CommentLikes (CommentId, UserId) VALUES (@CommentId, @UserId)";
                    using (var cmd = new SqlCommand(insertQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@UserId", currentUserId);
                        cmd.Parameters.AddWithValue("@CommentId", commentId);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    var updateQuery = "UPDATE Comments SET LikesCount = LikesCount + 1 WHERE CommentId = @CommentId";
                    using (var cmd = new SqlCommand(updateQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@CommentId", commentId);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    // Send Notification
                    try
                    {
                        var infoQuery = @"
                            SELECT c.UserId as OwnerId, c.PostId, u.UserName as LikerName 
                            FROM Comments c 
                            CROSS JOIN Users u 
                            WHERE c.CommentId = @CommentId AND u.UserId = @LikerId";
                        
                        using (var cmd = new SqlCommand(infoQuery, connection))
                        {
                            cmd.Parameters.AddWithValue("@CommentId", commentId);
                            cmd.Parameters.AddWithValue("@LikerId", currentUserId);
                            using (var reader = await cmd.ExecuteReaderAsync())
                            {
                                if (reader.Read())
                                {
                                    int ownerId = (int)reader["OwnerId"];
                                    int postId = (int)reader["PostId"];
                                    string likerName = reader["LikerName"].ToString();

                                    if (ownerId != currentUserId)
                                    {
                                        await _notificationService.AddNotificationAsync(
                                            ownerId,
                                            "CommentLike",
                                            $"{likerName} liked your comment.",
                                            $"/Profile/Index?postId={postId}",
                                            currentUserId
                                        );
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception) { /* Log error if needed */ }

                    isLiked = true;
                }

                // Get new count
                var countQuery = "SELECT LikesCount FROM Comments WHERE CommentId = @CommentId";
                int currentLikesCount = 0;
                using (var cmd = new SqlCommand(countQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@CommentId", commentId);
                    currentLikesCount = (int)await cmd.ExecuteScalarAsync();
                }

                return Json(new { success = true, isLiked, likesCount = currentLikesCount });
            }
        }

        [HttpPost]
        public async Task<IActionResult> TogglePinComment(int commentId)
        {
            try
            {
                var currentUserIdClaim = User.FindFirst("UserId");
                if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });
                int currentUserId = int.Parse(currentUserIdClaim.Value);

                using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
                {
                    await connection.OpenAsync();

                    // 1. Verify that currentUserId is the OWNER of the post this comment belongs to
                    var verifyQuery = @"
                        SELECT p.UserId, c.PostId, c.IsPinned 
                        FROM Comments c
                        INNER JOIN Posts p ON c.PostId = p.PostId
                        WHERE c.CommentId = @CommentId";

                    int postOwnerId = 0;
                    int postId = 0;
                    bool currentlyPinned = false;

                    using (var cmd = new SqlCommand(verifyQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@CommentId", commentId);
                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            if (reader.Read())
                            {
                                postOwnerId = (int)reader["UserId"];
                                postId = (int)reader["PostId"];
                                currentlyPinned = reader["IsPinned"] != DBNull.Value && (bool)reader["IsPinned"];
                            }
                            else
                            {
                                return Json(new { success = false, message = "Comment not found" });
                            }
                        }
                    }

                    if (postOwnerId != currentUserId)
                    {
                        return Json(new { success = false, message = "Only the post owner can pin comments" });
                    }

                    // 2. Unpin all comments for this post first (if we are pinning a new one)
                    if (!currentlyPinned)
                    {
                        var unpinQuery = "UPDATE Comments SET IsPinned = 0 WHERE PostId = @PostId";
                        using (var cmd = new SqlCommand(unpinQuery, connection))
                        {
                            cmd.Parameters.AddWithValue("@PostId", postId);
                            await cmd.ExecuteNonQueryAsync();
                        }
                    }

                    // 3. Toggle pin for target comment
                    var toggleQuery = "UPDATE Comments SET IsPinned = @NewPinned WHERE CommentId = @CommentId";
                    using (var cmd = new SqlCommand(toggleQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@CommentId", commentId);
                        cmd.Parameters.AddWithValue("@NewPinned", !currentlyPinned);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    return Json(new { success = true, isPinned = !currentlyPinned });
                }
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Error pinning comment: " + ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetPostDetails(int postId)
        {
            try
            {
                var currentUserIdClaim = User.FindFirst("UserId");
                int currentUserId = currentUserIdClaim != null ? int.Parse(currentUserIdClaim.Value) : 0;

                using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
                {
                    await connection.OpenAsync();

                    // Get post details
                    var postQuery = @"
                        SELECT p.PostId, p.Title, p.Description, p.ImageUrl, p.VideoUrl, p.PostType, 
                               p.Category, p.SubCategory, p.Price, p.IsSold, p.StockQuantity, p.IsForSale, p.LikesCount, p.CommentsCount, p.CreatedAt, p.UserId,
                               u.UserName, u.FullName, u.ProfileImage as ArtistProfileImage, u.Gender as ArtistGender,
                               (SELECT ISNULL(SUM(Quantity), 0) FROM Orders WHERE ItemId = p.PostId) as SoldCount,
                               CASE WHEN l.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLiked,
                               CASE WHEN sp.SavedPostId IS NOT NULL THEN 1 ELSE 0 END as IsSaved,
                               CASE WHEN f.FollowId IS NOT NULL THEN 1 ELSE 0 END as IsFollowing
                        FROM Posts p
                        INNER JOIN Users u ON p.UserId = u.UserId
                        LEFT JOIN Likes l ON p.PostId = l.PostId AND l.UserId = @CurrentUserId
                        LEFT JOIN SavedPosts sp ON p.PostId = sp.PostId AND sp.UserId = @CurrentUserId
                        LEFT JOIN Follows f ON p.UserId = f.FollowingId AND f.FollowerId = @CurrentUserId
                        WHERE p.PostId = @PostId";

                    Post post = null;
                    using (var cmd = new SqlCommand(postQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@PostId", postId);
                        cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                        
                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            if (reader.Read())
                            {
                                string userName = reader["UserName"].ToString();
                                string fullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString() : "";
                                string artistDisplayName = !string.IsNullOrEmpty(fullName) ? fullName : userName.Split('@')[0];

                                post = new Post
                                {
                                    PostId = (int)reader["PostId"],
                                    UserId = (int)reader["UserId"],
                                    Title = reader["Title"].ToString(),
                                    Description = reader["Description"] != DBNull.Value ? reader["Description"].ToString() : "",
                                    ImageUrl = reader["ImageUrl"] != DBNull.Value ? reader["ImageUrl"].ToString() : "",
                                    VideoUrl = reader["VideoUrl"] != DBNull.Value ? reader["VideoUrl"].ToString() : "",
                                    PostType = reader["PostType"].ToString(),
                                    Category = reader["Category"] != DBNull.Value ? reader["Category"].ToString() : "",
                                    SubCategory = reader["SubCategory"] != DBNull.Value ? reader["SubCategory"].ToString() : "",
                                    Price = reader["Price"] != DBNull.Value ? (decimal)reader["Price"] : 0,
                                    IsSold = (bool)reader["IsSold"],
                                    StockQuantity = reader["StockQuantity"] != DBNull.Value ? (int)reader["StockQuantity"] : 0,
                                    IsForSale = reader["IsForSale"] != DBNull.Value ? (bool)reader["IsForSale"] : true,
                                    SoldCount = reader["SoldCount"] != DBNull.Value ? (int)reader["SoldCount"] : 0,
                                    LikesCount = (int)reader["LikesCount"],
                                    CommentsCount = (int)reader["CommentsCount"],
                                    CreatedAt = (DateTime)reader["CreatedAt"],
                                    TrimStart = 0, // Default since column missing
                                    TrimEnd = 0,   // Default since column missing
                                    AllowDownload = true, // Default since column missing
                                    ArtistName = artistDisplayName,
                                    ArtistProfileImage = reader["ArtistProfileImage"] != DBNull.Value ? reader["ArtistProfileImage"].ToString() : heart.Helpers.ProfileHelper.GetDefaultProfileImage(reader["ArtistGender"].ToString()),
                                    IsLiked = (int)reader["IsLiked"] == 1,
                                    IsSaved = (int)reader["IsSaved"] == 1,
                                    IsFollowing = (int)reader["IsFollowing"] == 1
                                };
                            }
                        }
                    }

                    if (post == null)
                        return Json(new { success = false, message = "Post not found" });

                    // Fetch comments
                    var comments = new List<object>();
                    var commentQuery = @"
                        SELECT c.CommentId, c.UserId, c.CommentText, c.CreatedAt, c.ParentCommentId, c.LikesCount, c.IsPinned,
                               u.UserName, u.ProfileImage,
                               CASE WHEN cl_curr.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLiked,
                               CASE WHEN cl_author.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLikedByAuthor
                        FROM Comments c
                        INNER JOIN Users u ON c.UserId = u.UserId
                        LEFT JOIN CommentLikes cl_curr ON c.CommentId = cl_curr.CommentId AND cl_curr.UserId = @CurrentUserId
                        LEFT JOIN CommentLikes cl_author ON c.CommentId = cl_author.CommentId AND cl_author.UserId = @PostOwnerId
                        WHERE c.PostId = @PostId
                        ORDER BY c.IsPinned DESC, c.CreatedAt ASC";

                    using (var cmd = new SqlCommand(commentQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@PostId", postId);
                        cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                        cmd.Parameters.AddWithValue("@PostOwnerId", post.UserId);
                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (reader.Read())
                            {
                                comments.Add(new
                                {
                                    commentId = (int)reader["CommentId"],
                                    userId = (int)reader["UserId"],
                                    commentText = reader["CommentText"].ToString(),
                                    createdAt = ((DateTime)reader["CreatedAt"]).ToString("MMM dd, yyyy"),
                                    userName = reader["UserName"].ToString(),
                                    userProfileImage = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : "",
                                    parentCommentId = reader["ParentCommentId"] != DBNull.Value ? (int?)reader["ParentCommentId"] : null,
                                    likesCount = (int)reader["LikesCount"],
                                    isLiked = (int)reader["IsLiked"] == 1,
                                    isLikedByAuthor = (int)reader["IsLikedByAuthor"] == 1,
                                    isPinned = (bool)reader["IsPinned"],
                                    postOwnerProfileImage = post.ArtistProfileImage ?? ""
                                });
                            }
                        }
                    }

                    return Json(new { success = true, post, comments });
                }
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Server Error: " + ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetComments(int postId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            int currentUserId = currentUserIdClaim != null ? int.Parse(currentUserIdClaim.Value) : 0;

            var comments = new List<object>();
            int postOwnerId = 0;
            string postOwnerProfileImage = "";

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                
                // Get Post Owner Info first
                var ownerQuery = @"
                    SELECT u.UserId, u.ProfileImage 
                    FROM Posts p 
                    INNER JOIN Users u ON p.UserId = u.UserId 
                    WHERE p.PostId = @PostId";
                using(var cmd = new SqlCommand(ownerQuery, connection)) {
                    cmd.Parameters.AddWithValue("@PostId", postId);
                    using(var reader = await cmd.ExecuteReaderAsync()) {
                        if(reader.Read()) {
                            postOwnerId = (int)reader["UserId"];
                            postOwnerProfileImage = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : "";
                        }
                    }
                }

                var query = @"
                    SELECT c.CommentId, c.UserId, c.CommentText, c.CreatedAt, c.ParentCommentId, c.LikesCount, c.IsPinned,
                           u.UserName, u.ProfileImage,
                           CASE WHEN cl_curr.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLiked,
                           CASE WHEN cl_author.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLikedByAuthor
                    FROM Comments c
                    INNER JOIN Users u ON c.UserId = u.UserId
                    LEFT JOIN CommentLikes cl_curr ON c.CommentId = cl_curr.CommentId AND cl_curr.UserId = @CurrentUserId
                    LEFT JOIN CommentLikes cl_author ON c.CommentId = cl_author.CommentId AND cl_author.UserId = @PostOwnerId
                    WHERE c.PostId = @PostId
                    ORDER BY c.IsPinned DESC, c.CreatedAt ASC";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", postId);
                    cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                    cmd.Parameters.AddWithValue("@PostOwnerId", postOwnerId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            comments.Add(new
                            {
                                commentId = (int)reader["CommentId"],
                                userId = (int)reader["UserId"],
                                commentText = reader["CommentText"].ToString(),
                                createdAt = ((DateTime)reader["CreatedAt"]).ToString("MMM dd, yyyy"),
                                userName = reader["UserName"].ToString(),
                                profileImage = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : "",
                                parentCommentId = reader["ParentCommentId"] != DBNull.Value ? (int?)reader["ParentCommentId"] : null,
                                likesCount = (int)reader["LikesCount"],
                                isLiked = (int)reader["IsLiked"] == 1,
                                isLikedByAuthor = (int)reader["IsLikedByAuthor"] == 1,
                                isPinned = (bool)reader["IsPinned"],
                                postOwnerProfileImage = postOwnerProfileImage
                            });
                        }
                    }
                }
            }

            return Json(new { 
                success = true, 
                comments, 
                postOwnerId = postOwnerId, 
                postOwnerProfileImage = postOwnerProfileImage 
            });
        }

        [HttpPost]
        public async Task<IActionResult> UploadStory(IFormFile media)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            if (media == null || media.Length == 0)
                return Json(new { success = false, message = "No file uploaded" });

            // Determine media type
            string mediaType = media.ContentType.StartsWith("image/") ? "Image" : "Video";
            
            // Save file (simplified - in production, save to cloud storage)
            var fileName = $"story_{currentUserId}_{DateTime.Now.Ticks}{Path.GetExtension(media.FileName)}";
            var filePath = Path.Combine("wwwroot", "uploads", "stories", fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(filePath));
            
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await media.CopyToAsync(stream);
            }

            var mediaUrl = $"/uploads/stories/{fileName}";
            var expiresAt = DateTime.Now.AddHours(24);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                var insertQuery = "INSERT INTO Stories (UserId, MediaUrl, MediaType, ExpiresAt) VALUES (@UserId, @MediaUrl, @MediaType, @ExpiresAt)";
                using (var cmd = new SqlCommand(insertQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    cmd.Parameters.AddWithValue("@MediaUrl", mediaUrl);
                    cmd.Parameters.AddWithValue("@MediaType", mediaType);
                    cmd.Parameters.AddWithValue("@ExpiresAt", expiresAt);
                    await cmd.ExecuteNonQueryAsync();
                }
            }

            return Json(new { success = true, message = "Story uploaded successfully" });
        }

        [HttpGet]
        public async Task<IActionResult> GetActiveStories(int userId)
        {
            var stories = new List<Story>();
            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                var storyQuery = "SELECT StoryId, MediaUrl, MediaType, ExpiresAt FROM Stories WHERE UserId = @UserId AND ExpiresAt > GETDATE() ORDER BY CreatedAt ASC";
                using (var cmd = new SqlCommand(storyQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            stories.Add(new Story
                            {
                                StoryId = (int)reader["StoryId"],
                                MediaUrl = reader["MediaUrl"].ToString(),
                                MediaType = reader["MediaType"].ToString(),
                                ExpiresAt = (DateTime)reader["ExpiresAt"]
                            });
                        }
                    }
                }

                // Get follow status for the story owner
                bool isFollowing = false;
                var currentUserIdClaim = User.FindFirst("UserId");
                if (currentUserIdClaim != null)
                {
                    int currentId = int.Parse(currentUserIdClaim.Value);
                    var followCheckQuery = "SELECT COUNT(*) FROM Follows WHERE FollowerId = @FollowerId AND FollowingId = @FollowingId";
                    using (var cmd = new SqlCommand(followCheckQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@FollowerId", currentId);
                        cmd.Parameters.AddWithValue("@FollowingId", userId);
                        isFollowing = (int)await cmd.ExecuteScalarAsync() > 0;
                    }
                }

                return Json(new { success = true, stories, isFollowing });
            }
        }

        [HttpPost]
        public async Task<IActionResult> DeleteStory(int storyId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Check if story exists and belongs to user
                var checkQuery = "SELECT MediaUrl FROM Stories WHERE StoryId = @StoryId AND UserId = @UserId";
                string mediaUrl = null;
                using (var cmd = new SqlCommand(checkQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@StoryId", storyId);
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    var result = await cmd.ExecuteScalarAsync();
                    if (result != null)
                    {
                        mediaUrl = result.ToString();
                    }
                }

                if (mediaUrl == null)
                {
                    return Json(new { success = false, message = "Story not found or unauthorized" });
                }

                // Delete from DB
                var deleteQuery = "DELETE FROM Stories WHERE StoryId = @StoryId";
                using (var cmd = new SqlCommand(deleteQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@StoryId", storyId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // Delete file (optional but good for cleanup)
                try
                {
                    // mediaUrl is like "/uploads/stories/filename.jpg"
                    // We need to convert it to a physical path
                    // Assuming wwwroot is the root for these paths
                    var relativePath = mediaUrl.TrimStart('/');
                    var physicalPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", relativePath);
                    if (System.IO.File.Exists(physicalPath))
                    {
                        System.IO.File.Delete(physicalPath);
                    }
                }
                catch (Exception ex)
                {
                    // Log error but don't fail the request
                    Console.WriteLine($"Error deleting file: {ex.Message}");
                }

                return Json(new { success = true, message = "Story deleted successfully" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> ToggleTheme()
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Get current theme
                var getQuery = "SELECT ThemePreference FROM Users WHERE UserId = @UserId";
                string currentTheme = "Dark";
                using (var cmd = new SqlCommand(getQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    var result = await cmd.ExecuteScalarAsync();
                    if (result != null && result != DBNull.Value)
                        currentTheme = result.ToString();
                }

                // Toggle theme
                string newTheme = currentTheme == "Dark" ? "Light" : "Dark";
                
                // Only save to DB if it's a real user account (positive ID), admins will rely on JS localstorage
                if (currentUserId > 0)
                {
                    var updateQuery = "UPDATE Users SET ThemePreference = @Theme WHERE UserId = @UserId";
                    using (var cmd = new SqlCommand(updateQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@Theme", newTheme);
                        cmd.Parameters.AddWithValue("@UserId", currentUserId);
                        await cmd.ExecuteNonQueryAsync();
                    }
                }


                return Json(new { success = true, theme = newTheme });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetCartCount()
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, count = 0 });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                var query = "SELECT COUNT(*) FROM CartItems WHERE UserId = @UserId";
                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    int count = (int)await cmd.ExecuteScalarAsync();
                    return Json(new { success = true, count });
                }
            }
        }



        public IActionResult Earnings()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> Edit()
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return RedirectToPage("/Login");

            bool isCurrentUserAdmin = User.IsInRole("Admin") || User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Admin";
            if (isCurrentUserAdmin)
            {
                return RedirectToPage("/Admin/Index");
            }

            int userId = int.Parse(userIdClaim.Value);
            var model = new ProfileEditModel();

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                var query = "SELECT UserName, FullName, Bio, WebsiteLink, InstagramUrl, FacebookUrl, YoutubeUrl, ProfileImage, AllowMessagesFrom, ShowReadReceipts, DateOfBirth, Gender FROM Users WHERE UserId = @UserId";
                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            model.UserName = reader["UserName"].ToString();
                            model.FullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString() : "";
                            model.Bio = reader["Bio"] != DBNull.Value ? reader["Bio"].ToString() : "";
                            model.WebsiteLink = reader["WebsiteLink"] != DBNull.Value ? reader["WebsiteLink"].ToString() : "";
                            model.InstagramUrl = reader["InstagramUrl"] != DBNull.Value ? reader["InstagramUrl"].ToString() : "";
                            model.FacebookUrl = reader["FacebookUrl"] != DBNull.Value ? reader["FacebookUrl"].ToString() : "";
                            model.YoutubeUrl = reader["YoutubeUrl"] != DBNull.Value ? reader["YoutubeUrl"].ToString() : "";
                            string gender = reader["Gender"] != DBNull.Value ? reader["Gender"].ToString() : "";
                            model.Gender = gender;
                            string profileImg = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : "";
                            model.ExistingImageUrl = !string.IsNullOrEmpty(profileImg) ? profileImg : heart.Helpers.ProfileHelper.GetDefaultProfileImage(gender);
                            model.AllowMessagesFrom = reader["AllowMessagesFrom"] != DBNull.Value ? reader["AllowMessagesFrom"].ToString() : "Everyone";
                            model.ShowReadReceipts = reader["ShowReadReceipts"] != DBNull.Value ? (bool)reader["ShowReadReceipts"] : true;
                            model.DateOfBirth = reader["DateOfBirth"] != DBNull.Value ? (DateTime)reader["DateOfBirth"] : (DateTime?)null;
                        }
                    }
                }
            }
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(ProfileEditModel model)
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return RedirectToPage("/Login");

            bool isCurrentUserAdmin = User.IsInRole("Admin") || User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Admin";
            if (isCurrentUserAdmin)
            {
                return RedirectToPage("/Admin/Index");
            }

            int userId = int.Parse(userIdClaim.Value);

            // ProfileImage is optional during Edit
            ModelState.Remove("ProfileImage");

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (!string.IsNullOrEmpty(model.FullName) && model.FullName.Equals("Heart Admin", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("FullName", "This name is reserved for the administrator.");
                return View(model);
            }

            try 
            {
                string imageUrl = model.ExistingImageUrl;

                if (model.ProfileImage != null && model.ProfileImage.Length > 0)
                {
                    // Save profile image
                    var fileName = $"profile_{userId}_{DateTime.Now.Ticks}{Path.GetExtension(model.ProfileImage.FileName)}";
                    var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "profiles");
                    
                    if (!Directory.Exists(uploadsFolder)) Directory.CreateDirectory(uploadsFolder);
                    
                    var filePath = Path.Combine(uploadsFolder, fileName);
                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await model.ProfileImage.CopyToAsync(stream);
                    }
                    
                    imageUrl = $"/uploads/profiles/{fileName}";
                }
                else if (heart.Helpers.ProfileHelper.IsDefaultProfileImage(imageUrl))
                {
                    // If no new image and current is a default, update it for the new gender
                    imageUrl = heart.Helpers.ProfileHelper.GetDefaultProfileImage(model.Gender);
                }

                using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
                {
                    await connection.OpenAsync();
                    var query = "UPDATE Users SET UserName = @UserName, FullName = @FullName, Bio = @Bio, WebsiteLink = @WebsiteLink, InstagramUrl = @InstagramUrl, FacebookUrl = @FacebookUrl, YoutubeUrl = @YoutubeUrl, ProfileImage = @ProfileImage, AllowMessagesFrom = @AllowMessagesFrom, ShowReadReceipts = @ShowReadReceipts, DateOfBirth = @DateOfBirth, Gender = @Gender WHERE UserId = @UserId";
                    using (var cmd = new SqlCommand(query, connection))
                    {
                        cmd.Parameters.AddWithValue("@UserName", model.UserName ?? "");
                        cmd.Parameters.AddWithValue("@FullName", (object)model.FullName ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Bio", (object)model.Bio ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@WebsiteLink", (object)model.WebsiteLink ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@InstagramUrl", (object)model.InstagramUrl ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@FacebookUrl", (object)model.FacebookUrl ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@YoutubeUrl", (object)model.YoutubeUrl ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@ProfileImage", (object)imageUrl ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@AllowMessagesFrom", model.AllowMessagesFrom ?? "Everyone");
                        cmd.Parameters.AddWithValue("@ShowReadReceipts", model.ShowReadReceipts);
                        cmd.Parameters.AddWithValue("@DateOfBirth", (object)model.DateOfBirth ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Gender", (object)model.Gender ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@UserId", userId);
                        
                        int rowsAffected = await cmd.ExecuteNonQueryAsync();
                        if (rowsAffected == 0)
                        {
                            ModelState.AddModelError("", "Update failed. User not found.");
                            return View(model);
                        }
                    }
                }

                // Refresh Cookie to reflect name change in layout
                string displayName = !string.IsNullOrEmpty(model.FullName) ? model.FullName : model.UserName.Split('@')[0];

                var claims = new List<System.Security.Claims.Claim>
                {
                    new System.Security.Claims.Claim("UserId", userId.ToString()),
                    new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, displayName),
                    new System.Security.Claims.Claim("UserName", model.UserName),
                    new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "User"),
                    new System.Security.Claims.Claim("ProfileImage", !string.IsNullOrEmpty(imageUrl) ? imageUrl : heart.Helpers.ProfileHelper.DefaultNeutral)
                };

                var claimsIdentity = new System.Security.Claims.ClaimsIdentity(claims, "CookieAuth");
                await HttpContext.SignOutAsync("CookieAuth");
                await HttpContext.SignInAsync("CookieAuth", new System.Security.Claims.ClaimsPrincipal(claimsIdentity), new Microsoft.AspNetCore.Authentication.AuthenticationProperties { IsPersistent = true });

                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "An error occurred while saving: " + ex.Message);
                return View(model);
            }
        }

        public async Task<IActionResult> OrderHistory()
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return RedirectToPage("/Login");
            int userId = int.Parse(userIdClaim.Value);

            var model = new OrderHistoryViewModel();
            model.Purchases = new List<Order>();
            model.Sales = new List<Order>();

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Fetch Purchases
                string buyQuery = "SELECT * FROM Orders WHERE BuyerId = @UserId ORDER BY OrderDate DESC";
                using (var cmd = new SqlCommand(buyQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            model.Purchases.Add(MapOrder(reader));
                        }
                    }
                }

                // Fetch Sales
                string sellQuery = "SELECT * FROM Orders WHERE SellerId = @UserId ORDER BY OrderDate DESC";
                using (var cmd = new SqlCommand(sellQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            model.Sales.Add(MapOrder(reader));
                        }
                    }
                }
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> GetFollowers(int userId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            int currentUserId = currentUserIdClaim != null ? int.Parse(currentUserIdClaim.Value) : 0;

            try
            {
                var users = new List<object>();
                using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
                {
                    await connection.OpenAsync();
                    var query = @"
                        SELECT u.UserId, u.UserName, u.FullName, u.ProfileImage, u.Gender,
                               CASE WHEN f2.FollowId IS NOT NULL THEN 1 ELSE 0 END as IsFollowing,
                               CASE WHEN f3.FollowId IS NOT NULL THEN 1 ELSE 0 END as IsFollower
                        FROM Users u
                        INNER JOIN Follows f ON u.UserId = f.FollowerId
                        LEFT JOIN Follows f2 ON u.UserId = f2.FollowingId AND f2.FollowerId = @CurrentUserId
                        LEFT JOIN Follows f3 ON u.UserId = f3.FollowerId AND f3.FollowingId = @CurrentUserId
                        WHERE f.FollowingId = @UserId";

                    using (var cmd = new SqlCommand(query, connection))
                    {
                        cmd.Parameters.AddWithValue("@UserId", userId);
                        cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (reader.Read())
                            {
                                string userName = reader["UserName"].ToString();
                                string fullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString() : "";
                                string displayName = !string.IsNullOrEmpty(fullName) ? fullName : userName.Split('@')[0];

                                users.Add(new
                                {
                                    userId = (int)reader["UserId"],
                                    userName = userName,
                                    displayName = displayName,
                                    profileImage = !string.IsNullOrEmpty(reader["ProfileImage"]?.ToString()) ? reader["ProfileImage"].ToString() : heart.Helpers.ProfileHelper.GetDefaultProfileImage(reader["Gender"]?.ToString()),
                                    isFollowing = (int)reader["IsFollowing"] == 1,
                                    isFollower = (int)reader["IsFollower"] == 1
                                });
                            }
                        }
                    }
                }
                return Json(new { success = true, users });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetFollowing(int userId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            int currentUserId = currentUserIdClaim != null ? int.Parse(currentUserIdClaim.Value) : 0;

            try
            {
                var users = new List<object>();
                using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
                {
                    await connection.OpenAsync();
                    var query = @"
                        SELECT u.UserId, u.UserName, u.FullName, u.ProfileImage, u.Gender,
                               CASE WHEN f2.FollowId IS NOT NULL THEN 1 ELSE 0 END as IsFollowing,
                               CASE WHEN f3.FollowId IS NOT NULL THEN 1 ELSE 0 END as IsFollower
                        FROM Users u
                        INNER JOIN Follows f ON u.UserId = f.FollowingId
                        LEFT JOIN Follows f2 ON u.UserId = f2.FollowingId AND f2.FollowerId = @CurrentUserId
                        LEFT JOIN Follows f3 ON u.UserId = f3.FollowerId AND f3.FollowingId = @CurrentUserId
                        WHERE f.FollowerId = @UserId";

                    using (var cmd = new SqlCommand(query, connection))
                    {
                        cmd.Parameters.AddWithValue("@UserId", userId);
                        cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (reader.Read())
                            {
                                string userName = reader["UserName"].ToString();
                                string fullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString() : "";
                                string displayName = !string.IsNullOrEmpty(fullName) ? fullName : userName.Split('@')[0];

                                users.Add(new
                                {
                                    userId = (int)reader["UserId"],
                                    userName = userName,
                                    displayName = displayName,
                                    profileImage = !string.IsNullOrEmpty(reader["ProfileImage"]?.ToString()) ? reader["ProfileImage"].ToString() : heart.Helpers.ProfileHelper.GetDefaultProfileImage(reader["Gender"]?.ToString()),
                                    isFollowing = (int)reader["IsFollowing"] == 1,
                                    isFollower = (int)reader["IsFollower"] == 1
                                });
                            }
                        }
                    }
                }
                return Json(new { success = true, users });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        private Order MapOrder(SqlDataReader reader)
        {
            return new Order
            {
                OrderId = (int)reader["OrderId"],
                BuyerId = (int)reader["BuyerId"],
                SellerId = (int)reader["SellerId"],
                ItemId = (int)reader["ItemId"],
                ItemTitle = reader["ItemTitle"].ToString(),
                Amount = (decimal)reader["Amount"],
                OrderDate = (DateTime)reader["OrderDate"],
                Status = reader["Status"].ToString()
            };
        }

        [Microsoft.AspNetCore.Authorization.Authorize]
        public async Task<IActionResult> Dashboard()
        {
            var userIdStr = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdStr)) return RedirectToPage("/Login");
            int userId = int.Parse(userIdStr);

            var model = new DashboardViewModel { UserId = userId };

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                
                // Get User Info
                var userQuery = "SELECT UserName, ProfileImage, Gender, CanMonetize, MonetizationStatus, EarningsBalance, WithdrawnAmount FROM Users WHERE UserId = @UserId";
                using (var cmd = new SqlCommand(userQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            model.UserName = reader["UserName"].ToString();
                            model.ProfileImage = !string.IsNullOrEmpty(reader["ProfileImage"]?.ToString()) ? reader["ProfileImage"].ToString() : heart.Helpers.ProfileHelper.GetDefaultProfileImage(reader["Gender"]?.ToString());
                            model.MonetizationStatus = reader["MonetizationStatus"]?.ToString() ?? "None";
                            model.EarningsBalance = reader["EarningsBalance"] != DBNull.Value ? Convert.ToDecimal(reader["EarningsBalance"]) : 0.00m;
                            model.WithdrawnAmount = reader["WithdrawnAmount"] != DBNull.Value ? Convert.ToDecimal(reader["WithdrawnAmount"]) : 0.00m;
                            model.IsMonetized = (bool)reader["CanMonetize"];
                        }
                    }
                }

                // Get Eligibility Stats
                var eligibilityQuery = @"
                    SELECT 
                        (SELECT COUNT(*) FROM Follows WHERE FollowingId = @UserId) as Followers,
                        (SELECT COUNT(*) FROM Posts WHERE UserId = @UserId AND CreatedAt >= DATEADD(day, -7, GETDATE())) as WeeklyUploads,
                        (SELECT ISNULL(SUM(ISNULL(ViewCount, 0)), 0) FROM Posts WHERE UserId = @UserId AND (LOWER(PostType) LIKE 'reel%')) as ReelViews,
                        (SELECT ISNULL(SUM(ISNULL(WatchTimeSeconds, 0)), 0) FROM Posts WHERE UserId = @UserId AND (LOWER(PostType) LIKE 'video%' OR LOWER(PostType) = 'tutorial')) as WatchTime
                ";
                using (var cmd = new SqlCommand(eligibilityQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            model.FollowersCount = Convert.ToInt32(reader["Followers"]);
                            model.WeeklyUploadsCount = Convert.ToInt32(reader["WeeklyUploads"]);
                            model.TotalReelViews = Convert.ToInt32(reader["ReelViews"]);
                            model.LongVideoWatchHours = Convert.ToDouble(reader["WatchTime"]) / 3600.0; // Precise hours
                        }
                    }
                }

                // Determine eligibility (Instagram/YouTube style)
                // Thresholds: 10 followers AND 3 weekly uploads AND (1 watch hour OR 20 reel views)
                model.IsEligibleForMonetization = 
                    model.FollowersCount >= 10 && 
                    model.WeeklyUploadsCount >= 3 && 
                    (model.LongVideoWatchHours >= 1 || model.TotalReelViews >= 20);

                // Get Orders/Revenue
                var orderQuery = "SELECT COUNT(OrderId) as OrderCount, ISNULL(SUM(Amount), 0) as Revenue FROM Orders WHERE SellerId = @UserId";
                using (var cmd = new SqlCommand(orderQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            model.TotalOrdersReceived = reader["OrderCount"] != DBNull.Value ? Convert.ToInt32(reader["OrderCount"]) : 0;
                            model.TotalRevenue = reader["Revenue"] != DBNull.Value ? Convert.ToDecimal(reader["Revenue"]) : 0m;
                        }
                    }
                }

                // Get Posts with aggregated metrics
                var postsQuery = @"
                    SELECT 
                        p.PostId, p.Title, p.ImageUrl, p.VideoUrl, p.PostType, p.CreatedAt,
                        ISNULL(p.ViewCount, 0) as ViewCount, 
                        ISNULL(p.LikesCount, 0) as LikesCount, 
                        ISNULL(p.CommentsCount, 0) as CommentsCount, 
                        ISNULL(p.ShareCount, 0) as ShareCount,
                        (SELECT COUNT(*) FROM SavedPosts sp WHERE sp.PostId = p.PostId) as SavedCount,
                        (SELECT COUNT(*) FROM Comments c WHERE c.PostId = p.PostId AND c.ParentCommentId IS NOT NULL) as RepliedCount
                    FROM Posts p
                    WHERE p.UserId = @UserId
                    ORDER BY p.CreatedAt DESC";

                using (var cmd = new SqlCommand(postsQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            var postItem = new DashboardPostItemViewModel
                            {
                                PostId = reader["PostId"] != DBNull.Value ? Convert.ToInt32(reader["PostId"]) : 0,
                                Title = reader["Title"]?.ToString() ?? "",
                                PostType = reader["PostType"]?.ToString() ?? "",
                                CreatedAt = reader["CreatedAt"] != DBNull.Value ? (DateTime)reader["CreatedAt"] : DateTime.MinValue,
                                Views = reader["ViewCount"] != DBNull.Value ? Convert.ToInt32(reader["ViewCount"]) : 0,
                                Likes = reader["LikesCount"] != DBNull.Value ? Convert.ToInt32(reader["LikesCount"]) : 0,
                                Comments = reader["CommentsCount"] != DBNull.Value ? Convert.ToInt32(reader["CommentsCount"]) : 0,
                                Shares = reader["ShareCount"] != DBNull.Value ? Convert.ToInt32(reader["ShareCount"]) : 0,
                                Saves = reader["SavedCount"] != DBNull.Value ? Convert.ToInt32(reader["SavedCount"]) : 0,
                                RepliedComments = reader["RepliedCount"] != DBNull.Value ? Convert.ToInt32(reader["RepliedCount"]) : 0
                            };

                            postItem.MediaUrl = postItem.PostType == "Post" || postItem.PostType == "Artwork" ? reader["ImageUrl"]?.ToString() : reader["VideoUrl"]?.ToString();
                            if (string.IsNullOrEmpty(postItem.MediaUrl)) postItem.MediaUrl = reader["ImageUrl"]?.ToString(); // Fallback
                            
                            model.Posts.Add(postItem);

                            // Add to totals
                            model.TotalPosts++;
                            model.TotalViews += postItem.Views;
                            model.TotalLikes += postItem.Likes;
                            model.TotalComments += postItem.Comments;
                            model.TotalShares += postItem.Shares;
                            model.TotalSaved += postItem.Saves;
                        }
                    }
                }
            }

            // Calculate dynamic earnings if monetized based on overall views and watch hours, minus what has already been withdrawn
            if (model.IsMonetized)
            {
                decimal totalDynamicEarnings = (model.TotalViews * 0.50m) + (Convert.ToDecimal(model.LongVideoWatchHours) * 10.00m);
                model.EarningsBalance = totalDynamicEarnings - model.WithdrawnAmount;
                if (model.EarningsBalance < 0.00m) model.EarningsBalance = 0.00m;
            }

            return View(model);
        }

        [HttpPost]
        [Microsoft.AspNetCore.Authorization.Authorize]
        public async Task<IActionResult> ApplyForMonetization()
        {
            var userIdStr = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdStr)) return RedirectToPage("/Login");
            int userId = int.Parse(userIdStr);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                
                // Set MonetizationStatus = 'Pending' for user
                string updateQuery = "UPDATE Users SET MonetizationStatus = 'Pending' WHERE UserId = @UserId";
                using (var cmd = new SqlCommand(updateQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    await cmd.ExecuteNonQueryAsync();
                }
            }

            return RedirectToAction("Dashboard");
        }

        [HttpPost]
        [Microsoft.AspNetCore.Authorization.Authorize]
        public async Task<IActionResult> WithdrawEarnings(string transferMethod, string? upiId, string? bankName, string? accNumber, string? accHolderName, string? ifscCode)
        {
            var userIdStr = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdStr)) return RedirectToPage("/Login");
            int userId = int.Parse(userIdStr);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // 1. Get User dynamic statistics (Total Views, Watch Hours, and current WithdrawnAmount)
                int totalViews = 0;
                double watchTimeSeconds = 0;
                decimal withdrawnAmount = 0m;
                bool canMonetize = false;

                string statsQuery = @"
                    SELECT 
                        u.CanMonetize,
                        ISNULL(u.WithdrawnAmount, 0) as WithdrawnAmount,
                        ISNULL((SELECT SUM(ISNULL(ViewCount, 0)) FROM Posts WHERE UserId = u.UserId), 0) as TotalViews,
                        ISNULL((SELECT SUM(ISNULL(WatchTimeSeconds, 0)) FROM Posts WHERE UserId = u.UserId AND (LOWER(PostType) LIKE 'video%' OR LOWER(PostType) = 'tutorial')), 0) as WatchTime
                    FROM Users u
                    WHERE u.UserId = @UserId";

                using (var cmd = new SqlCommand(statsQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            canMonetize = (bool)reader["CanMonetize"];
                            withdrawnAmount = Convert.ToDecimal(reader["WithdrawnAmount"]);
                            totalViews = Convert.ToInt32(reader["TotalViews"]);
                            watchTimeSeconds = Convert.ToDouble(reader["WatchTime"]);
                        }
                    }
                }

                if (!canMonetize)
                {
                    TempData["WithdrawError"] = "Your account is not approved for monetization payout.";
                    return RedirectToAction("Dashboard");
                }

                // 2. Compute available balance
                decimal totalDynamicEarnings = (totalViews * 0.50m) + (Convert.ToDecimal(watchTimeSeconds / 3600.0) * 10.00m);
                decimal availableBalance = totalDynamicEarnings - withdrawnAmount;

                if (availableBalance <= 0.05m)
                {
                    TempData["WithdrawError"] = "Insufficient balance to initiate transfer.";
                    return RedirectToAction("Dashboard");
                }

                // 3. Save new payout details (if UPI) and increase WithdrawnAmount
                string updateQuery = @"
                    UPDATE Users 
                    SET WithdrawnAmount = WithdrawnAmount + @Amount" 
                    + (transferMethod == "UPI" && !string.IsNullOrEmpty(upiId) ? ", PaymentUpiId = @UpiId" : "") + 
                    " WHERE UserId = @UserId";

                using (var cmd = new SqlCommand(updateQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@Amount", availableBalance);
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    if (transferMethod == "UPI" && !string.IsNullOrEmpty(upiId))
                    {
                        cmd.Parameters.AddWithValue("@UpiId", upiId);
                    }
                    await cmd.ExecuteNonQueryAsync();
                }

                // 4. Set Success Message
                string details = transferMethod == "UPI" ? $"UPI ID ({upiId})" : $"Bank Account ({accNumber} at {bankName})";
                TempData["WithdrawSuccess"] = $"Transfer initiated successfully! RS {availableBalance.ToString("N2")} has been sent to your {details}. Money will be credited in 24 hours.";
            }

            return RedirectToAction("Dashboard");
        }
    }

    // ViewModels
    public class UserProfileViewModel
    {
        public int ProfileUserId { get; set; }
        public bool IsOwnProfile { get; set; }
        public bool IsFollowing { get; set; }
        public string UserName { get; set; }
        public string FullName { get; set; }
        public string ProfileImage { get; set; }
        public string Bio { get; set; }
        public string WebsiteLink { get; set; }
        public string InstagramUrl { get; set; }
        public string FacebookUrl { get; set; }
        public string YoutubeUrl { get; set; }
        public string Role { get; set; }
        public int Followers { get; set; }
        public int Following { get; set; }
        public int PostCount { get; set; }
        public bool IsMonetized { get; set; }
        public bool HasActiveStories { get; set; }
        public List<Post> Posts { get; set; }
        public List<Post> Reels { get; set; }
        public List<Post> Videos { get; set; }
        public List<Post> Mentions { get; set; }
        public List<Post> SavedPosts { get; set; }
        public string AllowMessagesFrom { get; set; }
        public bool ShowReadReceipts { get; set; }
    }

    public class ArtistDashboardViewModel
    {
        public int TotalWatchHours { get; set; }
        public int Followers { get; set; }
        public int TotalReach { get; set; }
        public bool IsMonetized { get; set; }
    }

    public class ProfileEditModel
    {
        public string UserName { get; set; }
        public string FullName { get; set; }
        public string? Bio { get; set; }
        [Url(ErrorMessage = "Please enter a valid URL")]
        public string? WebsiteLink { get; set; }
        [Url(ErrorMessage = "Please enter a valid Instagram URL")]
        public string? InstagramUrl { get; set; }
        [Url(ErrorMessage = "Please enter a valid Facebook URL")]
        public string? FacebookUrl { get; set; }
        [Url(ErrorMessage = "Please enter a valid YouTube URL")]
        public string? YoutubeUrl { get; set; }
        public IFormFile ProfileImage { get; set; }
        public string ExistingImageUrl { get; set; }
        public string AllowMessagesFrom { get; set; }
        public bool ShowReadReceipts { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public string? Gender { get; set; }
    }

    public class OrderHistoryViewModel
    {
        public List<Order> Purchases { get; set; }
        public List<Order> Sales { get; set; }
    }

    public class ToggleSaveModel { public int PostId { get; set; } }
    public class CommentModel { public int PostId { get; set; } public int CommentId { get; set; } public string CommentText { get; set; } public int? ParentCommentId { get; set; } }

    public class AdminProfileViewModel
    {
        public string FullName { get; set; } = "";
        public string UserName { get; set; } = "";
        public string Email { get; set; } = "";
        public string ProfileImage { get; set; } = "";
        public int TotalUserCount { get; set; }
        public int ActiveUserCount { get; set; }
        public int TotalPostCount { get; set; }
        public int TotalOrderCount { get; set; }
        public decimal TotalRevenue { get; set; }
        public int UnreadNotifications { get; set; }
    }

}
