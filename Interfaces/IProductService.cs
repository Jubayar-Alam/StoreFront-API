using StoreFront.API.Common;
using StoreFront.API.DTOs;
using StoreFront.API.Helpers;

namespace StoreFront.API.Interfaces;

public interface IProductService
{
    Task<PaginatedResult<ProductReadDto>> GetAllProductsAsync(ProductQueryParameters queryParameters, CancellationToken cancellationToken = default);
    Task<ProductReadDto?> GetProductByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ProductReadDto?> GetProductBySkuAsync(string sku, CancellationToken cancellationToken = default);
    Task<ServiceResult<ProductReadDto>> CreateProductAsync(ProductCreateDto productData, CancellationToken cancellationToken = default);
    Task<ServiceResult<ProductReadDto>> UpdateProductByIdAsync(Guid id, ProductUpdateDto productData, CancellationToken cancellationToken = default);
    Task<ServiceResult<ProductReadDto>> UpdateProductStockAsync(Guid id, ProductStockUpdateDto stockData, CancellationToken cancellationToken = default);
    Task<bool> DeleteProductByIdAsync(Guid id, CancellationToken cancellationToken = default);
}
