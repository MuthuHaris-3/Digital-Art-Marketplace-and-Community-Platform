using System;
using System.ComponentModel.DataAnnotations;

namespace heart.Models
{
    public class CartItem
    {
        [Key]
        public int CartItemId { get; set; }
        
        [Required]
        public int UserId { get; set; }
        
        [Required]
        public int PostId { get; set; }
        
        [Required]
        [Range(1, int.MaxValue)]
        public int Quantity { get; set; } = 1;
        
        public DateTime AddedAt { get; set; } = DateTime.Now;
        
        // Navigation properties for display
        public Post Post { get; set; }
    }
}
