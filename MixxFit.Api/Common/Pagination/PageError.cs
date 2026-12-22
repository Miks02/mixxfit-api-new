using MixxFit.Api.Common.Results;

namespace MixxFit.Api.Common.Pagination;

public static class PageError
{
    public static Error InvalidLimit()
        => new("Page.InvalidLimit", "Page limit or size is not valid. Try specifying it directly.", ErrorType.Validation);
}
