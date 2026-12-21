using AttendanceBioApi.Models.Requests;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AttendanceBioAPI.Data.Models.Requests;

[ModelBinder(BinderType = typeof(ListFilterRequestModelBinder))]
public class ListFilterRequest
{
    public int Page { get; set; } = 1;

    public int Limit { get; set; } = 10;

    public string? SortBy { get; set; }

    public string SortOrder { get; set; } = "asc";

    public string? Search { get; set; }

    [BindNever]
    public List<FilterCriteria> Filters { get; set; } = [];
}