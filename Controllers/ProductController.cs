using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StoreFront.API.Common;
using StoreFront.API.DTOs;
using StoreFront.API.Enums;
using StoreFront.API.Helpers;
using StoreFront.API.Interfaces;

namespace StoreFront.API.Controllers;

[ApiController]
[Route("api/v1/products")]
public class ProductController : ControllerBase
{
    private readonly IProductService _productService;

    public ProductController(IProductService productService)
    {
        _productService = productService;
    }

    [HttpGet]
    public async Task<IActionResult> GetProducts(
        [FromQuery] ProductQueryParameters queryParameters,
        CancellationToken cancellationToken)
    {
        // Non-admin callers should only ever see active catalog items
        if (queryParameters.IncludeInactive && !User.IsInRole(nameof(UserRole.Admin)))
        {
            queryParameters.IncludeInactive = false;
        }

        var products = await _productService.GetAllProductsAsync(queryParameters, cancellationToken);
        return Ok(ApiResponse<PaginatedResult<ProductReadDto>>.SuccessResponse(
            products,
            StatusCodes.Status200OK,
            "Products retrieved successfully"));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetProductById(Guid id, CancellationToken cancellationToken)
    {
        var product = await _productService.GetProductByIdAsync(id, cancellationToken);

        if (product is null)
        {
            return NotFound(ApiResponse<object>.ErrorResponse(
                ["Product with this ID does not exist."],
                StatusCodes.Status404NotFound,
                "Product not found"));
        }

        return Ok(ApiResponse<ProductReadDto>.SuccessResponse(
            product,
            StatusCodes.Status200OK,
            "Product retrieved successfully"));
    }

    [HttpGet("sku/{sku}")]
    public async Task<IActionResult> GetProductBySku(string sku, CancellationToken cancellationToken)
    {
        var product = await _productService.GetProductBySkuAsync(sku, cancellationToken);

        if (product is null)
        {
            return NotFound(ApiResponse<object>.ErrorResponse(
                ["Product with this SKU does not exist."],
                StatusCodes.Status404NotFound,
                "Product not found"));
        }

        return Ok(ApiResponse<ProductReadDto>.SuccessResponse(
            product,
            StatusCodes.Status200OK,
            "Product retrieved successfully"));
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPost]
    public async Task<IActionResult> CreateProduct(
        [FromBody] ProductCreateDto productData,
        CancellationToken cancellationToken)
    {
        var result = await _productService.CreateProductAsync(productData, cancellationToken);

        if (!result.IsSuccess)
        {
            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, "Product creation failed"));
        }

        var createdProduct = result.Data!;
        var response = ApiResponse<ProductReadDto>.SuccessResponse(
            createdProduct,
            StatusCodes.Status201Created,
            "Product created successfully");

        return CreatedAtAction(nameof(GetProductById), new { id = createdProduct.ProductId }, response);
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateProduct(
        Guid id,
        [FromBody] ProductUpdateDto productData,
        CancellationToken cancellationToken)
    {
        var result = await _productService.UpdateProductByIdAsync(id, productData, cancellationToken);

        if (!result.IsSuccess)
        {
            var summary = result.StatusCode == StatusCodes.Status404NotFound
                ? "Product not found"
                : "Product update failed";

            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, summary));
        }

        return Ok(ApiResponse<ProductReadDto>.SuccessResponse(
            result.Data,
            StatusCodes.Status200OK,
            "Product updated successfully"));
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPatch("{id:guid}/stock")]
    public async Task<IActionResult> UpdateProductStock(
        Guid id,
        [FromBody] ProductStockUpdateDto stockData,
        CancellationToken cancellationToken)
    {
        var result = await _productService.UpdateProductStockAsync(id, stockData, cancellationToken);

        if (!result.IsSuccess)
        {
            var summary = result.StatusCode == StatusCodes.Status404NotFound
                ? "Product not found"
                : "Product stock update failed";

            return StatusCode(
                result.StatusCode,
                ApiResponse<object>.ErrorResponse([result.ErrorMessage!], result.StatusCode, summary));
        }

        return Ok(ApiResponse<ProductReadDto>.SuccessResponse(
            result.Data,
            StatusCodes.Status200OK,
            "Product stock updated successfully"));
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteProduct(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await _productService.DeleteProductByIdAsync(id, cancellationToken);

        if (!deleted)
        {
            return NotFound(ApiResponse<object>.ErrorResponse(
                ["Product with this ID does not exist."],
                StatusCodes.Status404NotFound,
                "Product not found"));
        }

        return Ok(ApiResponse<object>.SuccessResponse(
            null,
            StatusCodes.Status200OK,
            "Product deleted successfully"));
    }
}
