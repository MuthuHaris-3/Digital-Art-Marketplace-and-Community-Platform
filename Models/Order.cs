using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace heart.Models
{
    public class Order
    {
        [Key]
        public int OrderId { get; set; }

        public int BuyerId { get; set; }
        public int SellerId { get; set; }

        public int ItemId { get; set; } // Could link to a Product/Post table
        public string ItemTitle { get; set; }
        
        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        public string ShippingAddress { get; set; }
        public string PhoneNumber { get; set; }
        public string BuyerName { get; set; }
        public string MessageToSeller { get; set; }
        public int Quantity { get; set; } = 1;

        public DateTime OrderDate { get; set; } = DateTime.Now;
        public string Status { get; set; } = "Completed";
    }
}
