using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.SqlClient;
using heart.Models;

namespace heart.Controllers
{
    public class MarketplaceController : Controller
    {
        private readonly IConfiguration _configuration;

        public MarketplaceController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public async Task<IActionResult> Index(string category = "All")
        {
            var products = new List<Post>();
            int currentUserId = 0;
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim != null) currentUserId = int.Parse(userIdClaim.Value);

             using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                
                // Fetch Products: Price > 0 AND Not Sold
                string query = @"
                    SELECT p.*, u.UserName, u.FullName, u.ProfileImage as ArtistProfileImage,
                           CASE WHEN s.SavedPostId IS NOT NULL THEN 1 ELSE 0 END as IsSaved,
                           (SELECT COALESCE(SUM(Quantity), 0) FROM Orders WHERE ItemId = p.PostId) as SoldCount,
                           (SELECT COALESCE(AVG(CAST(Rating AS FLOAT)), 0) FROM ProductReviews WHERE PostId = p.PostId) as AverageRating,
                           (SELECT COUNT(*) FROM ProductReviews WHERE PostId = p.PostId) as ReviewCount
                    FROM Posts p
                    INNER JOIN Users u ON p.UserId = u.UserId
                    LEFT JOIN SavedPosts s ON p.PostId = s.PostId AND s.UserId = @CurrentUserId
                    WHERE p.Price > 0 AND p.IsSold = 0";

                if (category != "All" && !string.IsNullOrEmpty(category))
                {
                    query += " AND (p.Category = @Category OR p.SubCategory = @Category)";
                }

