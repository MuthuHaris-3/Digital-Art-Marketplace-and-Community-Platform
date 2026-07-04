using System.Diagnostics;
using heart.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.SqlClient;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;

namespace heart.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly IConfiguration _configuration;
        private readonly heart.Services.NotificationService _notificationService;

        public HomeController(ILogger<HomeController> logger, IConfiguration configuration, heart.Services.NotificationService notificationService)
        {
            _logger = logger;
            _configuration = configuration;
            _notificationService = notificationService;
        }

        public async Task<IActionResult> Index(string searchString)
        {
            await _notificationService.SendBirthdayNotificationsAsync();
            var posts = new List<Post>();
            int currentUserId = 0;
            
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim != null)
            {
                currentUserId = int.Parse(userIdClaim.Value);
            }

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Base Query
                string query = @"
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
                    WHERE 1=1";

                if (!string.IsNullOrEmpty(searchString))
                {
                    query += @" AND (
                        p.Title LIKE @Search 
                        OR p.Description LIKE @Search 
                        OR u.UserName LIKE @Search 
                        OR u.FullName LIKE @Search 
                        OR p.Category LIKE @Search 
                        OR p.SubCategory LIKE @Search
                    )";
                }

                query += " ORDER BY p.CreatedAt DESC";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                    if (!string.IsNullOrEmpty(searchString))
                    {
                        cmd.Parameters.AddWithValue("@Search", "%" + searchString + "%");
                    }

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            string userName = reader["UserName"].ToString();
                            string fullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString() : "";
                            string artistDisplayName = !string.IsNullOrEmpty(fullName) ? fullName : userName.Split('@')[0];

                            posts.Add(new Post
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
                            });
                        }
                    }
                }

                // --- Fetch Active Stories ---
                var storyUsers = new List<StoryUserViewModel>();
                string storyQuery = @"
                    SELECT DISTINCT u.UserId, u.UserName, u.FullName, u.ProfileImage, u.Gender
                    FROM Stories s
                    INNER JOIN Users u ON s.UserId = u.UserId
                    WHERE s.ExpiresAt > GETDATE()
                    ORDER BY u.UserName";

                using (var cmd = new SqlCommand(storyQuery, connection))
                {
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            string userName = reader["UserName"].ToString();
                            string fullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString() : "";
                            string storyDisplayName = !string.IsNullOrEmpty(fullName) ? fullName : userName.Split('@')[0];

                            storyUsers.Add(new StoryUserViewModel
                            {
                                UserId = (int)reader["UserId"],
                                UserName = storyDisplayName,
                                ProfileImage = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : heart.Helpers.ProfileHelper.GetDefaultProfileImage(reader["Gender"].ToString())
                            });
                        }
                    }
                }
                ViewBag.StoryUsers = storyUsers;
            }

            return View(posts);
        }

        public async Task<IActionResult> Category(string type, string cat, string sub)
        {
            var posts = new List<Post>();
            int currentUserId = 0;
            
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim != null)
            {
                currentUserId = int.Parse(userIdClaim.Value);
            }

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                string query = @"
                    SELECT p.PostId, p.Title, p.Description, p.ImageUrl, p.VideoUrl, p.PostType, 
                           p.Category, p.SubCategory, p.ArtTypeDetail, p.Price, p.IsSold, p.StockQuantity, p.LikesCount, p.CommentsCount, p.CreatedAt, p.UserId,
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
                    WHERE 1=1";

                if (!string.IsNullOrEmpty(type)) query += " AND p.Category = @Type";
                if (!string.IsNullOrEmpty(cat)) query += " AND p.SubCategory = @Cat";
                if (!string.IsNullOrEmpty(sub)) query += " AND p.ArtTypeDetail = @Sub";

                query += " ORDER BY p.CreatedAt DESC";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                    if (!string.IsNullOrEmpty(type)) cmd.Parameters.AddWithValue("@Type", type);
                    if (!string.IsNullOrEmpty(cat)) cmd.Parameters.AddWithValue("@Cat", cat);
                    if (!string.IsNullOrEmpty(sub)) cmd.Parameters.AddWithValue("@Sub", sub);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            string userName = reader["UserName"].ToString();
                            string fullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString() : "";
                            string artistDisplayName = !string.IsNullOrEmpty(fullName) ? fullName : userName.Split('@')[0];

                            posts.Add(new Post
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
                                ArtTypeDetail = reader["ArtTypeDetail"] != DBNull.Value ? reader["ArtTypeDetail"].ToString() : "",
                                Price = reader["Price"] != DBNull.Value ? (decimal)reader["Price"] : 0,
                                IsSold = (bool)reader["IsSold"],
                                StockQuantity = (int)reader["StockQuantity"],
                                SoldCount = (int)reader["SoldCount"],
                                LikesCount = (int)reader["LikesCount"],
                                CommentsCount = (int)reader["CommentsCount"],
                                CreatedAt = (DateTime)reader["CreatedAt"],
                                ArtistName = artistDisplayName,
                                ArtistProfileImage = reader["ArtistProfileImage"] != DBNull.Value ? reader["ArtistProfileImage"].ToString() : heart.Helpers.ProfileHelper.GetDefaultProfileImage(reader["ArtistGender"].ToString()),
                                IsLiked = (int)reader["IsLiked"] == 1,
                                IsFollowing = (int)reader["IsFollowing"] == 1,
                                IsSaved = (int)reader["IsSaved"] == 1
                            });
                        }
                    }
                }
            }

            ViewBag.SelectedType = type;
            ViewBag.SelectedCategory = cat;
            ViewBag.SelectedSubCategory = sub;

            return View(posts);
        }

        public class StoryUserViewModel
        {
            public int UserId { get; set; }
            public string UserName { get; set; }
            public string ProfileImage { get; set; }
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
