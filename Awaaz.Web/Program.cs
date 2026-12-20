using Azure.Identity;
using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Awaaz.Web.Data;
using Awaaz.Web.Models;
using Awaaz.Web.Security;
using Awaaz.Web.Services;
using Awaaz.Web.Services.Ai;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

var keyVaultEnabled = builder.Configuration.GetValue<bool>("KeyVault:Enabled");
if (keyVaultEnabled)
{
    var vaultUriValue = builder.Configuration["KeyVault:VaultUri"];
    if (!Uri.TryCreate(vaultUriValue, UriKind.Absolute, out var vaultUri) ||
        !string.Equals(vaultUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "KeyVault:VaultUri must be a valid HTTPS URI when KeyVault:Enabled is true.");
    }

    builder.Configuration.AddAzureKeyVault(vaultUri, new DefaultAzureCredential());
}

// Add services to the container.
builder.Services.AddControllersWithViews(options => options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddMemoryCache();
builder.Services.AddScoped<HomeSummary>();
builder.Services.AddScoped<EcoAssistant>();
builder.Services.AddScoped<ComplaintTriage>();
builder.Services.AddScoped<ContentWriter>();
builder.Services.AddScoped<IAwaazAiService, AwaazAiService>();
builder.Services.AddHttpClient<GroqAiService>(client =>
{
    client.BaseAddress = new Uri("https://api.groq.com/openai/v1/");
    client.Timeout = TimeSpan.FromSeconds(6);
    client.MaxResponseContentBufferSize = 64 * 1024;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AllowAutoRedirect = false,
    UseCookies = false
}).RedactLoggedHeaders(["Authorization"]);
builder.Services.AddHttpClient<IGeminiAiService, GeminiAiService>(client =>
{
    client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/");
    client.Timeout = TimeSpan.FromSeconds(7);
    client.MaxResponseContentBufferSize = 64 * 1024;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AllowAutoRedirect = false,
    UseCookies = false
}).RedactLoggedHeaders(["x-goog-api-key"]);
builder.Services.AddHttpContextAccessor();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await context.HttpContext.Response.WriteAsync(
            "Too many requests. Please wait a moment and try again.", cancellationToken);
    };
    options.AddPolicy("Ai", context =>
    {
        var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var partition = context.User.Identity?.IsAuthenticated == true && !string.IsNullOrEmpty(id)
            ? $"user:{id}" : $"ip:{context.Connection.RemoteIpAddress}";
        return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 8,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
    options.AddPolicy("Sensitive", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 12,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

var applicationInsightsEnabled = builder.Configuration.GetValue<bool>(
    "Monitoring:ApplicationInsights:Enabled");
if (applicationInsightsEnabled)
{
    var applicationInsightsConnectionString =
        builder.Configuration["Monitoring:ApplicationInsights:ConnectionString"];
    if (string.IsNullOrWhiteSpace(applicationInsightsConnectionString))
    {
        throw new InvalidOperationException(
            "Monitoring:ApplicationInsights:ConnectionString is required when Application Insights is enabled.");
    }

    builder.Services.AddApplicationInsightsTelemetry(options =>
    {
        options.ConnectionString = applicationInsightsConnectionString;
    });
}

// Azure App Service on Linux may not expose app settings whose names begin
// with "Azure". Keep the existing configuration contract for local setups,
// but accept Linux-safe aliases for the production storage connection.
var blobConnectionString = builder.Configuration["AzureBlobStorage:ConnectionString"];
if (string.IsNullOrWhiteSpace(blobConnectionString))
{
    blobConnectionString = builder.Configuration.GetConnectionString("BlobStorageConnection")
        ?? builder.Configuration["BlobStorage:ConnectionString"];
    if (!string.IsNullOrWhiteSpace(blobConnectionString))
    {
        builder.Configuration["AzureBlobStorage:ConnectionString"] = blobConnectionString;
    }
}

var blobContainerName = builder.Configuration["AzureBlobStorage:ContainerName"];
if (string.IsNullOrWhiteSpace(blobContainerName))
{
    blobContainerName = builder.Configuration["BlobStorage:ContainerName"];
    if (!string.IsNullOrWhiteSpace(blobContainerName))
    {
        builder.Configuration["AzureBlobStorage:ContainerName"] = blobContainerName;
    }
}

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "The 'DefaultConnection' connection string is not configured.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString, sqlOptions =>
        sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 6,
            maxRetryDelay: TimeSpan.FromSeconds(10),
            errorNumbersToAdd: null)
            .CommandTimeout(60)));

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole<Guid>>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.Configure<IdentityOptions>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.AllowedForNewUsers = true;
    options.User.RequireUniqueEmail = true;
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.EventsType = typeof(ActiveUserCookieEvents);
});
builder.Services.AddScoped<ActiveUserCookieEvents>();
builder.Services.AddScoped<IdentityInitializationService>();
builder.Services.AddScoped<NoiseCategoryInitializer>();
builder.Services.AddScoped<DevelopmentDemoSeeder>();
var storageProvider = builder.Configuration["Storage:Provider"]?.Trim();
if (string.IsNullOrWhiteSpace(storageProvider))
{
    storageProvider = "Local";
}

