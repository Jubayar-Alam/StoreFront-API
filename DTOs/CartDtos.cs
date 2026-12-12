using System.ComponentModel.DataAnnotations;

namespace StoreFront.API.DTOs;

public class CartItemAddDto : IValidatableObject
{
    public Guid ProductId { get; set; }

    [Range(1, 1000, ErrorMessage = "Quantity must be between 1 and 1,000.")]
    public int Quantity { get; set; } = 1;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ProductId == Guid.Empty)
        {
            yield return new ValidationResult("ProductId is required.", [nameof(ProductId)]);
        }
    }
}

public class CartItemUpdateDto
{
    [Range(0, 1000, ErrorMessage = "Quantity must be between 0 and 1,000.")]
    public int Quantity { get; set; }
}

public class CartItemReadDto
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSku { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public int AvailableStock { get; set; }
    public bool IsActive { get; set; }
    public decimal LineTotal { get; set; }
}

public class CartReadDto
{
    public Guid? CartId { get; set; }
    public List<CartItemReadDto> Items { get; set; } = new();
    public int TotalItems { get; set; }
    public decimal Subtotal { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
