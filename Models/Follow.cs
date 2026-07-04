using System;
using System.ComponentModel.DataAnnotations;

namespace heart.Models
{
    public class Follow
    {
        [Key]
        public int FollowId { get; set; }
        
        [Required]
        public int FollowerId { get; set; } // User who is following
        
        [Required]
        public int FollowingId { get; set; } // User being followed
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
