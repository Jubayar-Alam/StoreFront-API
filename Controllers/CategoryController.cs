using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StoreFront.API.Common;
using StoreFront.API.DTOs;
using StoreFront.API.Enums;
using StoreFront.API.Helpers;
using StoreFront.API.Interfaces;

namespace StoreFront.API.Controllers;

[ApiController]
[Route("api/v1/categories")]
public class CategoryController : ControllerBase
{
    private readonly ICategoryService _categoryService;

    public CategoryController(ICategoryService categoryService)
    {
        _categoryService = categoryService;
    }

    [HttpGet]
    public async Task<IActionResult> GetCategories(
        [FromQuery] QueryParameters queryParameters,
        CancellationToken cancellationToken)
    {
        var categories = await _categoryService.GetAllCategoriesAsync(queryParameters, cancellationToken);
        return Ok(ApiResponse<PaginatedResult<CategoryReadDto>>.SuccessResponse(
            categories,
            StatusCodes.Status200OK,
            "Categories retrieved successfully"));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetCategoryById(Guid id, CancellationToken cancellationToken)
    {
        var category = await _categoryService.GetCategoryByIdAsync(id, cancellationToken);

        if (category is null)
        {
            return NotFound(ApiResponse<object>.ErrorResponse(
                ["Category with this ID does not exist."],
                StatusCodes.Status404NotFound,
                "Category not found"));
        }

        return Ok(ApiResponse<CategoryReadDto>.SuccessResponse(
            category,
            StatusCodes.Status200OK,
            "Category retrieved successfully"));
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPost]
    public async Task<IActionResult> CreateCategory(
        [FromBody] CategoryCreateDto categoryData,
        CancellationToken cancellationToken)
    {
        var createdCategory = await _categoryService.CreateCategoryAsync(categoryData, cancellationToken);
        var response = ApiResponse<CategoryReadDto>.SuccessResponse(
            createdCategory,
            StatusCodes.Status201Created,
            "Category created successfully");

        return CreatedAtAction(nameof(GetCategoryById), new { id = createdCategory.CategoryId }, response);
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateCategory(
        Guid id,
        [FromBody] CategoryUpdateDto categoryData,
        CancellationToken cancellationToken)
    {
        var updatedCategory = await _categoryService.UpdateCategoryByIdAsync(id, categoryData, cancellationToken);

        if (updatedCategory is null)
        {
            return NotFound(ApiResponse<object>.ErrorResponse(
                ["Category with this ID does not exist."],
                StatusCodes.Status404NotFound,
                "Category not found"));
        }

        return Ok(ApiResponse<CategoryReadDto>.SuccessResponse(
            updatedCategory,
            StatusCodes.Status200OK,
            "Category updated successfully"));
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken cancellationToken)
    {
        var result = await _categoryService.DeleteCategoryByIdAsync(id, cancellationToken);

        if (!result.IsSuccess)
        {
            var summary = result.StatusCode == StatusCodes.Status409Conflict
                ? "Category cannot be deleted"
                : "Category not found";

            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, summary));
        }

        return Ok(ApiResponse<object>.SuccessResponse(
            null,
            StatusCodes.Status200OK,
            "Category deleted successfully"));
    }
}
