using Microsoft.AspNetCore.Mvc;
using heart.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.SqlClient;
using System.Threading.Tasks;
using System.Collections.Generic;
using System;

namespace heart.Controllers
{
    public class SavedController : Controller
    {
        private readonly IConfiguration _configuration;

        public SavedController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public async Task<IActionResult> Index()
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return RedirectToPage("/Login");

            int userId = int.Parse(userIdClaim.Value);
            var savedPosts = new List<Post>();

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                var query = @"
                    SELECT p.PostId, p.UserId, p.Title, p.Description, p.ImageUrl, p.VideoUrl, p.PostType, 
                           p.Category, p.SubCategory, p.Price, p.IsSold, p.LikesCount, p.CommentsCount, p.CreatedAt,
                           u.UserName as ArtistName, u.ProfileImage as ArtistProfileImage,
                           sp.SavedAt,
                           CASE WHEN l.LikeId IS NOT NULL THEN 1 ELSE 0 END as IsLiked
                    FROM SavedPosts sp
                    INNER JOIN Posts p ON sp.PostId = p.PostId
                    INNER JOIN Users u ON p.UserId = u.UserId
                    LEFT JOIN Likes l ON p.PostId = l.PostId AND l.UserId = @UserId
                    WHERE sp.UserId = @UserId
                    ORDER BY sp.SavedAt DESC";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            savedPosts.Add(new Post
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
            }

            return View(savedPosts);
        }
    }
}
