using System.Text.Json.Serialization;
using GameStore.API.Infrastructure;
using GameStore.API.Middleware;
using GameStore.Application;
using GameStore.Application.Abstractions;
using GameStore.Application.Abstractions.Payments;
using GameStore.Infrastructure;
using GameStore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Слои подключаются каждый своим расширением: API ничего не знает об их внутренностях.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        // Enum'ы в JSON строками — контракт стабильнее и читаемее.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddOpenApi();

var app = builder.Build();

// Ошибки в единый ProblemDetails-формат.
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    // Только вне Development: иначе http-профиль (5066) редиректил бы на неработающий https.
    app.UseHttpsRedirection();
}

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok", utc = DateTime.UtcNow }));

await InitializeDatabaseAsync(app);

app.Run();

static async Task InitializeDatabaseAsync(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    var dbContext = scope.ServiceProvider.GetRequiredService<GameStoreDbContext>();

    await dbContext.Database.MigrateAsync();
    logger.LogInformation("Миграции БД применены");

    if (app.Environment.IsDevelopment())
    {
        await DatabaseSeeder.SeedAsync(dbContext, logger);
    }

    var registry = scope.ServiceProvider.GetRequiredService<IPaymentProviderRegistry>();
    var providers = string.Join(
        ", ",
        registry.GetAll().Select(provider =>
            $"{provider.Name} ({(provider.IsConfigured ? "готов" : "не настроен")})"));

    logger.LogInformation("Платёжные провайдеры: {Providers}", providers);
    logger.LogInformation("Провайдер по умолчанию: {Default}", registry.DefaultProviderName);
}
