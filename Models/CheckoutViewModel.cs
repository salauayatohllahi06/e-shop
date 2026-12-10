
using System.ComponentModel.DataAnnotations;

namespace EShop.Models
{
    public class CheckoutViewModel
    {
        [Required(ErrorMessage = "Enter your full name.")]
        [StringLength(100)]
        public string CustomerName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Enter your email address.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Enter your phone number.")]
        [Phone(ErrorMessage = "Enter a valid phone number.")]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Enter your delivery address.")]
        public string DeliveryAddress { get; set; } = string.Empty;

        [Required(ErrorMessage = "Enter your city.")]
        public string City { get; set; } = string.Empty;

        [Required(ErrorMessage = "Choose a payment method.")]
        [RegularExpression("^(Paystack|WhatsApp)$",
            ErrorMessage = "Choose Paystack or WhatsApp.")]
        public string PaymentMethod { get; set; } = "Paystack";

        public List<CartItem> CartItems { get; set; } = new();
    }
}
