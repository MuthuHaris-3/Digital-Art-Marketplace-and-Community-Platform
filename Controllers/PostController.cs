using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using heart.Models;

namespace heart.Controllers
{
    public class PostController : Controller
    {
        private readonly IConfiguration _configuration;

        public PostController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        [HttpGet]
        public IActionResult Create()
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return RedirectToPage("/Login");
            return View();
        }

        [HttpPost]
        [RequestSizeLimit(2147483648)]
        [RequestFormLimits(MultipartBodyLengthLimit = 2147483648)]
        public async Task<IActionResult> Create(string title, string description, string postType, string category, string subCategory, string artTypeDetail, decimal? price, IFormFile file, string tags, float? trimStart, float? trimEnd, bool allowDownload = true, int? stockQuantity = 1, IFormFile? upiQrFile = null, string? upiId = null, bool isForSale = true, IFormFile? coverPhoto = null)
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return RedirectToPage("/Login");

            int currentUserId = int.Parse(userIdClaim.Value);

            // Basic Validation
            if (file == null || file.Length == 0)
            {
                ViewData["Error"] = "Please upload a media file.";
                return View();
            }

            // Story Specific Logic
            if (postType == "Story")
            {
                // Save story file
                string storiesFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "stories");
                if (!Directory.Exists(storiesFolder)) Directory.CreateDirectory(storiesFolder);

                string uniqueFileName = Guid.NewGuid().ToString() + "_" + file.FileName;
                string filePath = Path.Combine(storiesFolder, uniqueFileName);

