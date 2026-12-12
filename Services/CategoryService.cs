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

public class CategoryService : ICategoryService
{
    private readonly AppDbContext _dbContext;

    public CategoryService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PaginatedResult<CategoryReadDto>> GetAllCategoriesAsync(
        QueryParameters queryParameters,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Category> query = _dbContext.Categories.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(queryParameters.Search))
        {
            var pattern = $"%{queryParameters.Search.Trim()}%";
            query = query.Where(c =>
                EF.Functions.ILike(c.Name, pattern) ||
                EF.Functions.ILike(c.Description, pattern));
        }

        query = ApplySorting(query, queryParameters.SortOrder);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip(queryParameters.Skip)
            .Take(queryParameters.PageSize)
            .Select(c => new CategoryReadDto
            {
                CategoryId = c.CategoryId,
                Name = c.Name,
                Description = c.Description,
                ProductCount = c.Products.Count,
                CreatedAt = c.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return new PaginatedResult<CategoryReadDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
    }

    public async Task<CategoryReadDto?> GetCategoryByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Categories
            .AsNoTracking()
            .Where(c => c.CategoryId == id)
            .Select(c => new CategoryReadDto
            {
                CategoryId = c.CategoryId,
                Name = c.Name,
                Description = c.Description,
                ProductCount = c.Products.Count,
                CreatedAt = c.CreatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<CategoryReadDto> CreateCategoryAsync(
        CategoryCreateDto categoryData,
        CancellationToken cancellationToken = default)
    {
        var category = categoryData.ToEntity();

        await _dbContext.Categories.AddAsync(category, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return category.ToReadDto();
    }

    public async Task<CategoryReadDto?> UpdateCategoryByIdAsync(
        Guid id,
        CategoryUpdateDto categoryData,
        CancellationToken cancellationToken = default)
    {
        var category = await _dbContext.Categories.FindAsync([id], cancellationToken);

        if (category is null)
        {
            return null;
        }

        category.ApplyUpdate(categoryData);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }

        var productCount = await _dbContext.Products
            .AsNoTracking()
            .CountAsync(p => p.CategoryId == id, cancellationToken);

        return category.ToReadDto(productCount);
    }

    public async Task<ServiceResult<bool>> DeleteCategoryByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await _dbContext.Categories.FindAsync([id], cancellationToken);

        if (category is null)
        {
            return ServiceResult<bool>.Failure("Category with this ID does not exist.", StatusCodes.Status404NotFound);
        }

        var hasProducts = await _dbContext.Products
            .AsNoTracking()
            .AnyAsync(p => p.CategoryId == id, cancellationToken);

        if (hasProducts)
        {
            return ServiceResult<bool>.Failure(
                "Cannot delete category because it still has associated products.",
                StatusCodes.Status409Conflict);
        }

        _dbContext.Categories.Remove(category);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<bool>.Failure("Category with this ID does not exist.", StatusCodes.Status404NotFound);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            return ServiceResult<bool>.Failure(
                "Cannot delete category because it still has associated products.",
                StatusCodes.Status409Conflict);
        }

        return ServiceResult<bool>.Success(true);
    }

    private static IQueryable<Category> ApplySorting(IQueryable<Category> query, string? sortOrder)
    {
        if (!string.IsNullOrWhiteSpace(sortOrder) &&
            Enum.TryParse<SortOrder>(sortOrder.Trim(), true, out var parsed) &&
            Enum.IsDefined(parsed))
        {
            return parsed switch
            {
                SortOrder.NameAsc => query.OrderBy(c => c.Name).ThenBy(c => c.CategoryId),
                SortOrder.NameDesc => query.OrderByDescending(c => c.Name).ThenBy(c => c.CategoryId),
                SortOrder.DescriptionAsc => query.OrderBy(c => c.Description).ThenBy(c => c.CategoryId),
                SortOrder.DescriptionDesc => query.OrderByDescending(c => c.Description).ThenBy(c => c.CategoryId),
                SortOrder.CreatedAtAsc => query.OrderBy(c => c.CreatedAt).ThenBy(c => c.CategoryId),
                SortOrder.CreatedAtDesc => query.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.CategoryId),
                _ => query.OrderBy(c => c.Name).ThenBy(c => c.CategoryId)
            };
        }

        return query.OrderBy(c => c.Name).ThenBy(c => c.CategoryId);
    }
}
