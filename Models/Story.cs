using System;
using System.ComponentModel.DataAnnotations;

namespace heart.Models
{
    public class Story
    {
        [Key]
        public int StoryId { get; set; }
        
        [Required]
        public int UserId { get; set; }
        
        [Required]
        [MaxLength(500)]
        public string MediaUrl { get; set; }
        
        [Required]
        [MaxLength(20)]
        public string MediaType { get; set; } // "Image" or "Video"
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        
        [Required]
        public DateTime ExpiresAt { get; set; }
        
        // Helper property to check if story is still active
        public bool IsActive => DateTime.Now < ExpiresAt;
    }
}
