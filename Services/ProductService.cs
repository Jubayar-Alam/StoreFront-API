using Microsoft.EntityFrameworkCore;
using Npgsql;
using StoreFront.API.Common;
using StoreFront.API.Data;
using StoreFront.API.DTOs;
using StoreFront.API.Enums;
using StoreFront.API.Helpers;
using StoreFront.API.Interfaces;
using StoreFront.API.Mappings;
using StoreFront.API.Models;

namespace StoreFront.API.Services;

public class ProductService : IProductService
{
    private readonly AppDbContext _dbContext;

    public ProductService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PaginatedResult<ProductReadDto>> GetAllProductsAsync(
        ProductQueryParameters queryParameters,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Product> query = _dbContext.Products.AsNoTracking();

        if (!queryParameters.IncludeInactive)
        {
            query = query.Where(p => p.IsActive);
        }

        if (queryParameters.CategoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == queryParameters.CategoryId.Value);
        }

        if (queryParameters.MinPrice.HasValue)
        {
            query = query.Where(p => p.Price >= queryParameters.MinPrice.Value);
        }

        if (queryParameters.MaxPrice.HasValue)
        {
            query = query.Where(p => p.Price <= queryParameters.MaxPrice.Value);
        }

        if (queryParameters.InStock.HasValue)
        {
            query = queryParameters.InStock.Value
                ? query.Where(p => p.StockQuantity > 0)
                : query.Where(p => p.StockQuantity == 0);
        }

        if (!string.IsNullOrWhiteSpace(queryParameters.Search))
        {
            var pattern = $"%{queryParameters.Search.Trim()}%";
            query = query.Where(p =>
                EF.Functions.ILike(p.Name, pattern) ||
                EF.Functions.ILike(p.Description, pattern) ||
                EF.Functions.ILike(p.Sku, pattern));
        }

