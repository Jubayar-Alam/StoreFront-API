using System.ComponentModel.DataAnnotations;

namespace StoreFront.API.DTOs;

public class CategoryCreateDto
{
    [Required(ErrorMessage = "Category name is required.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Category name must be between 3 and 100 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Category description is required.")]
    [StringLength(500, MinimumLength = 3, ErrorMessage = "Category description must be between 3 and 500 characters.")]
    public string Description { get; set; } = string.Empty;
}
