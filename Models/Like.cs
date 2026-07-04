using System;
using System.ComponentModel.DataAnnotations;

namespace heart.Models
{
    public class Like
    {
        [Key]
        public int LikeId { get; set; }
        
        [Required]
        public int UserId { get; set; }
        
        [Required]
        public int PostId { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
