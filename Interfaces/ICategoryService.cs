using StoreFront.API.Common;
using StoreFront.API.DTOs;
using StoreFront.API.Helpers;

namespace StoreFront.API.Interfaces;

public interface ICategoryService
{
    Task<PaginatedResult<CategoryReadDto>> GetAllCategoriesAsync(QueryParameters queryParameters, CancellationToken cancellationToken = default);
    Task<CategoryReadDto?> GetCategoryByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CategoryReadDto> CreateCategoryAsync(CategoryCreateDto categoryData, CancellationToken cancellationToken = default);
    Task<CategoryReadDto?> UpdateCategoryByIdAsync(Guid id, CategoryUpdateDto categoryData, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> DeleteCategoryByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
