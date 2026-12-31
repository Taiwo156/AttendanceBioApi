using AttendanceBioApi.Data;
using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Security;
using AttendanceBioApi.Swagger;
using AttendanceBioAPI.Data.Auth;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Helpers;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Repo;
using AttendanceBioAPI.Hubs;
using AttendanceBioAPI.Service;
using AttendanceBioAPI.Service.Auth;
using AttendanceBioAPI.Service.Biometric;
using AttendanceBioAPI.Service.Helpers;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using AttendanceBioAPI.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Events;
using StackExchange.Redis;
using System.Text;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<JwtOptions>(
    builder.Configuration.GetSection("Jwt"));

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
    .WriteTo.File(
        path: "logs/attendance-.log",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

builder.Logging.ClearProviders();
builder.Host.UseSerilog();

builder.Services.Configure<HostOptions>(options =>
{
    options.BackgroundServiceExceptionBehavior =
        BackgroundServiceExceptionBehavior.Ignore;
});

var jwtOptions = builder.Configuration
    .GetSection("Jwt")
    .Get<JwtOptions>()
    ?? throw new InvalidOperationException(
        "JWT configuration is missing.");

if (string.IsNullOrWhiteSpace(jwtOptions.Key))
{
    throw new InvalidOperationException(
        "JWT signing key is missing.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,

            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,

            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtOptions.Key)),

            ClockSkew = TimeSpan.FromSeconds(30)
        };

        // Browsers cannot set headers on WebSockets, so SignalR sends the token in the query.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var token = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) &&
                    context.HttpContext.Request.Path.StartsWithSegments("/attendance"))
                {
                    context.Token = token;
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddHttpContextAccessor();

var dashboardOrigin = builder.Configuration["Dashboard:Origin"] ?? "*";

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token."
    });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
    options.OperationFilter<ListFilterRequestOperationFilter>();
});
builder.Services.AddHttpClient();
builder.Services.AddSignalR();

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    ConnectionMultiplexer.Connect(builder.Configuration["Redis:ConnectionString"] ?? "localhost:6379"));

builder.Services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
builder.Services.AddSingleton<IAttendanceEventsPublisher, AttendanceEventsPublisher>();
builder.Services.AddSingleton<IAttendanceSignalRPublisher, SignalRAttendanceEventsPublisher>();
builder.Services.AddScoped<IAttendanceQueryService, AttendanceQueryService>();
builder.Services.AddScoped<IDeviceSyncService, DeviceSyncService>();

builder.Services.AddSingleton<IZkbioService, ZkbioService>();
builder.Services.AddSingleton<IEmployeeResolutionService, EmployeeResolutionService>();

builder.Services.AddSingleton<IBiometricDeviceRepository, BiometricDeviceRepository>();
builder.Services.AddSingleton<IBiometricDeviceFactory, BiometricDeviceFactory>();
builder.Services.AddSingleton<ICompanyRepository, CompanyRepository>();

builder.Services.AddScoped<ICompanyProfileRepository, CompanyProfileRepository>();
builder.Services.AddScoped<ICompanyStandardRepository, CompanyStandardRepository>();
builder.Services.AddScoped<ICompanyService, CompanyService>();

builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

builder.Services.AddScoped<ILeaveBalanceRepository, LeaveBalanceRepository>();
builder.Services.AddScoped<ILeaveBalanceService, LeaveBalanceService>();

builder.Services.AddScoped<ILeaveTypeRepository, LeaveTypeRepository>();
builder.Services.AddScoped<ILeaveTypeService, LeaveTypeService>();
builder.Services.AddScoped<ILeaveRequestRepository, LeaveRequestRepository>();
builder.Services.AddScoped<ILeaveRequestService, LeaveRequestService>();
builder.Services.AddScoped<AttendanceBioAPI.Data.Interfaces.IWorkflowRepository, AttendanceBioAPI.Data.Repo.WorkflowRepository>();
builder.Services.AddScoped<AttendanceBioAPI.Service.Interfaces.IWorkflowService, AttendanceBioAPI.Service.WorkflowService>();