                using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(fileStream);
                }

                string mediaUrl = "/uploads/stories/" + uniqueFileName;
                string mediaType = file.ContentType.StartsWith("image/") ? "Image" : "Video";
                DateTime expiresAt = DateTime.Now.AddHours(24);

                // DB Insert for Story
                using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
                {
                    await connection.OpenAsync();
                    string query = "INSERT INTO Stories (UserId, MediaUrl, MediaType, ExpiresAt) VALUES (@UserId, @MediaUrl, @MediaType, @ExpiresAt)";
                    using (var cmd = new SqlCommand(query, connection))
                    {
                        cmd.Parameters.AddWithValue("@UserId", currentUserId);
                        cmd.Parameters.AddWithValue("@MediaUrl", mediaUrl);
                        cmd.Parameters.AddWithValue("@MediaType", mediaType);
                        cmd.Parameters.AddWithValue("@ExpiresAt", expiresAt);
                        await cmd.ExecuteNonQueryAsync();
                    }
                }

                return RedirectToAction("Index", "Home");
            }

            // Normal Post/Reel/Video Validation
            if (string.IsNullOrEmpty(title))
            {
                ViewData["Error"] = "Title is required.";
                return View();
            }

            // PostType Validation & Logic
            if (postType != "Post" && postType != "Reel" && postType != "Video")
            {
                postType = "Post"; // Default
            }

            // Category Logic
            if (postType == "Post" && string.IsNullOrEmpty(category))
            {
                ViewData["Error"] = "Category is required for Images.";
                return View();
            }

            // Save File
            string uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "posts");
            if (!Directory.Exists(uploadsFolder)) Directory.CreateDirectory(uploadsFolder);

            string uniquePostFileName = Guid.NewGuid().ToString() + "_" + file.FileName;
            string postFilePath = Path.Combine(uploadsFolder, uniquePostFileName);

            using (var fileStream = new FileStream(postFilePath, FileMode.Create))
            {
                await file.CopyToAsync(fileStream);
            }

            string dbImageUrl = "";
            string dbVideoUrl = "";

            if (postType == "Reel" || postType == "Video")
            {
                dbVideoUrl = "/uploads/posts/" + uniquePostFileName;

                if (postType == "Video" && coverPhoto != null && coverPhoto.Length > 0)
                {
                    string uniqueCoverFileName = Guid.NewGuid().ToString() + "_cover_" + coverPhoto.FileName;
                    string coverFilePath = Path.Combine(uploadsFolder, uniqueCoverFileName);
                    using (var coverStream = new FileStream(coverFilePath, FileMode.Create))
                    {
                        await coverPhoto.CopyToAsync(coverStream);
                    }
                    dbImageUrl = "/uploads/posts/" + uniqueCoverFileName;
                }
            }
            else
            {
                dbImageUrl = "/uploads/posts/" + uniquePostFileName;
            }

            // Save UPI QR File if provided
            string dbUpiQrUrl = null;
            if (upiQrFile != null && upiQrFile.Length > 0)
            {
                string qrFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "qr");
                if (!Directory.Exists(qrFolder)) Directory.CreateDirectory(qrFolder);

                string uniqueQrFileName = Guid.NewGuid().ToString() + "_" + upiQrFile.FileName;
                string qrFilePath = Path.Combine(qrFolder, uniqueQrFileName);

                using (var fileStream = new FileStream(qrFilePath, FileMode.Create))
                {
                    await upiQrFile.CopyToAsync(fileStream);
                }
                dbUpiQrUrl = "/uploads/qr/" + uniqueQrFileName;
            }

            // DB Insert
            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                
                string query = @"
                    INSERT INTO Posts (UserId, Title, Description, ImageUrl, VideoUrl, PostType, Category, SubCategory, ArtTypeDetail, Price, CreatedAt, LikesCount, CommentsCount, IsSold, StockQuantity, UpiQrCodeImage, UpiId, IsForSale)
                    VALUES (@UserId, @Title, @Description, @ImageUrl, @VideoUrl, @PostType, @Category, @SubCategory, @ArtTypeDetail, @Price, GETDATE(), 0, 0, 0, @StockQuantity, @UpiQrCodeImage, @UpiId, @IsForSale);";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    cmd.Parameters.AddWithValue("@Title", title);
                    cmd.Parameters.AddWithValue("@Description", description ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@ImageUrl", string.IsNullOrEmpty(dbImageUrl) ? (object)DBNull.Value : dbImageUrl);
                    cmd.Parameters.AddWithValue("@VideoUrl", string.IsNullOrEmpty(dbVideoUrl) ? (object)DBNull.Value : dbVideoUrl);
                    cmd.Parameters.AddWithValue("@PostType", postType);
                    cmd.Parameters.AddWithValue("@Category", category ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@SubCategory", subCategory ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@ArtTypeDetail", artTypeDetail ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@Price", price ?? 0);
                    cmd.Parameters.AddWithValue("@StockQuantity", stockQuantity ?? 1);
                    cmd.Parameters.AddWithValue("@UpiQrCodeImage", string.IsNullOrEmpty(dbUpiQrUrl) ? (object)DBNull.Value : dbUpiQrUrl);
                    cmd.Parameters.AddWithValue("@UpiId", upiId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@IsForSale", isForSale);

                    await cmd.ExecuteNonQueryAsync();
                }
            }

            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return RedirectToPage("/Login");
            int currentUserId = int.Parse(userIdClaim.Value);

            Post post = null;
            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                string query = "SELECT * FROM Posts WHERE PostId = @PostId";
                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", id);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            if ((int)reader["UserId"] != currentUserId) return Forbid();

                            post = new Post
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
                                AllowDownload = true, // Default since column missing
                                StockQuantity = reader["StockQuantity"] != DBNull.Value ? (int)reader["StockQuantity"] : 1,
                                UpiQrCodeImage = reader["UpiQrCodeImage"] != DBNull.Value ? reader["UpiQrCodeImage"].ToString() : null,
                                UpiId = reader["UpiId"] != DBNull.Value ? reader["UpiId"].ToString() : null,
                                IsForSale = reader["IsForSale"] != DBNull.Value ? (bool)reader["IsForSale"] : true,
                                ArtTypeDetail = reader["ArtTypeDetail"] != DBNull.Value ? reader["ArtTypeDetail"].ToString() : null
                            };
                        }
                    }
                }
            }

            if (post == null) return NotFound();
            return View(post);
        }

        [HttpPost]
        [RequestSizeLimit(2147483648)]
        [RequestFormLimits(MultipartBodyLengthLimit = 2147483648)]
        public async Task<IActionResult> Edit(int id, string title, string description, string postType, string category, string subCategory, string artTypeDetail, decimal? price, IFormFile? file = null, float? trimStart = null, float? trimEnd = null, bool allowDownload = true, int? stockQuantity = 1, IFormFile? upiQrFile = null, string? upiId = null, bool isForSale = true, IFormFile? coverPhoto = null)
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return RedirectToPage("/Login");
            int currentUserId = int.Parse(userIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Security Check
                string checkQuery = "SELECT UserId, ImageUrl, VideoUrl, UpiQrCodeImage FROM Posts WHERE PostId = @PostId";
                string existingImageUrl = "";
                string existingVideoUrl = "";
                string existingUpiQrUrl = null;
                using (var cmd = new SqlCommand(checkQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", id);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            if ((int)reader["UserId"] != currentUserId) return Forbid();
                            existingImageUrl = reader["ImageUrl"] != DBNull.Value ? reader["ImageUrl"].ToString() : "";
                            existingVideoUrl = reader["VideoUrl"] != DBNull.Value ? reader["VideoUrl"].ToString() : "";
                            existingUpiQrUrl = reader["UpiQrCodeImage"] != DBNull.Value ? reader["UpiQrCodeImage"].ToString() : null;
                        }
                        else return NotFound();
                    }
                }

                string dbImageUrl = existingImageUrl;
                string dbVideoUrl = existingVideoUrl;

                // Handle New File Upload
                if (file != null && file.Length > 0)
                {
                    string uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "posts");
                    if (!Directory.Exists(uploadsFolder)) Directory.CreateDirectory(uploadsFolder);

                    string uniquePostFileName = Guid.NewGuid().ToString() + "_" + file.FileName;
                    string postFilePath = Path.Combine(uploadsFolder, uniquePostFileName);

                    using (var fileStream = new FileStream(postFilePath, FileMode.Create))
                    {
                        await file.CopyToAsync(fileStream);
                    }

                    if (postType == "Reel" || postType == "Video")
                    {
                        dbVideoUrl = "/uploads/posts/" + uniquePostFileName;
                        if (string.IsNullOrEmpty(existingVideoUrl)) dbImageUrl = ""; // Clear image if switching to video
                    }
                    else
                    {
                        dbImageUrl = "/uploads/posts/" + uniquePostFileName;
                        dbVideoUrl = ""; // Clear video if switching to image
                    }
                }

                // Handle Cover Photo Upload
                if (postType == "Video" && coverPhoto != null && coverPhoto.Length > 0)
                {
                    string coverFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "posts");
                    if (!Directory.Exists(coverFolder)) Directory.CreateDirectory(coverFolder);

                    string uniqueCoverFileName = Guid.NewGuid().ToString() + "_cover_" + coverPhoto.FileName;
                    string coverFilePath = Path.Combine(coverFolder, uniqueCoverFileName);

                    using (var coverStream = new FileStream(coverFilePath, FileMode.Create))
                    {
                        await coverPhoto.CopyToAsync(coverStream);
                    }
                    dbImageUrl = "/uploads/posts/" + uniqueCoverFileName;
                }

                // Handle UPI QR Upload
                string dbUpiQrUrl = existingUpiQrUrl;
                if (upiQrFile != null && upiQrFile.Length > 0)
                {
                    string qrFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "qr");
                    if (!Directory.Exists(qrFolder)) Directory.CreateDirectory(qrFolder);

                    string uniqueQrFileName = Guid.NewGuid().ToString() + "_" + upiQrFile.FileName;
                    string qrFilePath = Path.Combine(qrFolder, uniqueQrFileName);

                    using (var fileStream = new FileStream(qrFilePath, FileMode.Create))
                    {
                        await upiQrFile.CopyToAsync(fileStream);
                    }
                    dbUpiQrUrl = "/uploads/qr/" + uniqueQrFileName;
                }

                string updateQuery = @"
                    UPDATE Posts
                    SET Title = @Title, Description = @Description, ImageUrl = @ImageUrl, 
                        VideoUrl = @VideoUrl, PostType = @PostType, Category = @Category, 
                        SubCategory = @SubCategory, ArtTypeDetail = @ArtTypeDetail, Price = @Price, StockQuantity = @StockQuantity,
                        UpiQrCodeImage = @UpiQrCodeImage, UpiId = @UpiId, IsForSale = @IsForSale,
                        IsSold = CASE WHEN @StockQuantity > 0 THEN 0 ELSE 1 END
                    WHERE PostId = @PostId";

                using (var cmd = new SqlCommand(updateQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@Title", title);
                    cmd.Parameters.AddWithValue("@Description", description ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@ImageUrl", string.IsNullOrEmpty(dbImageUrl) ? (object)DBNull.Value : dbImageUrl);
                    cmd.Parameters.AddWithValue("@VideoUrl", string.IsNullOrEmpty(dbVideoUrl) ? (object)DBNull.Value : dbVideoUrl);
                    cmd.Parameters.AddWithValue("@PostType", postType);
                    cmd.Parameters.AddWithValue("@Category", category ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@SubCategory", subCategory ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@ArtTypeDetail", artTypeDetail ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@Price", price ?? 0);
                    cmd.Parameters.AddWithValue("@StockQuantity", stockQuantity ?? 1);
                    cmd.Parameters.AddWithValue("@UpiQrCodeImage", string.IsNullOrEmpty(dbUpiQrUrl) ? (object)DBNull.Value : dbUpiQrUrl);
                    cmd.Parameters.AddWithValue("@UpiId", upiId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@IsForSale", isForSale);
                    cmd.Parameters.AddWithValue("@PostId", id);

                    await cmd.ExecuteNonQueryAsync();
                }
            }

            return RedirectToAction("Index", "Profile");
        }

        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return RedirectToPage("/Login");
            int currentUserId = int.Parse(userIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Security Check: Verify post belongs to current user
                string checkQuery = "SELECT UserId FROM Posts WHERE PostId = @PostId";
                using (var cmd = new SqlCommand(checkQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", id);
                    var result = await cmd.ExecuteScalarAsync();
                    if (result == null) return NotFound();
                    if ((int)result != currentUserId) return Forbid();
                }

                // Delete related data atomically using a transaction to avoid foreign key constraints
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        // 1. Delete review replies
                        string deleteReviewReplies = "DELETE FROM ReviewReplies WHERE ReviewId IN (SELECT ReviewId FROM ProductReviews WHERE PostId = @PostId)";
                        using (var cmd = new SqlCommand(deleteReviewReplies, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@PostId", id);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // 2. Delete product reviews
                        string deleteReviews = "DELETE FROM ProductReviews WHERE PostId = @PostId";
                        using (var cmd = new SqlCommand(deleteReviews, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@PostId", id);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // 3. Delete comment likes
                        string deleteCommentLikes = "DELETE FROM CommentLikes WHERE CommentId IN (SELECT CommentId FROM Comments WHERE PostId = @PostId)";
                        using (var cmd = new SqlCommand(deleteCommentLikes, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@PostId", id);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // 4. Delete comment replies (child comments)
                        string deleteCommentReplies = "DELETE FROM Comments WHERE PostId = @PostId AND ParentCommentId IS NOT NULL";
                        using (var cmd = new SqlCommand(deleteCommentReplies, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@PostId", id);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // 5. Delete parent comments
                        string deleteComments = "DELETE FROM Comments WHERE PostId = @PostId";
                        using (var cmd = new SqlCommand(deleteComments, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@PostId", id);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // 6. Delete cart items
                        string deleteCart = "DELETE FROM CartItems WHERE PostId = @PostId";
                        using (var cmd = new SqlCommand(deleteCart, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@PostId", id);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // 7. Delete saved posts
                        string deleteSaved = "DELETE FROM SavedPosts WHERE PostId = @PostId";
                        using (var cmd = new SqlCommand(deleteSaved, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@PostId", id);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // 8. Delete likes
                        string deleteLikes = "DELETE FROM Likes WHERE PostId = @PostId";
                        using (var cmd = new SqlCommand(deleteLikes, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@PostId", id);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // 9. Delete post mentions
                        string deleteMentions = "DELETE FROM PostMentions WHERE PostId = @PostId";
                        using (var cmd = new SqlCommand(deleteMentions, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@PostId", id);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // 10. Delete the post itself
                        string deletePost = "DELETE FROM Posts WHERE PostId = @PostId";
                        using (var cmd = new SqlCommand(deletePost, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@PostId", id);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        transaction.Commit();
                    }
                    catch (Exception)
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }

            return RedirectToAction("Index", "Profile");
        }

        [HttpGet]
        public async Task<IActionResult> GetReelsFeed(int? startingPostId, string postType = "Reel", int? userId = null)
        {
            var reels = new List<Post>();
            int currentUserId = 0;
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim != null) currentUserId = int.Parse(userIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // 1. Get the starting post if provided
                if (startingPostId.HasValue)
                {
                    reels.AddRange(await GetReelsById(connection, startingPostId.Value, currentUserId, postType));
                }

                // 2. Get more reels (excluding starting one)
                string query = @"
                    SELECT TOP 20 p.PostId, p.Title, p.Description, p.VideoUrl, p.PostType, 
                           p.Category, p.SubCategory, p.LikesCount, p.CommentsCount, p.ViewCount, p.CreatedAt, p.UserId,
                           u.UserName, u.FullName, u.ProfileImage as ArtistProfileImage, u.Gender as ArtistGender,
                           CASE WHEN l.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLiked,
                           CASE WHEN f.FollowId IS NOT NULL THEN 1 ELSE 0 END as IsFollowing,
                           CASE WHEN s.SavedPostId IS NOT NULL THEN 1 ELSE 0 END as IsSaved
                    FROM Posts p
                    INNER JOIN Users u ON p.UserId = u.UserId
                    LEFT JOIN Likes l ON p.PostId = l.PostId AND l.UserId = @CurrentUserId
                    LEFT JOIN Follows f ON p.UserId = f.FollowingId AND f.FollowerId = @CurrentUserId
                    LEFT JOIN SavedPosts s ON p.PostId = s.PostId AND s.UserId = @CurrentUserId
                    WHERE (p.PostType IN ('Reel', 'Video', 'Tutorial') OR (p.VideoUrl IS NOT NULL AND p.VideoUrl <> '')) " + 
                    (startingPostId.HasValue ? " AND p.PostId <> @StartingPostId " : "") +
                    (userId.HasValue ? " AND p.UserId = @UserId " : "") +
                    " ORDER BY p.CreatedAt DESC";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                    cmd.Parameters.AddWithValue("@PostType", postType);
                    if (startingPostId.HasValue) cmd.Parameters.AddWithValue("@StartingPostId", startingPostId.Value);
                    if (userId.HasValue) cmd.Parameters.AddWithValue("@UserId", userId.Value);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            reels.Add(MapPost(reader));
                        }
                    }
                }
            }

            return Json(new { success = true, reels });
        }

        private async Task<List<Post>> GetReelsById(SqlConnection connection, int postId, int currentUserId, string postType)
        {
            var list = new List<Post>();
            string query = @"
                SELECT p.PostId, p.Title, p.Description, p.VideoUrl, p.PostType, 
                       p.Category, p.SubCategory, p.LikesCount, p.CommentsCount, p.ViewCount, p.CreatedAt, p.UserId,
                       u.UserName, u.FullName, u.ProfileImage as ArtistProfileImage, u.Gender as ArtistGender,
                       CASE WHEN l.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLiked,
                       CASE WHEN f.FollowId IS NOT NULL THEN 1 ELSE 0 END as IsFollowing,
                       CASE WHEN s.SavedPostId IS NOT NULL THEN 1 ELSE 0 END as IsSaved
                FROM Posts p
                INNER JOIN Users u ON p.UserId = u.UserId
                LEFT JOIN Likes l ON p.PostId = l.PostId AND l.UserId = @CurrentUserId
                LEFT JOIN Follows f ON p.UserId = f.FollowingId AND f.FollowerId = @CurrentUserId
                LEFT JOIN SavedPosts s ON p.PostId = s.PostId AND s.UserId = @CurrentUserId
                WHERE p.PostId = @PostId AND (p.PostType IN ('Reel', 'Video', 'Tutorial') OR (p.VideoUrl IS NOT NULL AND p.VideoUrl <> ''))";

            using (var cmd = new SqlCommand(query, connection))
            {
                cmd.Parameters.AddWithValue("@PostId", postId);
                cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                cmd.Parameters.AddWithValue("@PostType", postType);
                using (var reader = await cmd.ExecuteReaderAsync())
                {
                    if (reader.Read()) list.Add(MapPost(reader));
                }
            }
            return list;
        }

        [HttpPost]
        public async Task<IActionResult> TrackView([FromBody] PostViewRequest request)
        {
            if (request == null || request.PostId <= 0) return Json(new { success = false });

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                var query = @"
                    UPDATE Posts 
                    SET ViewCount = ViewCount + @ViewInc,
                        WatchTimeSeconds = WatchTimeSeconds + @Duration
                    WHERE PostId = @PostId;

                    UPDATE u
                    SET u.EarningsBalance = u.EarningsBalance + (CAST(@ViewInc AS DECIMAL(18,2)) * 0.50) + (CAST(@Duration AS DECIMAL(18,4)) * (10.00 / 3600.0))
                    FROM Users u
                    INNER JOIN Posts p ON u.UserId = p.UserId
                    WHERE p.PostId = @PostId AND u.CanMonetize = 1;";
                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", request.PostId);
                    cmd.Parameters.AddWithValue("@Duration", request.Duration ?? 0);
                    cmd.Parameters.AddWithValue("@ViewInc", request.IncrementView ? 1 : 0);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            return Json(new { success = true });
        }

        public class PostViewRequest
        {
            public int PostId { get; set; }
            public int? Duration { get; set; } // Seconds
            public bool IncrementView { get; set; } = false;
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            Post post = null;
            var comments = new List<CommentViewModel>();
            int currentUserId = 0;
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim != null) currentUserId = int.Parse(userIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // 1. Get Post Details
                string postQuery = @"
                    SELECT p.PostId, p.Title, p.Description, p.ImageUrl, p.VideoUrl, p.PostType, 
                           p.Category, p.SubCategory, p.Price, p.IsSold, p.StockQuantity, p.IsForSale, p.LikesCount, p.CommentsCount, p.CreatedAt, p.UserId,
                           u.UserName, u.FullName, u.ProfileImage as ArtistProfileImage, u.Gender as ArtistGender,
                           (SELECT ISNULL(SUM(Quantity), 0) FROM Orders WHERE ItemId = p.PostId) as SoldCount,
                           CASE WHEN l.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLiked,
                           CASE WHEN f.FollowId IS NOT NULL THEN 1 ELSE 0 END as IsFollowing,
                           CASE WHEN s.SavedPostId IS NOT NULL THEN 1 ELSE 0 END as IsSaved
                    FROM Posts p
                    INNER JOIN Users u ON p.UserId = u.UserId
                    LEFT JOIN Likes l ON p.PostId = l.PostId AND l.UserId = @CurrentUserId
                    LEFT JOIN Follows f ON p.UserId = f.FollowingId AND f.FollowerId = @CurrentUserId
                    LEFT JOIN SavedPosts s ON p.PostId = s.PostId AND s.UserId = @CurrentUserId
                    WHERE p.PostId = @PostId";

                using (var cmd = new SqlCommand(postQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", id);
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
                                StockQuantity = (int)reader["StockQuantity"],
                                IsForSale = reader["IsForSale"] != DBNull.Value ? (bool)reader["IsForSale"] : true,
                                SoldCount = (int)reader["SoldCount"],
                                LikesCount = (int)reader["LikesCount"],
                                CommentsCount = (int)reader["CommentsCount"],
                                CreatedAt = (DateTime)reader["CreatedAt"],
                                ArtistName = artistDisplayName,
                                ArtistProfileImage = reader["ArtistProfileImage"] != DBNull.Value ? reader["ArtistProfileImage"].ToString() : heart.Helpers.ProfileHelper.GetDefaultProfileImage(reader["ArtistGender"].ToString()),
                                IsLiked = (int)reader["IsLiked"] == 1,
                                IsFollowing = (int)reader["IsFollowing"] == 1,
                                IsSaved = (int)reader["IsSaved"] == 1
                            };
                        }
                    }
                }

                if (post == null) return NotFound();

                // 2. Get Comments with Like Status and Author Heart
                string commentQuery = @"
                    SELECT c.CommentId, c.UserId, c.CommentText, c.CreatedAt, c.ParentCommentId, c.LikesCount,
                           u.UserName, u.ProfileImage,
                           CASE WHEN cl_curr.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLiked,
                           CASE WHEN cl_auth.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLikedByAuthor,
                           (SELECT ProfileImage FROM Users WHERE UserId = @PostOwnerId) as PostOwnerProfileImage
                    FROM Comments c
                    INNER JOIN Users u ON c.UserId = u.UserId
                    LEFT JOIN CommentLikes cl_curr ON c.CommentId = cl_curr.CommentId AND cl_curr.UserId = @CurrentUserId
                    LEFT JOIN CommentLikes cl_auth ON c.CommentId = cl_auth.CommentId AND cl_auth.UserId = @PostOwnerId
                    WHERE c.PostId = @PostId
                    ORDER BY c.CreatedAt ASC";

                using (var cmd = new SqlCommand(commentQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", id);
                    cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                    cmd.Parameters.AddWithValue("@PostOwnerId", post.UserId);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            comments.Add(new CommentViewModel
                            {
                                CommentId = (int)reader["CommentId"],
                                UserId = (int)reader["UserId"],
                                UserName = reader["UserName"].ToString(),
                                ProfileImage = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : heart.Helpers.ProfileHelper.DefaultNeutral,
                                CommentText = reader["CommentText"].ToString(),
                                CreatedAt = (DateTime)reader["CreatedAt"],
                                ParentCommentId = reader["ParentCommentId"] != DBNull.Value ? (int)reader["ParentCommentId"] : (int?)null,
                                LikesCount = (int)reader["LikesCount"],
                                IsLiked = (int)reader["IsLiked"] == 1,
                                IsLikedByAuthor = (int)reader["IsLikedByAuthor"] == 1,
                                PostOwnerProfileImage = reader["PostOwnerProfileImage"] != DBNull.Value ? reader["PostOwnerProfileImage"].ToString() : heart.Helpers.ProfileHelper.DefaultNeutral
                            });
                        }
                    }
                }
            }

            ViewBag.Comments = comments;
            return View(post);
        }

        private Post MapPost(SqlDataReader reader)
        {
            string userName = reader["UserName"].ToString();
            string fullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString() : "";
            string artistDisplayName = !string.IsNullOrEmpty(fullName) ? fullName : userName.Split('@')[0];

            return new Post
            {
                PostId = (int)reader["PostId"],
                UserId = (int)reader["UserId"],
                Title = reader["Title"].ToString(),
                Description = reader["Description"] != DBNull.Value ? reader["Description"].ToString() : "",
                VideoUrl = reader["VideoUrl"] != DBNull.Value ? reader["VideoUrl"].ToString() : "",
                PostType = reader["PostType"].ToString(),
                Category = reader["Category"] != DBNull.Value ? reader["Category"].ToString() : "",
                SubCategory = reader["SubCategory"] != DBNull.Value ? reader["SubCategory"].ToString() : "",
                LikesCount = (int)reader["LikesCount"],
                CommentsCount = (int)reader["CommentsCount"],
                ViewCount = (int)reader["ViewCount"],
                CreatedAt = (DateTime)reader["CreatedAt"],
                ArtistName = artistDisplayName,
                ArtistProfileImage = reader["ArtistProfileImage"] != DBNull.Value ? reader["ArtistProfileImage"].ToString() : heart.Helpers.ProfileHelper.GetDefaultProfileImage(reader["ArtistGender"].ToString()),
                IsLiked = (int)reader["IsLiked"] == 1,
                IsFollowing = (int)reader["IsFollowing"] == 1,
                IsSaved = (int)reader["IsSaved"] == 1
            };
        }
    }
}
