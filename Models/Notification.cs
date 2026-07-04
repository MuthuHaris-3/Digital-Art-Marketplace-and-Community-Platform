using System;
using System.ComponentModel.DataAnnotations;

namespace heart.Models
{
    public class Notification
    {
        [Key]
        public int NotificationId { get; set; }

        [Required]
        public int UserId { get; set; } // The user who receives the notification

        [Required]
        [MaxLength(50)]
        public string Type { get; set; } // Follow, Message, Order, Eligibility

        [Required]
        [MaxLength(500)]
        public string Message { get; set; }

        [MaxLength(255)]
        public string? Link { get; set; }

        public bool IsRead { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public int? ActorId { get; set; } // The user who triggered the notification (e.g., the follower)

        // Navigation property (Optional, depends on if using EF)
        // public User Actor { get; set; }
    }
}
