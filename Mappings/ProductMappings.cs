using StoreFront.API.DTOs;
using StoreFront.API.Models;

namespace StoreFront.API.Mappings;

public static class ProductMappings
{
    public static ProductReadDto ToReadDto(this Product product, string? categoryName = null)
    {
        return new ProductReadDto
        {
            ProductId = product.ProductId,
            Name = product.Name,
            Description = product.Description,
            Sku = product.Sku,
            Price = product.Price,
            StockQuantity = product.StockQuantity,
            ImageUrl = product.ImageUrl,
            IsActive = product.IsActive,
            CategoryId = product.CategoryId,
            CategoryName = categoryName ?? product.Category?.Name ?? string.Empty,
            CreatedAt = product.CreatedAt,
            UpdatedAt = product.UpdatedAt
        };
    }

    public static Product ToEntity(this ProductCreateDto dto)
    {
        return new Product
        {
            Name = dto.Name.Trim(),
            Description = dto.Description.Trim(),
            Sku = NormalizeSku(dto.Sku),
            Price = dto.Price,
            StockQuantity = dto.StockQuantity,
            ImageUrl = string.IsNullOrWhiteSpace(dto.ImageUrl) ? null : dto.ImageUrl.Trim(),
            IsActive = dto.IsActive,
            CategoryId = dto.CategoryId
        };
    }

    public static void ApplyUpdate(this Product product, ProductUpdateDto dto)
    {
        product.Name = dto.Name.Trim();
        product.Description = dto.Description.Trim();
        product.Sku = NormalizeSku(dto.Sku);
        product.Price = dto.Price;
        product.StockQuantity = dto.StockQuantity;
        product.ImageUrl = string.IsNullOrWhiteSpace(dto.ImageUrl) ? null : dto.ImageUrl.Trim();
        product.IsActive = dto.IsActive;
        product.CategoryId = dto.CategoryId;
        product.UpdatedAt = DateTime.UtcNow;
    }

    // Stored uppercase so the unique index enforces case-insensitive SKUs in PostgreSQL
    public static string NormalizeSku(string sku)
    {
        return sku.Trim().ToUpperInvariant();
    }
}
