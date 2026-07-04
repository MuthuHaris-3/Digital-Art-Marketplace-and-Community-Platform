using System;
using System.ComponentModel.DataAnnotations;

namespace heart.Models
{
    public class Comment
    {
        [Key]
        public int CommentId { get; set; }
        
        [Required]
        public int UserId { get; set; }
        
        [Required]
        public int PostId { get; set; }
        
        [Required]
        [MaxLength(1000)]
        public string CommentText { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
        // Navigation properties for display
        public string UserName { get; set; }
        public string UserProfileImage { get; set; }
    }
}
