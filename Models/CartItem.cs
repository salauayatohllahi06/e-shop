
namespace EShop.Models
{
    public class CartItem
    {
        public int ProductId { get; set; }

        public string Name { get; set; } = string.Empty;

        public decimal Price { get; set; }

        public string ImageUrl { get; set; } = string.Empty;

        public int Quantity { get; set; }

        public int Stock { get; set; }
    }
}
