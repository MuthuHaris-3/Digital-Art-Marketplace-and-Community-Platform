using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace heart.Models
{
    public class Post
    {
        [Key]
        public int PostId { get; set; }
        
        [Required]
        public int UserId { get; set; }
        
        [Required]
        [MaxLength(200)]
        public string Title { get; set; }
        
        public string Description { get; set; }
        
        [MaxLength(500)]
        public string ImageUrl { get; set; }
        
        [MaxLength(500)]
        public string VideoUrl { get; set; }
        
        [Required]
        [MaxLength(20)]
        public string PostType { get; set; } = "Post"; // "Post", "Reel", "Video"
        
        [MaxLength(50)]
        public string Category { get; set; } // "Artwork" or "ArtMaterial"
        
        [MaxLength(100)]
        public string SubCategory { get; set; } // "Oil Painting", "Pencil Sketch", etc.
        
        public decimal Price { get; set; } = 0;
        
        public bool IsSold { get; set; } = false;
        
        public int LikesCount { get; set; } = 0;
        
        public int CommentsCount { get; set; } = 0;
        
        public int ShareCount { get; set; } = 0;
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
        public int ViewCount { get; set; } = 0;
        public int WatchTimeSeconds { get; set; } = 0;
        
        public double TrimStart { get; set; } = 0;
        public double TrimEnd { get; set; } = 0;
        
        public bool AllowDownload { get; set; } = true;
        
        public int StockQuantity { get; set; } = 1;
        
        public bool IsForSale { get; set; } = true;
        
        [MaxLength(500)]
        public string? UpiQrCodeImage { get; set; }
        
        [MaxLength(100)]
        public string? UpiId { get; set; }

        [MaxLength(100)]
        public string? ArtTypeDetail { get; set; } // e.g. "Black and White", "Watercolor"
        
        // Navigation properties (not in database, for display purposes)
        public string ArtistName { get; set; }
        public string ArtistProfileImage { get; set; }
        public List<string> Tags { get; set; } = new List<string>();
        
        // UI State properties (calculated per user)
        public bool IsLiked { get; set; }
        public bool IsSaved { get; set; }
        public bool IsFollowing { get; set; }
        public int SoldCount { get; set; }
        public double AverageRating { get; set; }
        public int ReviewCount { get; set; }
    }
}
