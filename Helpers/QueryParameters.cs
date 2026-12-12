using System.ComponentModel.DataAnnotations;
using StoreFront.API.Enums;

namespace StoreFront.API.Helpers;

public class QueryParameters : IValidatableObject
{
    public const int MaxPageSize = 50;

    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 6;
    public string? Search { get; set; }
    public string? SortOrder { get; set; }

    public int Skip => (int)((long)(PageNumber - 1) * PageSize);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PageNumber < 1)
        {
            yield return new ValidationResult("PageNumber must be at least 1.", [nameof(PageNumber)]);
        }

        if (PageSize < 1 || PageSize > MaxPageSize)
        {
            yield return new ValidationResult($"PageSize must be between 1 and {MaxPageSize}.", [nameof(PageSize)]);
        }

        if (PageNumber >= 1 && PageSize >= 1)
        {
            long offset = (long)(PageNumber - 1) * PageSize;
            if (offset > int.MaxValue)
            {
                yield return new ValidationResult("The requested page offset exceeds the supported range.", [nameof(PageNumber)]);
            }
        }

        if (!string.IsNullOrWhiteSpace(SortOrder))
        {
            if (!Enum.TryParse<SortOrder>(SortOrder.Trim(), true, out var parsed) || !Enum.IsDefined(parsed))
            {
                var allowedValues = string.Join(", ", Enum.GetNames<SortOrder>());
                yield return new ValidationResult($"Invalid SortOrder. Allowed values: {allowedValues}.", [nameof(SortOrder)]);
            }
        }
    }
}