builder.Services.AddScoped<AttendanceBioAPI.Data.Interfaces.ISalaryRepository, AttendanceBioAPI.Data.Repo.SalaryRepository>();
builder.Services.AddScoped<AttendanceBioAPI.Data.Interfaces.IPaymentDetailsRepository, AttendanceBioAPI.Data.Repo.PaymentDetailsRepository>();
builder.Services.AddScoped<AttendanceBioAPI.Data.Interfaces.ILoanRepository, AttendanceBioAPI.Data.Repo.LoanRepository>();
builder.Services.AddScoped<AttendanceBioAPI.Service.Interfaces.ISalaryService, AttendanceBioAPI.Service.SalaryService>();
builder.Services.AddScoped<AttendanceBioAPI.Service.Interfaces.IPaymentDetailsService, AttendanceBioAPI.Service.PaymentDetailsService>();
builder.Services.AddScoped<AttendanceBioAPI.Service.Interfaces.ILoanService, AttendanceBioAPI.Service.LoanService>();
builder.Services.AddScoped<AttendanceBioAPI.Data.Interfaces.INotificationRepository, AttendanceBioAPI.Data.Repo.NotificationRepository>();
builder.Services.AddScoped<AttendanceBioAPI.Service.Interfaces.INotificationService, AttendanceBioAPI.Service.NotificationService>();

builder.Services.AddScoped<AttendanceBioAPI.Data.Interfaces.IPayrollRunRepository, AttendanceBioAPI.Data.Repo.PayrollRunRepository>();
builder.Services.AddScoped<AttendanceBioAPI.Service.Interfaces.IPayrollRunService, AttendanceBioAPI.Service.PayrollRunService>();

builder.Services.AddScoped<AttendanceBioAPI.Service.Interfaces.IPayrollReportService, AttendanceBioAPI.Service.PayrollReportService>();

builder.Services.AddSingleton<IAdmsDeviceTracker, AdmsDeviceTracker>();
builder.Services.AddScoped<IAdmsService, AdmsService>();

builder.Services.AddScoped<SecurityHelper>();

builder.Services.AddScoped<IUserLocationScopeRepository, UserLocationScopeRepository>();

builder.Services.AddScoped<IRoleLocationScopeRepository, RoleLocationScopeRepository>();

builder.Services.AddSingleton<CompanyResolutionService>();
builder.Services.AddSingleton<ICompanyResolutionService>(sp => sp.GetRequiredService<CompanyResolutionService>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<CompanyResolutionService>());

builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
builder.Services.AddScoped<IEmployeeService, EmployeeService>();

builder.Services.AddScoped<IEmployeeTypeRepository, EmployeeTypeRepository>();
builder.Services.AddScoped<IDepartmentRepository, DepartmentRepository>();
builder.Services.AddScoped<IDesignationRepository, DesignationRepository>();
builder.Services.AddScoped<ICompanyBranchRepository, CompanyBranchRepository>();
builder.Services.AddScoped<IEmployeeStatusTypeRepository, EmployeeStatusTypeRepository>();
builder.Services.AddScoped<IEmployeeStatusRepository, EmployeeStatusRepository>();

builder.Services.AddScoped<IEmployeeTypeService, EmployeeTypeService>();
builder.Services.AddScoped<IDepartmentService, DepartmentService>();
builder.Services.AddScoped<IDesignationService, DesignationService>();
builder.Services.AddScoped<ICompanyBranchService, CompanyBranchService>();
builder.Services.AddScoped<IEmployeeStatusTypeService, EmployeeStatusTypeService>();
builder.Services.AddScoped<IEmployeeStatusService, EmployeeStatusService>();
builder.Services.AddScoped<EmployeeIdGenerator>();

// RBAC
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IAuditLogRepository, AuditLogRepository>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<IPermissionRepository, PermissionRepository>();
builder.Services.AddScoped<IPermissionService, PermissionService>();

// Role-based access control (new)
builder.Services.AddScoped<IRoleRepository, RoleRepository>();
builder.Services.AddScoped<ITenantScope, HttpTenantScope>();
builder.Services.AddScoped<IRolePermissionService, RolePermissionService>();
builder.Services.AddScoped<IUserAccountService, UserAccountService>();

builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionHandler>();

builder.Services.AddSingleton<QueryFilterBuilder>();

builder.Services.AddSingleton<AttendancePollerService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<AttendancePollerService>());
builder.Services.AddHostedService<OvertimePollerService>();
builder.Services.AddHostedService<RedisSubscriberService>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("DashboardPolicy", policy =>
    {
        if (dashboardOrigin == "*")
        {
            policy.SetIsOriginAllowed(origin => true)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
        else
        {
            policy.WithOrigins(dashboardOrigin.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
    });
});


var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "AttendanceBioApi V1");
});
app.UseStaticFiles();
app.UseRouting();

app.UseCors("DashboardPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<AttendanceHub>("/attendance");

app.Run();