if (!storageProvider.Equals("Local", StringComparison.OrdinalIgnoreCase) &&
    !storageProvider.Equals("AzureBlob", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException(
        "Storage:Provider must be either Local or AzureBlob.");
}

if (storageProvider.Equals("AzureBlob", StringComparison.OrdinalIgnoreCase))
{
    if (string.IsNullOrWhiteSpace(builder.Configuration["AzureBlobStorage:ConnectionString"]))
    {
        throw new InvalidOperationException(
            "AzureBlobStorage:ConnectionString is required when Storage:Provider is AzureBlob.");
    }

    if (string.IsNullOrWhiteSpace(builder.Configuration["AzureBlobStorage:ContainerName"]))
    {
        throw new InvalidOperationException(
            "AzureBlobStorage:ContainerName is required when Storage:Provider is AzureBlob.");
    }

    builder.Services.AddSingleton<AzureBlobFileStorage>();
    builder.Services.AddSingleton<IProtectedFileStorage>(serviceProvider =>
        serviceProvider.GetRequiredService<AzureBlobFileStorage>());
}
else
{
    builder.Services.AddSingleton<IProtectedFileStorage, LocalProtectedFileStorage>();
}
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddSingleton<CertificatePdfService>();
builder.Services.AddScoped<CertificateIssuanceService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<EventCoverStore>();
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    if (!app.Environment.IsEnvironment("Testing"))
    {
        var identityInitialization = scope.ServiceProvider
            .GetRequiredService<IdentityInitializationService>();
        await identityInitialization.InitializeAsync();
        await scope.ServiceProvider.GetRequiredService<NoiseCategoryInitializer>().EnsureAsync();
    }

    if (app.Environment.IsDevelopment() &&
        builder.Configuration.GetValue<bool>("AwaazDemo:Enabled"))
    {
        await scope.ServiceProvider.GetRequiredService<DevelopmentDemoSeeder>()
            .SeedAsync();
    }

    if (!app.Environment.IsEnvironment("Testing") &&
        storageProvider.Equals("AzureBlob", StringComparison.OrdinalIgnoreCase))
    {
        await scope.ServiceProvider
            .GetRequiredService<AzureBlobFileStorage>()
            .EnsureContainerAsync();
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseWhen(context => HttpMethods.IsGet(context.Request.Method) &&
    context.Request.GetTypedHeaders().Accept?.Any(x => x.MediaType == "text/html") == true,
    branch => branch.UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}"));
app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapGet("/health/live", () => Results.Ok(new { status = "Healthy" })).AllowAnonymous();
app.MapGet("/health/ready", async (ApplicationDbContext db, IServiceProvider services, HttpContext httpContext) =>
{
    async Task<bool> Probe(string name, int seconds, Func<CancellationToken, Task<bool>> check)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(httpContext.RequestAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        try
        {
            if (await check(timeout.Token)) return true;
            app.Logger.LogWarning("Readiness check failed for {Dependency}", name);
        }
        catch (Exception ex)
        {
            app.Logger.LogWarning("Readiness failure for {Dependency} ({Kind})", name, ex.GetType().Name);
        }
        return false;
    }

    httpContext.Response.Headers.CacheControl = "no-store";
    var sql = Probe("SQL", 40, async token =>
    {
        if (!db.Database.IsRelational()) return await db.Database.CanConnectAsync(token);
        await db.Database.ExecuteSqlRawAsync("SELECT 1", token);
        return true;
    });
    var blob = Probe("Blob", 10, token =>
        services.GetService<AzureBlobFileStorage>()?.CheckHealthAsync(token) ?? Task.FromResult(true));
    var healthy = (await Task.WhenAll(sql, blob)).All(result => result);
    return Results.Json(new { status = healthy ? "Healthy" : "Unavailable" }, statusCode: healthy ? 200 : 503);
}).AllowAnonymous();


app.Run();

public partial class Program;
