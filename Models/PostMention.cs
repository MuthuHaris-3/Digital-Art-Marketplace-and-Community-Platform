using System;
using System.ComponentModel.DataAnnotations;

namespace heart.Models
{
    public class PostMention
    {
        [Key]
        public int MentionId { get; set; }
        
        [Required]
        public int PostId { get; set; }
        
        [Required]
        public int MentionedUserId { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
