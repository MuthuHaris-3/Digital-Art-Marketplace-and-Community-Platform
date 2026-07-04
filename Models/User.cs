using System;
using System.ComponentModel.DataAnnotations;

namespace heart.Models
{
    public class User
    {
        [Key]
        public int UserId { get; set; }

        [Required]
        [RegularExpression("User|Admin", ErrorMessage = "Role must be 'User' or 'Admin'.")]
        public string Role { get; set; }

        [Required]
        [EmailAddress]
        [MaxLength(150)]
        public string Email { get; set; }

        [Required]
        [MaxLength(100)]
        public string UserName { get; set; }

        [Required]
        [MaxLength(255)]
        public string PasswordHash { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public string? Bio { get; set; }
        public string? WebsiteLink { get; set; }
        public string? ProfileImage { get; set; }
        public string? FullName { get; set; }

        // Payment Details
        [MaxLength(100)]
        public string? PaymentUpiId { get; set; }
        public string? PaymentQrCode { get; set; }

        // Personal Details (Private)
        public DateTime? DateOfBirth { get; set; }
        public string? Gender { get; set; }

        // Social Media Links
        public string? InstagramUrl { get; set; }
        public string? FacebookUrl { get; set; }
        public string? YoutubeUrl { get; set; }

        public string AllowMessagesFrom { get; set; } = "Everyone";
        public bool ShowReadReceipts { get; set; } = true;
        
        // Monetization Details
        public bool CanMonetize { get; set; } = false;
        public bool IsManuallyEligible { get; set; } = false;
        public string MonetizationStatus { get; set; } = "None";
        public decimal EarningsBalance { get; set; } = 0.00m;
        public decimal WithdrawnAmount { get; set; } = 0.00m;
        
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public bool IsFollowing { get; set; }
    }
}
