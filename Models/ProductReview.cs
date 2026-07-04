using System;
using System.ComponentModel.DataAnnotations;

namespace heart.Models
{
    public class ProductReview
    {
        [Key]
        public int ReviewId { get; set; }
        
        [Required]
        public int PostId { get; set; }
        
        [Required]
        public int UserId { get; set; }
        
        [Required]
        [Range(1, 5)]
        public int Rating { get; set; }
        
        [Required]
        [MaxLength(2000)]
        public string Comment { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
        // Navigation / Display properties
        public string UserName { get; set; }
        public string UserProfileImage { get; set; }
        public List<ReviewReply> Replies { get; set; } = new List<ReviewReply>();
    }

    public class ReviewReply
    {
        [Key]
        public int ReplyId { get; set; }
        
        [Required]
        public int ReviewId { get; set; }
        
        [Required]
        public int UserId { get; set; }
        
        [Required]
        [MaxLength(1000)]
        public string ReplyText { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
        // Navigation / Display properties
        public string UserName { get; set; }
        public string UserProfileImage { get; set; }
    }
}
