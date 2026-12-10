
using System.ComponentModel.DataAnnotations;

namespace EShop.Models
{
    public class Order
    {
        public int Id { get; set; }

        [Required]
        public string OrderNumber { get; set; } = string.Empty;
        [Required]
        public string? UserId { get; set; }

        [Required]
        public string CustomerName { get; set; } = string.Empty;

        [Required]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required]
        public string DeliveryAddress { get; set; } = string.Empty;

        [Required]
        public string City { get; set; } = string.Empty;

        public DateTime OrderDate { get; set; } = DateTime.UtcNow;

        public string Status { get; set; } = "Pending";

        // Paystack or WhatsApp
        public string PaymentMethod { get; set; } = string.Empty;

        // Pending, Paid, Failed, or Awaiting Confirmation
        public string PaymentStatus { get; set; } = "Pending";

        public string? PaymentReference { get; set; }

        public DateTime? PaidAt { get; set; }

        public decimal TotalAmount { get; set; }

        public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    }
}
