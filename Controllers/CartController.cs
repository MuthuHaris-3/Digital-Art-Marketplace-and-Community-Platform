using Microsoft.AspNetCore.Mvc;
using heart.Models;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.SqlClient;
using System.Threading.Tasks;
using System;

namespace heart.Controllers
{
    public class CartController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly heart.Services.NotificationService _notificationService;

        public CartController(IConfiguration configuration, heart.Services.NotificationService notificationService)
        {
            _configuration = configuration;
            _notificationService = notificationService;
        }

        public async Task<IActionResult> Index()
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return RedirectToPage("/Login");

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            var cartItems = new List<CartItemViewModel>();
            decimal totalAmount = 0;

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                var query = @"
                    SELECT ci.CartItemId, ci.Quantity, ci.AddedAt,
                           p.PostId, p.Title, p.ImageUrl, p.Price, p.IsSold, p.StockQuantity,
                           u.UserName, u.ProfileImage
                    FROM CartItems ci
                    INNER JOIN Posts p ON ci.PostId = p.PostId
                    INNER JOIN Users u ON p.UserId = u.UserId
                    WHERE ci.UserId = @UserId
                    ORDER BY ci.AddedAt DESC";

                using (var cmd = new SqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);

                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (reader.Read())
                        {
                            var quantity = (int)reader["Quantity"];
                            var price = reader["Price"] != DBNull.Value ? (decimal)reader["Price"] : 0;
                            var itemTotal = price * quantity;
                            totalAmount += itemTotal;

                            cartItems.Add(new CartItemViewModel
                            {
                                CartItemId = (int)reader["CartItemId"],
                                PostId = (int)reader["PostId"],
                                PostTitle = reader["Title"].ToString(),
                                PostImageUrl = reader["ImageUrl"] != DBNull.Value ? reader["ImageUrl"].ToString() : "",
                                Price = price,
                                Quantity = quantity,
                                ItemTotal = itemTotal,
                                IsSold = (bool)reader["IsSold"],
                                StockQuantity = reader["StockQuantity"] != DBNull.Value ? (int)reader["StockQuantity"] : 1,
                                SellerName = reader["UserName"].ToString(),
                                SellerProfileImage = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : "",
                                AddedAt = (DateTime)reader["AddedAt"]
                            });
                        }
                    }
                }
            }

            ViewBag.TotalAmount = totalAmount;
            return View(cartItems);
        }

        [HttpPost]
        public async Task<IActionResult> AddToCart(int postId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                // Check if post exists and has a price
                var postCheckQuery = "SELECT Price, IsSold FROM Posts WHERE PostId = @PostId";
                decimal price = 0;
                bool isSold = false;

                using (var cmd = new SqlCommand(postCheckQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@PostId", postId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            price = reader["Price"] != DBNull.Value ? (decimal)reader["Price"] : 0;
                            isSold = (bool)reader["IsSold"];
                        }
                        else
                        {
                            return Json(new { success = false, message = "Post not found" });
                        }
                    }
                }

                if (price <= 0)
                {
                    return Json(new { success = false, message = "This item is not for sale" });
                }

                if (isSold)
                {
                    return Json(new { success = false, message = "This item is already sold" });
                }

                // Check if already in cart
                var checkQuery = "SELECT CartItemId, Quantity FROM CartItems WHERE UserId = @UserId AND PostId = @PostId";
                int? existingCartItemId = null;
                int existingQuantity = 0;

                using (var cmd = new SqlCommand(checkQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    cmd.Parameters.AddWithValue("@PostId", postId);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (reader.Read())
                        {
                            existingCartItemId = (int)reader["CartItemId"];
                            existingQuantity = (int)reader["Quantity"];
                        }
                    }
                }

                if (existingCartItemId.HasValue)
                {
                    // Update quantity
                    var updateQuery = "UPDATE CartItems SET Quantity = Quantity + 1 WHERE CartItemId = @CartItemId";
                    using (var cmd = new SqlCommand(updateQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@CartItemId", existingCartItemId.Value);
                        await cmd.ExecuteNonQueryAsync();
                    }
                }
                else
                {
                    // Add new item
                    var insertQuery = "INSERT INTO CartItems (UserId, PostId, Quantity) VALUES (@UserId, @PostId, 1)";
                    using (var cmd = new SqlCommand(insertQuery, connection))
                    {
                        cmd.Parameters.AddWithValue("@UserId", currentUserId);
                        cmd.Parameters.AddWithValue("@PostId", postId);
                        await cmd.ExecuteNonQueryAsync();
                    }
                }

                // Get updated cart count
                var countQuery = "SELECT COUNT(*) FROM CartItems WHERE UserId = @UserId";
                int cartCount;
                using (var cmd = new SqlCommand(countQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    cartCount = (int)await cmd.ExecuteScalarAsync();
                }

                return Json(new { success = true, message = "Cart added successfully", cartCount });
            }
        }

        [HttpPost]
        public async Task<IActionResult> RemoveFromCart([FromBody] CartRemovalModel model)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });

            if (model == null || model.CartItemId <= 0) return Json(new { success = false, message = "Invalid item" });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                var deleteQuery = "DELETE FROM CartItems WHERE CartItemId = @CartItemId AND UserId = @UserId";
                using (var cmd = new SqlCommand(deleteQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@CartItemId", model.CartItemId);
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    await cmd.ExecuteNonQueryAsync();
                }

                return Json(new { success = true, message = "Item removed from cart" });
            }
        }

        public class CartRemovalModel
        {
            public int CartItemId { get; set; }
        }

        [HttpGet]
        public async Task<IActionResult> GetCartCount()
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { count = 0 });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                var countQuery = "SELECT COUNT(*) FROM CartItems WHERE UserId = @UserId";
                using (var cmd = new SqlCommand(countQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    int count = (int)await cmd.ExecuteScalarAsync();
                    return Json(new { count });
                }
            }
        }

        [HttpPost]
        public async Task<IActionResult> UpdateQuantity([FromBody] UpdateQuantityModel model)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });

            if (model.Quantity < 1) return Json(new { success = false, message = "Invalid quantity" });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                var updateQuery = "UPDATE CartItems SET Quantity = @Quantity WHERE CartItemId = @CartItemId AND UserId = @UserId";
                using (var cmd = new SqlCommand(updateQuery, connection))
                {
                    cmd.Parameters.AddWithValue("@Quantity", model.Quantity);
                    cmd.Parameters.AddWithValue("@CartItemId", model.CartItemId);
                    cmd.Parameters.AddWithValue("@UserId", currentUserId);
                    await cmd.ExecuteNonQueryAsync();
                }

                return Json(new { success = true, message = "Quantity updated successfully" });
            }
        }

        [HttpGet]
        public async Task<IActionResult> Checkout(int? postId)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return RedirectToPage("/Login");

            int currentUserId = int.Parse(currentUserIdClaim.Value);
            var items = new List<CartItemViewModel>();
            decimal totalAmount = 0;

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();

                if (postId.HasValue)
                {
                    // "Buy Now" for a single post
                    var query = @"
                        SELECT p.PostId, p.Title, p.ImageUrl, p.Price, p.IsSold, p.StockQuantity, p.UpiQrCodeImage, p.UpiId,
                               u.UserName, u.ProfileImage, u.UserId as SellerId, u.PaymentUpiId, u.PaymentQrCode
                        FROM Posts p
                        INNER JOIN Users u ON p.UserId = u.UserId
                        WHERE p.PostId = @PostId";

                    using (var cmd = new SqlCommand(query, connection))
                    {
                        cmd.Parameters.AddWithValue("@PostId", postId.Value);
                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            if (reader.Read())
                            {
                                var price = reader["Price"] != DBNull.Value ? (decimal)reader["Price"] : 0;
                                items.Add(new CartItemViewModel
                                {
                                    PostId = (int)reader["PostId"],
                                    PostTitle = reader["Title"].ToString(),
                                    PostImageUrl = reader["ImageUrl"] != DBNull.Value ? reader["ImageUrl"].ToString() : "",
                                    Price = price,
                                    Quantity = 1,
                                    ItemTotal = price,
                                    StockQuantity = reader["StockQuantity"] != DBNull.Value ? (int)reader["StockQuantity"] : 1,
                                    SellerName = reader["UserName"].ToString(),
                                    SellerProfileImage = reader["ProfileImage"] != DBNull.Value ? reader["ProfileImage"].ToString() : ""
                                });
                                totalAmount = price;
                                ViewBag.SellerUpiId = reader["UpiId"] != DBNull.Value ? reader["UpiId"]?.ToString() : reader["PaymentUpiId"]?.ToString();
                                ViewBag.SellerQrCode = reader["UpiQrCodeImage"] != DBNull.Value ? reader["UpiQrCodeImage"]?.ToString() : reader["PaymentQrCode"]?.ToString();
                            }
                        }
                    }
                }
                else
                {
                    // Checkout entire cart
                    var query = @"
                        SELECT ci.Quantity, p.PostId, p.Title, p.ImageUrl, p.Price, p.StockQuantity, p.UpiQrCodeImage, p.UpiId,
                                u.UserName, u.UserId as SellerId, u.PaymentUpiId, u.PaymentQrCode
                        FROM CartItems ci
                        INNER JOIN Posts p ON ci.PostId = p.PostId
                        INNER JOIN Users u ON p.UserId = u.UserId
                        WHERE ci.UserId = @UserId";

                    using (var cmd = new SqlCommand(query, connection))
                    {
                        cmd.Parameters.AddWithValue("@UserId", currentUserId);
                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            bool first = true;
                            while (reader.Read())
                            {
                                var quantity = (int)reader["Quantity"];
                                var price = reader["Price"] != DBNull.Value ? (decimal)reader["Price"] : 0;
                                var itemTotal = price * quantity;
                                totalAmount += itemTotal;

                                if (first)
                                {
                                    ViewBag.SellerUpiId = reader["UpiId"] != DBNull.Value ? reader["UpiId"]?.ToString() : reader["PaymentUpiId"]?.ToString();
                                    ViewBag.SellerQrCode = reader["UpiQrCodeImage"] != DBNull.Value ? reader["UpiQrCodeImage"]?.ToString() : reader["PaymentQrCode"]?.ToString();
                                    first = false;
                                }

                                items.Add(new CartItemViewModel
                                {
                                    PostId = (int)reader["PostId"],
                                    PostTitle = reader["Title"].ToString(),
                                    PostImageUrl = reader["ImageUrl"] != DBNull.Value ? reader["ImageUrl"].ToString() : "",
                                    Price = price,
                                    Quantity = quantity,
                                    ItemTotal = itemTotal,
                                    StockQuantity = reader["StockQuantity"] != DBNull.Value ? (int)reader["StockQuantity"] : 1,
                                    SellerName = reader["UserName"].ToString()
                                });
                            }
                        }
                    }
                }
            }

            if (!items.Any()) return RedirectToAction("Index");

            ViewBag.TotalAmount = totalAmount;
            ViewBag.IsBuyNow = postId.HasValue;
            ViewBag.PostId = postId;

            return View(items);
        }

        [HttpPost]
        public async Task<IActionResult> ProcessCheckout([FromBody] CheckoutModel model)
        {
            var currentUserIdClaim = User.FindFirst("UserId");
            if (currentUserIdClaim == null) return Json(new { success = false, message = "Not authenticated" });

            int currentUserId = int.Parse(currentUserIdClaim.Value);

            using (SqlConnection connection = new SqlConnection(_configuration.GetConnectionString("DefaultConnection")))
            {
                await connection.OpenAsync();
                SqlTransaction transaction = connection.BeginTransaction();

                try
                {
                    var itemsToProcess = new List<CartItemViewModel>();
                    if (model.PostId.HasValue)
                    {
                        // Process single item (Buy Now)
                        var query = @"
                            SELECT p.PostId, p.Title, p.Price, p.UserId as SellerId 
                            FROM Posts p
                            WHERE p.PostId = @PostId";
                        using (var cmd = new SqlCommand(query, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@PostId", model.PostId.Value);
                            using (var reader = await cmd.ExecuteReaderAsync())
                            {
                                if (reader.Read())
                                {
                                    itemsToProcess.Add(new CartItemViewModel
                                    {
                                        PostId = (int)reader["PostId"],
                                        PostTitle = reader["Title"].ToString(),
                                        Price = (decimal)reader["Price"],
                                        Quantity = model.Quantity ?? 1
                                    });
                                }
                            }
                        }
                    }
                    else
                    {
                        // Process entire cart
                        var query = @"
                            SELECT ci.PostId, ci.Quantity, p.Title, p.Price, p.UserId as SellerId 
                            FROM CartItems ci
                            INNER JOIN Posts p ON ci.PostId = p.PostId
                            WHERE ci.UserId = @UserId";
                        using (var cmd = new SqlCommand(query, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@UserId", currentUserId);
                            using (var reader = await cmd.ExecuteReaderAsync())
                            {
                                while (reader.Read())
                                {
                                    itemsToProcess.Add(new CartItemViewModel
                                    {
                                        PostId = (int)reader["PostId"],
                                        PostTitle = reader["Title"].ToString(),
                                        Price = (decimal)reader["Price"],
                                        Quantity = (int)reader["Quantity"]
                                    });
                                }
                            }
                        }
                    }

                    if (!itemsToProcess.Any()) throw new Exception("No items to checkout");

                    var sellerNotifications = new List<(int SellerId, string Message, int PostId)>();

                    foreach (var item in itemsToProcess)
                    {
                        // 1. Get Seller Info
                        int sellerId = 0;
                        string sellerName = "";
                        using (var cmd = new SqlCommand("SELECT u.UserId, u.UserName FROM Posts p JOIN Users u ON p.UserId = u.UserId WHERE p.PostId = @PostId", connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@PostId", item.PostId);
                            using (var reader = await cmd.ExecuteReaderAsync())
                            {
                                if (reader.Read())
                                {
                                    sellerId = (int)reader["UserId"];
                                    sellerName = reader["UserName"].ToString();
                                }
                            }
                        }

                        // 2. Create Order
                        var insertOrder = @"
                            INSERT INTO Orders (BuyerId, SellerId, ItemId, ItemTitle, Amount, OrderDate, Status, ShippingAddress, PhoneNumber, BuyerName, MessageToSeller, Quantity)
                            VALUES (@BuyerId, @SellerId, @ItemId, @ItemTitle, @Amount, GETDATE(), 'Completed', @ShippingAddress, @PhoneNumber, @BuyerName, @MessageToSeller, @Quantity)";
                        using (var cmd = new SqlCommand(insertOrder, connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@BuyerId", currentUserId);
                            cmd.Parameters.AddWithValue("@SellerId", sellerId);
                            cmd.Parameters.AddWithValue("@ItemId", item.PostId);
                            cmd.Parameters.AddWithValue("@ItemTitle", item.PostTitle);
                            cmd.Parameters.AddWithValue("@Amount", item.Price * item.Quantity);
                            cmd.Parameters.AddWithValue("@ShippingAddress", (object)model.Address ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@PhoneNumber", (object)model.PhoneNumber ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@BuyerName", (object)model.BuyerName ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@MessageToSeller", (object)model.MessageToSeller ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@Quantity", item.Quantity);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // 3. Mark post as Sold (only if single item or if we want to mark it sold anyway)
                        // In this app, many posts are one-of-a-kind artworks.
                        using (var cmd = new SqlCommand("UPDATE Posts SET StockQuantity = StockQuantity - @Qty WHERE PostId = @PostId; UPDATE Posts SET IsSold = 1 WHERE PostId = @PostId AND StockQuantity <= 0", connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@Qty", item.Quantity);
                            cmd.Parameters.AddWithValue("@PostId", item.PostId);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        // 4. Prepare Notification
                        string notificationMsg = $"📦 *NEW ORDER RECEIVED*\n\n" +
                                               $"Item: {item.PostTitle}\n" +
                                               $"Quantity: {item.Quantity}\n" +
                                               $"Name: {model.BuyerName}\n" +
                                               $"Phone: {model.PhoneNumber}\n" +
                                               $"Address: {model.Address}\n" +
                                               $"Message: {model.MessageToSeller ?? "No message"}\n\n" +
                                               $"Status: Payment details shared in checkout.";
                        sellerNotifications.Add((sellerId, notificationMsg, item.PostId));
                    }

                    // 5. Clear Cart
                    if (!model.PostId.HasValue)
                    {
                        using (var cmd = new SqlCommand("DELETE FROM CartItems WHERE UserId = @UserId", connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@UserId", currentUserId);
                            await cmd.ExecuteNonQueryAsync();
                        }
                    }
                    else
                    {
                        using (var cmd = new SqlCommand("DELETE FROM CartItems WHERE UserId = @UserId AND PostId = @PostId", connection, transaction))
                        {
                            cmd.Parameters.AddWithValue("@UserId", currentUserId);
                            cmd.Parameters.AddWithValue("@PostId", model.PostId.Value);
                            await cmd.ExecuteNonQueryAsync();
                        }
                    }

                    transaction.Commit();

                    // 6. Send Notifications (after transaction)
                    foreach (var note in sellerNotifications)
                    {
                        try {
                            await SendDirectMessage(currentUserId, note.SellerId, note.Message, note.PostId, connection);
                            
                            // Formal Notification for Seller
                            await _notificationService.AddNotificationAsync(note.SellerId, "Order", $"📦 New order received for item #{note.PostId}!", "/Marketplace/Seller", currentUserId);
                            
                            // Formal Notification for Buyer
                            await _notificationService.AddNotificationAsync(currentUserId, "Order", "✅ Your purchase was successful!", "/Profile", note.SellerId);
                        } catch { /* Ignore messaging errors to not break checkout */ }
                    }

                    return Json(new { success = true, message = "Purchase completed successfully!" });
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    return Json(new { success = false, message = ex.Message });
                }
            }
        }

        public class CheckoutModel
        {
            public int? PostId { get; set; }
            public string BuyerName { get; set; }
            public string Address { get; set; }
            public string PhoneNumber { get; set; }
            public string MessageToSeller { get; set; }
            public int? Quantity { get; set; }
        }

        private async Task SendDirectMessage(int senderId, int receiverId, string text, int postId, SqlConnection existingConn)
        {
            // Reuse logic from MessageController but localized here for simplicity or call MessageController if internal
            // We'll insert directly to keep it in one flow
            
            // 1. Get or Create Conversation
            var findQuery = @"
                SELECT cp1.ConversationId 
                FROM ConversationParticipants cp1
                INNER JOIN ConversationParticipants cp2 ON cp1.ConversationId = cp2.ConversationId
                INNER JOIN Conversations c ON cp1.ConversationId = c.ConversationId
                WHERE cp1.UserId = @UserId1 AND cp2.UserId = @UserId2 AND c.IsGroup = 0";

            int conversationId = 0;
            using (var cmd = new SqlCommand(findQuery, existingConn))
            {
                cmd.Parameters.AddWithValue("@UserId1", senderId);
                cmd.Parameters.AddWithValue("@UserId2", receiverId);
                var result = await cmd.ExecuteScalarAsync();
                if (result != null) conversationId = (int)result;
            }

            if (conversationId == 0)
            {
                // Create new
                using (var cmd = new SqlCommand("INSERT INTO Conversations (IsGroup) VALUES (0); SELECT SCOPE_IDENTITY();", existingConn))
                {
                    conversationId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                // Add participants
                var partQuery = "INSERT INTO ConversationParticipants (ConversationId, UserId, Folder) VALUES (@CId, @UId, @Folder)";
                using (var cmd = new SqlCommand(partQuery, existingConn))
                {
                    cmd.Parameters.AddWithValue("@CId", conversationId);
                    cmd.Parameters.AddWithValue("@UId", senderId);
                    cmd.Parameters.AddWithValue("@Folder", "Primary");
                    await cmd.ExecuteNonQueryAsync();
                }
                using (var cmd = new SqlCommand(partQuery, existingConn))
                {
                    cmd.Parameters.AddWithValue("@CId", conversationId);
                    cmd.Parameters.AddWithValue("@UId", receiverId);
                    cmd.Parameters.AddWithValue("@Folder", "Primary");
                    await cmd.ExecuteNonQueryAsync();
                }
            }

            // 2. Insert Message
            var msgQuery = "INSERT INTO Messages (ConversationId, SenderId, MessageText, PostId) VALUES (@CId, @SId, @Text, @PId)";
            using (var cmd = new SqlCommand(msgQuery, existingConn))
            {
                cmd.Parameters.AddWithValue("@CId", conversationId);
                cmd.Parameters.AddWithValue("@SId", senderId);
                cmd.Parameters.AddWithValue("@Text", text);
                cmd.Parameters.AddWithValue("@PId", postId);
                await cmd.ExecuteNonQueryAsync();
            }

            // 3. Update Conversation timestamp
            using (var cmd = new SqlCommand("UPDATE Conversations SET LastMessageAt = GETDATE() WHERE ConversationId = @CId", existingConn))
            {
                cmd.Parameters.AddWithValue("@CId", conversationId);
                await cmd.ExecuteNonQueryAsync();
            }
        }
    }

    public class CartItemViewModel
    {
        public int CartItemId { get; set; }
        public int PostId { get; set; }
        public string PostTitle { get; set; }
        public string PostImageUrl { get; set; }
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public decimal ItemTotal { get; set; }
        public bool IsSold { get; set; }
        public int StockQuantity { get; set; }
        public string SellerName { get; set; }
        public string SellerProfileImage { get; set; }
        public DateTime AddedAt { get; set; }
    }

    public class UpdateQuantityModel
    {
        public int CartItemId { get; set; }
        public int Quantity { get; set; }
    }
}
