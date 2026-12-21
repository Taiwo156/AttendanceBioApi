using AttendanceBioApi.Models.Requests;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.Text.Json;

namespace AttendanceBioAPI.Data.Models.Requests;

public class ListFilterRequestModelBinder : IModelBinder
{
    private static readonly HashSet<string> ReservedParameters =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "page",
            "limit",
            "pageSize",
            "sortBy",
            "sortOrder",
            "search",
            "filters"
        };

    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var request = Activator.CreateInstance(
            bindingContext.ModelType
        ) as ListFilterRequest;

        if (request is null)
        {
            bindingContext.Result =
                ModelBindingResult.Failed();

            return Task.CompletedTask;
        }

        var query = bindingContext.HttpContext.Request.Query;

        // -----------------------------
        // Pagination
        // -----------------------------

        if (query.TryGetValue("page", out var pageValue) &&
            int.TryParse(
                pageValue.FirstOrDefault(),
                out var page))
        {
            request.Page = page;
        }

        if (query.TryGetValue("limit", out var limitValue) &&
            int.TryParse(
                limitValue.FirstOrDefault(),
                out var limit))
        {
            request.Limit = limit;
        }
        else if (query.TryGetValue("pageSize", out var pageSizeValue) &&
                 int.TryParse(
                     pageSizeValue.FirstOrDefault(),
                     out var pageSize))
        {
            request.Limit = pageSize;
        }

        // -----------------------------
        // Sorting
        // -----------------------------

        if (query.TryGetValue("sortBy", out var sortBy))
        {
            request.SortBy =
                sortBy.FirstOrDefault();
        }

        if (query.TryGetValue("sortOrder", out var sortOrder))
        {
            request.SortOrder =
                sortOrder.FirstOrDefault() ?? "asc";
        }

        // -----------------------------
        // Search
        // -----------------------------

        if (query.TryGetValue("search", out var search))
        {
            request.Search =
                search.FirstOrDefault();
        }

        // -----------------------------
        // Filters
        // -----------------------------

        if (query.TryGetValue("filters", out var filters))
        {
            var filtersJson =
                filters.FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(filtersJson))
            {
                try
                {
                    var jsonOptions = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };

                    // First try the expected array format.
                    var parsedFilters =
                        JsonSerializer.Deserialize<List<FilterCriteria>>(
                            filtersJson,
                            jsonOptions);

                    if (parsedFilters is not null)
                    {
                        request.Filters = parsedFilters;
                    }
                }
                catch (JsonException)
                {
                    try
                    {
                        // If a single object was supplied,
                        // automatically wrap it in a list.
                        var singleFilter =
                            JsonSerializer.Deserialize<FilterCriteria>(
                                filtersJson,
                                new JsonSerializerOptions
                                {
                                    PropertyNameCaseInsensitive = true
                                });

                        if (singleFilter is not null)
                        {
                            request.Filters =
                            [
                                singleFilter
                            ];
                        }
                    }
                    catch (JsonException)
                    {
                        bindingContext.ModelState.AddModelError(
                            "filters",
                            "Invalid filters JSON format.");
                    }
                }
            }
        }

        // -----------------------------
        // Normalize values
        // -----------------------------

        request.Page =
            Math.Max(1, request.Page);

        request.Limit =
            Math.Clamp(
                request.Limit,
                1,
                100);

        request.SortOrder =
            string.Equals(
                request.SortOrder,
                "desc",
                StringComparison.OrdinalIgnoreCase)
                ? "desc"
                : "asc";

        bindingContext.Result =
            ModelBindingResult.Success(request);

        return Task.CompletedTask;
    }
}