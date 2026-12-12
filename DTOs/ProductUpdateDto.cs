using System.ComponentModel.DataAnnotations;

namespace StoreFront.API.DTOs;

public class ProductUpdateDto : IValidatableObject
{
    [Required(ErrorMessage = "Product name is required.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Product name must be between 3 and 150 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Product description is required.")]
    [StringLength(2000, MinimumLength = 3, ErrorMessage = "Product description must be between 3 and 2000 characters.")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "SKU is required.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "SKU must be between 2 and 50 characters.")]
    public string Sku { get; set; } = string.Empty;

    [Range(0.01, 1000000, ErrorMessage = "Price must be between 0.01 and 1,000,000.")]
    public decimal Price { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "StockQuantity cannot be negative.")]
    public int StockQuantity { get; set; }

    [Url(ErrorMessage = "ImageUrl must be a valid URL.")]
    [StringLength(500, ErrorMessage = "ImageUrl cannot exceed 500 characters.")]
    public string? ImageUrl { get; set; }

    public bool IsActive { get; set; } = true;

    public Guid CategoryId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CategoryId == Guid.Empty)
        {
            yield return new ValidationResult("CategoryId is required.", [nameof(CategoryId)]);
        }
    }
}
