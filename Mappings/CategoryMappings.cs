using StoreFront.API.DTOs;
using StoreFront.API.Models;

namespace StoreFront.API.Mappings;

public static class CategoryMappings
{
    public static CategoryReadDto ToReadDto(this Category category, int productCount = 0)
    {
        return new CategoryReadDto
        {
            CategoryId = category.CategoryId,
            Name = category.Name,
            Description = category.Description,
            ProductCount = productCount,
            CreatedAt = category.CreatedAt
        };
    }

    public static Category ToEntity(this CategoryCreateDto dto)
    {
        return new Category
        {
            Name = dto.Name.Trim(),
            Description = dto.Description.Trim()
        };
    }

    public static void ApplyUpdate(this Category category, CategoryUpdateDto dto)
    {
        category.Name = dto.Name.Trim();
        category.Description = dto.Description.Trim();
    }
}
