using System.ComponentModel.DataAnnotations;

namespace StoreFront.API.DTOs;

public class ProductStockUpdateDto
{
    [Range(0, int.MaxValue, ErrorMessage = "StockQuantity cannot be negative.")]
    public int StockQuantity { get; set; }
}
