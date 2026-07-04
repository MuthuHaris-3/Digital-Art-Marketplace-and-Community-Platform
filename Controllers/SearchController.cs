using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.SqlClient;
using System.Collections.Generic;
using System.Threading.Tasks;
using heart.Models;
using System;
using System.Linq;

namespace heart.Controllers
{
    public class SearchController : Controller
    {
        private readonly IConfiguration _configuration;

        public SearchController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public async Task<IActionResult> Index(string searchString, string tab = "top")
        {
            var model = new SearchViewModel
            {
                Query = searchString,
                ActiveTab = tab,
                Users = new List<User>(),
                Posts = new List<Post>(),
                Tags = new List<string>()
            };

            if (string.IsNullOrEmpty(searchString))
            {
                return View(model);
            }

            int currentUserId = 0;
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim != null)
            {
                currentUserId = int.Parse(userIdClaim.Value);
            }

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // 1. Search Users (Accounts)
                // If it's a number, try to match UserId exactly as well
                bool isNumeric = int.TryParse(searchString, out int searchId);
                
                string userQuery = @"
                    SELECT UserId, UserName, FullName, ProfileImage, Role, Gender,
                           CASE WHEN EXISTS (SELECT 1 FROM Follows WHERE FollowerId = @CurrentUserId AND FollowingId = Users.UserId) THEN 1 ELSE 0 END as IsFollowing
                    FROM Users 
                    WHERE ((UserName LIKE @Search OR FullName LIKE @Search)" + (isNumeric ? " OR UserId = @SearchId" : "") + @") AND Role != 'Admin'";

                using (var cmd = new SqlCommand(userQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@Search", "%" + searchString + "%");
                    cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                    if (isNumeric) cmd.Parameters.AddWithValue("@SearchId", searchId);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            model.Users.Add(new User
                            {
                                UserId = (int)reader["UserId"],
                                UserName = reader["UserName"].ToString(),
                                FullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString() : "",
                                ProfileImage = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : heart.Helpers.ProfileHelper.GetDefaultProfileImage(reader["Gender"].ToString()),
                                Role = reader["Role"].ToString(),
                                IsFollowing = (int)reader["IsFollowing"] == 1
                            });
                        }
                    }
                }

                // 2. Search Content (Posts/Reels/Videos)
                string tagSearch = searchString.StartsWith("#") ? searchString : "#" + searchString;
                string postQuery = @"
                    SELECT p.PostId, p.Title, p.Description, p.ImageUrl, p.VideoUrl, p.PostType, 
                           p.Category, p.SubCategory, p.Price, p.IsSold, p.StockQuantity, p.IsForSale, p.LikesCount, p.CommentsCount,
                           u.UserName, u.ProfileImage as ArtistProfileImage,
                           (SELECT ISNULL(SUM(Quantity), 0) FROM Orders WHERE ItemId = p.PostId) as SoldCount
                    FROM Posts p
                    INNER JOIN Users u ON p.UserId = u.UserId
                    WHERE p.Title LIKE @Search 
                       OR p.Description LIKE @Search 
                       OR p.Category LIKE @Search
                       OR p.Description LIKE @TagSearch
                    ORDER BY p.CreatedAt DESC";

                using (var cmd = new SqlCommand(postQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@Search", "%" + searchString + "%");
                    cmd.Parameters.AddWithValue("@TagSearch", "%" + tagSearch + "%");

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            model.Posts.Add(new Post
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
                                IsForSale = reader["IsForSale"] != DBNull.Value ? (bool)reader["IsForSale"] : true,
                                SoldCount = reader["SoldCount"] != DBNull.Value ? (int)reader["SoldCount"] : 0,
                                LikesCount = (int)reader["LikesCount"],
                                CommentsCount = (int)reader["CommentsCount"],
                                ArtistName = reader["UserName"].ToString(),
                                ArtistProfileImage = reader["ArtistProfileImage"] != DBNull.Value ? reader["ArtistProfileImage"].ToString() : ""
                            });
                        }
                    }
                }

                // 3. Extract Tags
                var hashtags = new HashSet<string>();
                if (searchString.StartsWith("#")) hashtags.Add(searchString);
                else hashtags.Add("#" + searchString);

                foreach(var p in model.Posts)
                {
                     if(!string.IsNullOrEmpty(p.Description))
                     {
                         var words = p.Description.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                         foreach(var w in words)
                         {
                             if(w.StartsWith("#") && w.ToLower().Contains(searchString.ToLower().Replace("#","")))
                             {
                                 hashtags.Add(w);
                             }
                         }
                     }
                }
                model.Tags = hashtags.ToList();
            }

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> LiveSearch(string query)
        {
            if (string.IsNullOrEmpty(query) || query.Length < 2)
            {
                return Json(new { users = new List<object>(), posts = new List<object>() });
            }

            var users = new List<object>();
            var posts = new List<object>();

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Users
                bool isNumeric = int.TryParse(query, out int searchId);
                string userQuery = @"
                    SELECT TOP 5 UserId, UserName, FullName, ProfileImage, Gender 
                    FROM Users 
                    WHERE (UserName LIKE @Search OR FullName LIKE @Search" + (isNumeric ? " OR UserId = @SearchId" : "") + ") AND Role != 'Admin'";
                
                using (var cmd = new SqlCommand(userQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@Search", "%" + query + "%");
                    if (isNumeric) cmd.Parameters.AddWithValue("@SearchId", searchId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            users.Add(new {
                                userId = reader["UserId"],
                                userName = reader["UserName"],
                                fullName = reader["FullName"] != DBNull.Value ? reader["FullName"] : "",
                                profileImage = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"] : heart.Helpers.ProfileHelper.GetDefaultProfileImage(reader["Gender"].ToString())
                            });
                        }
                    }
                }

                // Posts
                string tagSearch = query.StartsWith("#") ? query : "#" + query;
                string postQuery = @"
                    SELECT TOP 5 p.PostId, p.Title, p.ImageUrl, p.PostType, u.UserName
                    FROM Posts p
                    INNER JOIN Users u ON p.UserId = u.UserId
                    WHERE p.Title LIKE @Search OR p.Description LIKE @Search OR p.Description LIKE @TagSearch";

                using (var cmd = new SqlCommand(postQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@Search", "%" + query + "%");
                    cmd.Parameters.AddWithValue("@TagSearch", "%" + tagSearch + "%");
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            posts.Add(new {
                                postId = reader["PostId"],
                                title = reader["Title"],
                                imageUrl = reader["ImageUrl"] != DBNull.Value ? reader["ImageUrl"] : "",
                                postType = reader["PostType"],
                                artistName = reader["UserName"]
                            });
                        }
                    }
                }
            }

            return Json(new { users, posts });
        }
    }
}