                query += " ORDER BY p.CreatedAt DESC";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                    if (category != "All" && !string.IsNullOrEmpty(category))
                    {
                        cmd.Parameters.AddWithValue("@Category", category);
                    }

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            products.Add(MapPost(reader));
                        }
                    }
                }
            }
            
            ViewBag.CurrentCategory = category;
            return View(products);
        }

        public async Task<IActionResult> Details(int id)
        {
            Post product = null;
            User seller = null;
            var reviews = new List<ProductReview>();
            int currentUserId = 0;
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim != null) currentUserId = int.Parse(userIdClaim.Value);

             using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                
                // Fetch Product & Seller
                string query = @"
                    SELECT p.*, u.UserName, u.FullName, u.ProfileImage as ArtistProfileImage,
                           u.UserId as SellerId, u.PaymentUpiId, u.PaymentQrCode,
                           CASE WHEN s.SavedPostId IS NOT NULL THEN 1 ELSE 0 END as IsSaved,
                           (SELECT COALESCE(SUM(Quantity), 0) FROM Orders WHERE ItemId = p.PostId) as SoldCount
                    FROM Posts p
                    INNER JOIN Users u ON p.UserId = u.UserId
                    LEFT JOIN SavedPosts s ON p.PostId = s.PostId AND s.UserId = @CurrentUserId
                    WHERE p.PostId = @PostId";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", id);
                    cmd.Parameters.AddWithValue("@CurrentUserId", currentUserId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            product = MapPost(reader);
                            seller = new User
                            {
                                UserId = (int)reader["SellerId"],
                                UserName = reader["UserName"].ToString(),
                                FullName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString() : "",
                                ProfileImage = reader["ArtistProfileImage"] != DBNull.Value ? reader["ArtistProfileImage"].ToString() : "",
                                PaymentUpiId = reader["PaymentUpiId"] != DBNull.Value ? reader["PaymentUpiId"].ToString() : null,
                                PaymentQrCode = reader["PaymentQrCode"] != DBNull.Value ? reader["PaymentQrCode"].ToString() : null
                            };
                        }
                    }
                }

                if (product != null)
                {
                    // Fetch Reviews
                    string reviewsQuery = @"
                        SELECT r.*, u.UserName, u.ProfileImage as UserProfileImage
                        FROM ProductReviews r
                        INNER JOIN Users u ON r.UserId = u.UserId
                        WHERE r.PostId = @PostId
                        ORDER BY r.CreatedAt DESC";

                    using (var cmd = new SqlCommand(reviewsQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@PostId", id);
                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            while (reader.Read())
                            {
                                reviews.Add(new ProductReview
                                {
                                    ReviewId = (int)reader["ReviewId"],
                                    PostId = (int)reader["PostId"],
                                    UserId = (int)reader["UserId"],
                                    Rating = (int)reader["Rating"],
                                    Comment = reader["Comment"].ToString(),
                                    CreatedAt = (DateTime)reader["CreatedAt"],
                                    UserName = reader["UserName"].ToString(),
                                    UserProfileImage = reader["UserProfileImage"] != DBNull.Value ? reader["UserProfileImage"].ToString() : ""
                                });
                            }
                        }
                    }

                    // Fetch Replies for each review
                    foreach (var review in reviews)
                    {
                        string repliesQuery = @"
                            SELECT rep.*, u.UserName, u.ProfileImage as UserProfileImage
                            FROM ReviewReplies rep
                            INNER JOIN Users u ON rep.UserId = u.UserId
                            WHERE rep.ReviewId = @ReviewId
                            ORDER BY rep.CreatedAt ASC";

                        using (var cmd = new SqlCommand(repliesQuery, connection))
                        {
                            cmd.Parameters.AddWithValue("@ReviewId", review.ReviewId);
                            using (var reader = await cmd.ExecuteReaderAsync())
                            {
                                while (reader.Read())
                                {
                                    review.Replies.Add(new ReviewReply
                                    {
                                        ReplyId = (int)reader["ReplyId"],
                                        ReviewId = (int)reader["ReviewId"],
                                        UserId = (int)reader["UserId"],
                                        ReplyText = reader["ReplyText"].ToString(),
                                        CreatedAt = (DateTime)reader["CreatedAt"],
                                        UserName = reader["UserName"].ToString(),
                                        UserProfileImage = reader["UserProfileImage"] != DBNull.Value ? reader["UserProfileImage"].ToString() : ""
                                    });
                                }
                            }
                        }
                    }
                }
            }

            if (product == null) return NotFound();

            ViewBag.Seller = seller;
            ViewBag.Reviews = reviews;
            return View(product);
        }

        [HttpPost]
        public async Task<IActionResult> SubmitReview(int postId, int rating, string comment)
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return Json(new { success = false, message = "Please login to submit a review." });

            int userId = int.Parse(userIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                string query = "INSERT INTO ProductReviews (PostId, UserId, Rating, Comment) VALUES (@PostId, @UserId, @Rating, @Comment)";
                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", postId);
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    cmd.Parameters.AddWithValue("@Rating", rating);
                    cmd.Parameters.AddWithValue("@Comment", comment);
                    await cmd.ExecuteNonQueryAsync();
                }
            }

            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> SubmitReply(int reviewId, string replyText)
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return Json(new { success = false, message = "Please login to reply." });

            int userId = int.Parse(userIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                string query = "INSERT INTO ReviewReplies (ReviewId, UserId, ReplyText) VALUES (@ReviewId, @UserId, @ReplyText)";
                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@ReviewId", reviewId);
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    cmd.Parameters.AddWithValue("@ReplyText", replyText);
                    await cmd.ExecuteNonQueryAsync();
                }
            }

            return Json(new { success = true });
        }

        public async Task<IActionResult> Seller()
        {
            var myProducts = new List<Post>();
            int currentUserId = int.Parse(User.FindFirst("UserId").Value);

             using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                string query = @"
                    SELECT p.*, u.UserName, u.FullName, u.ProfileImage as ArtistProfileImage,
                           (SELECT COALESCE(SUM(Quantity), 0) FROM Orders WHERE ItemId = p.PostId) as SoldCount
                    FROM Posts p
                    INNER JOIN Users u ON p.UserId = u.UserId
                    WHERE p.UserId = @UserId AND p.Price > 0
                    ORDER BY p.CreatedAt DESC";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            myProducts.Add(MapPost(reader));
                        }
                    }
                }
            }
            return View(myProducts);
        }

        [HttpPost]
        public async Task<IActionResult> MarkAsSold(int postId)
        {
             using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                string query = "UPDATE Posts SET IsSold = 1 WHERE PostId = @PostId AND UserId = @UserId";
                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", postId);
                    cmd.Parameters.AddWithValue("@UserId", int.Parse(User.FindFirst("UserId").Value));
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            return RedirectToAction("Seller");
        }

        private Post MapPost(SqlDataReader reader)
        {
            return new Post
            {
                PostId = (int)reader["PostId"],
                UserId = (int)reader["UserId"],
                Title = reader["Title"].ToString(),
                Description = reader["Description"] != DBNull.Value ? reader["Description"].ToString() : "",
                ImageUrl = reader["ImageUrl"] != DBNull.Value ? reader["ImageUrl"].ToString() : "",
                Price = reader["Price"] != DBNull.Value ? (decimal)reader["Price"] : 0,
                IsSold = reader["IsSold"] != DBNull.Value && Convert.ToBoolean(reader["IsSold"]),
                Category = reader["Category"] != DBNull.Value ? reader["Category"].ToString() : "",
                SubCategory = reader["SubCategory"] != DBNull.Value ? reader["SubCategory"].ToString() : "",
                ArtistName = reader["FullName"] != DBNull.Value ? reader["FullName"].ToString() : reader["UserName"].ToString(),
                ArtistProfileImage = reader["ArtistProfileImage"] != DBNull.Value ? reader["ArtistProfileImage"].ToString() : "",
                IsSaved = reader.GetColumnSchema().Any(c => c.ColumnName == "IsSaved") ? Convert.ToInt32(reader["IsSaved"]) == 1 : false,
                StockQuantity = reader.GetColumnSchema().Any(c => c.ColumnName == "StockQuantity") ? Convert.ToInt32(reader["StockQuantity"]) : 1,
                IsForSale = reader.GetColumnSchema().Any(c => c.ColumnName == "IsForSale") ? Convert.ToBoolean(reader["IsForSale"]) : true,
                SoldCount = reader.GetColumnSchema().Any(c => c.ColumnName == "SoldCount") ? Convert.ToInt32(reader["SoldCount"]) : 0,
                AverageRating = reader.GetColumnSchema().Any(c => c.ColumnName == "AverageRating") ? Convert.ToDouble(reader["AverageRating"]) : 0,
                ReviewCount = reader.GetColumnSchema().Any(c => c.ColumnName == "ReviewCount") ? Convert.ToInt32(reader["ReviewCount"]) : 0
            };
        }
    }
}
