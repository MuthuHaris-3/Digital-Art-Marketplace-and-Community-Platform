using System;
using System.ComponentModel.DataAnnotations;

namespace heart.Models
{
    public class SavedPost
    {
        [Key]
        public int SavedPostId { get; set; }
        
        [Required]
        public int UserId { get; set; }
        
        [Required]
        public int PostId { get; set; }
        
        public DateTime SavedAt { get; set; } = DateTime.Now;
    }
}
