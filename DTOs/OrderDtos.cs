using System.ComponentModel.DataAnnotations;
using StoreFront.API.Enums;

namespace StoreFront.API.DTOs;

public class CheckoutRequestDto
{
    [Required(ErrorMessage = "Shipping address is required.")]
    [StringLength(500, MinimumLength = 10, ErrorMessage = "Shipping address must be between 10 and 500 characters.")]
    public string ShippingAddress { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Notes cannot exceed 500 characters.")]
    public string? Notes { get; set; }
}

public class OrderStatusUpdateDto : IValidatableObject
{
    [Required(ErrorMessage = "Status is required.")]
    public string Status { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(Status))
        {
            if (!Enum.TryParse<OrderStatus>(Status.Trim(), true, out var parsed) || !Enum.IsDefined(parsed))
            {
                var allowed = string.Join(", ", Enum.GetNames<OrderStatus>());
                yield return new ValidationResult($"Invalid Status. Allowed values: {allowed}.", [nameof(Status)]);
            }
        }
    }
}

public class OrderItemReadDto
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSku { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}

public class OrderReadDto
{
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public string CustomerEmail { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string ShippingAddress { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public List<OrderItemReadDto> Items { get; set; } = new();
}
