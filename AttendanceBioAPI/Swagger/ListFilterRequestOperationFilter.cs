using AttendanceBioAPI.Data.Models.Requests;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace AttendanceBioApi.Swagger;

public class ListFilterRequestOperationFilter : IOperationFilter
{
    public void Apply(
        OpenApiOperation operation,
        OperationFilterContext context)
    {
        var usesListFilterRequest =
            context.MethodInfo
                .GetParameters()
                .Any(parameter =>
                    parameter.ParameterType == typeof(ListFilterRequest));

        if (!usesListFilterRequest)
            return;

        var filtersParameter = operation.Parameters
            .FirstOrDefault(parameter =>
                parameter.Name.Equals(
                    "Filters",
                    StringComparison.OrdinalIgnoreCase) ||
                parameter.Name.Equals(
                    "filters",
                    StringComparison.OrdinalIgnoreCase));

        if (filtersParameter is not null)
        {
            operation.Parameters.Remove(filtersParameter);
        }

        operation.Parameters.Add(
            new OpenApiParameter
            {
                Name = "filters",
                In = ParameterLocation.Query,
                Required = false,
                Description =
                    "JSON filter. Example: [{\"columnName\":\"employeeStatusId\",\"operation\":\"Contains\",\"value\":\"M\"}]"
            });
    }
}