        query = ApplySorting(query, queryParameters.SortOrder);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip(queryParameters.Skip)
            .Take(queryParameters.PageSize)
            .Select(p => new ProductReadDto
            {
                ProductId = p.ProductId,
                Name = p.Name,
                Description = p.Description,
                Sku = p.Sku,
                Price = p.Price,
                StockQuantity = p.StockQuantity,
                ImageUrl = p.ImageUrl,
                IsActive = p.IsActive,
                CategoryId = p.CategoryId,
                CategoryName = p.Category.Name,
                CreatedAt = p.CreatedAt,
                UpdatedAt = p.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        return new PaginatedResult<ProductReadDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
    }

    public async Task<ProductReadDto?> GetProductByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Products
            .AsNoTracking()
            .Where(p => p.ProductId == id)
            .Select(p => new ProductReadDto
            {
                ProductId = p.ProductId,
                Name = p.Name,
                Description = p.Description,
                Sku = p.Sku,
                Price = p.Price,
                StockQuantity = p.StockQuantity,
                ImageUrl = p.ImageUrl,
                IsActive = p.IsActive,
                CategoryId = p.CategoryId,
                CategoryName = p.Category.Name,
                CreatedAt = p.CreatedAt,
                UpdatedAt = p.UpdatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ProductReadDto?> GetProductBySkuAsync(string sku, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sku))
        {
            return null;
        }

        var normalizedSku = ProductMappings.NormalizeSku(sku);

        return await _dbContext.Products
            .AsNoTracking()
            .Where(p => p.Sku == normalizedSku)
            .Select(p => new ProductReadDto
            {
                ProductId = p.ProductId,
                Name = p.Name,
                Description = p.Description,
                Sku = p.Sku,
                Price = p.Price,
                StockQuantity = p.StockQuantity,
                ImageUrl = p.ImageUrl,
                IsActive = p.IsActive,
                CategoryId = p.CategoryId,
                CategoryName = p.Category.Name,
                CreatedAt = p.CreatedAt,
                UpdatedAt = p.UpdatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ServiceResult<ProductReadDto>> CreateProductAsync(
        ProductCreateDto productData,
        CancellationToken cancellationToken = default)
    {
        var categoryName = await _dbContext.Categories
            .AsNoTracking()
            .Where(c => c.CategoryId == productData.CategoryId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(cancellationToken);

        if (categoryName is null)
        {
            return ServiceResult<ProductReadDto>.Failure(
                "Selected category does not exist.",
                StatusCodes.Status400BadRequest);
        }

        var normalizedSku = ProductMappings.NormalizeSku(productData.Sku);
        var skuExists = await _dbContext.Products
            .AsNoTracking()
            .AnyAsync(p => p.Sku == normalizedSku, cancellationToken);

        if (skuExists)
        {
            return ServiceResult<ProductReadDto>.Failure(
                $"A product with SKU '{normalizedSku}' already exists.",
                StatusCodes.Status409Conflict);
        }

        var product = productData.ToEntity();
        await _dbContext.Products.AddAsync(product, cancellationToken);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return ServiceResult<ProductReadDto>.Failure(
                $"A product with SKU '{normalizedSku}' already exists.",
                StatusCodes.Status409Conflict);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            return ServiceResult<ProductReadDto>.Failure(
                "Selected category does not exist.",
                StatusCodes.Status400BadRequest);
        }

        return ServiceResult<ProductReadDto>.Success(
            product.ToReadDto(categoryName),
            StatusCodes.Status201Created);
    }

    public async Task<ServiceResult<ProductReadDto>> UpdateProductByIdAsync(
        Guid id,
        ProductUpdateDto productData,
        CancellationToken cancellationToken = default)
    {
        var product = await _dbContext.Products.FindAsync([id], cancellationToken);

        if (product is null)
        {
            return ServiceResult<ProductReadDto>.Failure(
                "Product with this ID does not exist.",
                StatusCodes.Status404NotFound);
        }

        var categoryName = await _dbContext.Categories
            .AsNoTracking()
            .Where(c => c.CategoryId == productData.CategoryId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(cancellationToken);

        if (categoryName is null)
        {
            return ServiceResult<ProductReadDto>.Failure(
                "Selected category does not exist.",
                StatusCodes.Status400BadRequest);
        }

        var normalizedSku = ProductMappings.NormalizeSku(productData.Sku);
        var skuInUse = await _dbContext.Products
            .AsNoTracking()
            .AnyAsync(p => p.Sku == normalizedSku && p.ProductId != id, cancellationToken);

        if (skuInUse)
        {
            return ServiceResult<ProductReadDto>.Failure(
                $"A product with SKU '{normalizedSku}' already exists.",
                StatusCodes.Status409Conflict);
        }

        product.ApplyUpdate(productData);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            var stillExists = await _dbContext.Products
                .AsNoTracking()
                .AnyAsync(p => p.ProductId == id, cancellationToken);

            return stillExists
                ? ServiceResult<ProductReadDto>.Failure(
                    "The product was modified by another request. Please retry.",
                    StatusCodes.Status409Conflict)
                : ServiceResult<ProductReadDto>.Failure(
                    "Product with this ID does not exist.",
                    StatusCodes.Status404NotFound);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return ServiceResult<ProductReadDto>.Failure(
                $"A product with SKU '{normalizedSku}' already exists.",
                StatusCodes.Status409Conflict);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            return ServiceResult<ProductReadDto>.Failure(
                "Selected category does not exist.",
                StatusCodes.Status400BadRequest);
        }

        return ServiceResult<ProductReadDto>.Success(product.ToReadDto(categoryName));
    }

    public async Task<ServiceResult<ProductReadDto>> UpdateProductStockAsync(
        Guid id,
        ProductStockUpdateDto stockData,
        CancellationToken cancellationToken = default)
    {
        var product = await _dbContext.Products
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.ProductId == id, cancellationToken);

        if (product is null)
        {
            return ServiceResult<ProductReadDto>.Failure(
                "Product with this ID does not exist.",
                StatusCodes.Status404NotFound);
        }

        product.StockQuantity = stockData.StockQuantity;
        product.UpdatedAt = DateTime.UtcNow;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            var stillExists = await _dbContext.Products
                .AsNoTracking()
                .AnyAsync(p => p.ProductId == id, cancellationToken);

            return stillExists
                ? ServiceResult<ProductReadDto>.Failure(
                    "The product stock was modified by another request. Please retry.",
                    StatusCodes.Status409Conflict)
                : ServiceResult<ProductReadDto>.Failure(
                    "Product with this ID does not exist.",
                    StatusCodes.Status404NotFound);
        }

        return ServiceResult<ProductReadDto>.Success(product.ToReadDto());
    }

    public async Task<bool> DeleteProductByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var product = await _dbContext.Products.FindAsync([id], cancellationToken);

        if (product is null)
        {
            return false;
        }

        _dbContext.Products.Remove(product);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }

        return true;
    }

    private static IQueryable<Product> ApplySorting(IQueryable<Product> query, string? sortOrder)
    {
        if (!string.IsNullOrWhiteSpace(sortOrder) &&
            Enum.TryParse<ProductSortOrder>(sortOrder.Trim(), true, out var parsed) &&
            Enum.IsDefined(parsed))
        {
            return parsed switch
            {
                ProductSortOrder.NameAsc => query.OrderBy(p => p.Name).ThenBy(p => p.ProductId),
                ProductSortOrder.NameDesc => query.OrderByDescending(p => p.Name).ThenBy(p => p.ProductId),
                ProductSortOrder.PriceAsc => query.OrderBy(p => p.Price).ThenBy(p => p.ProductId),
                ProductSortOrder.PriceDesc => query.OrderByDescending(p => p.Price).ThenBy(p => p.ProductId),
                ProductSortOrder.StockAsc => query.OrderBy(p => p.StockQuantity).ThenBy(p => p.ProductId),
                ProductSortOrder.StockDesc => query.OrderByDescending(p => p.StockQuantity).ThenBy(p => p.ProductId),
                ProductSortOrder.CreatedAtAsc => query.OrderBy(p => p.CreatedAt).ThenBy(p => p.ProductId),
                ProductSortOrder.CreatedAtDesc => query.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.ProductId),
                _ => query.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.ProductId)
            };
        }

        return query.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.ProductId);
    }
}
