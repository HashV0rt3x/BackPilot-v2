using Amazon.Runtime;
using Amazon.S3;
using Backup.Components;
using Backup.Database.AppDbContexts;
using Backup.Database.Seeders;
using Backup.Middlewares;
using Backup.Service.Helpers;
using Backup.Service.IServices;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Text.Json.Serialization;
using Backup.Domain.Entitys;
using Backup.Service.Services;

var builder = WebApplication.CreateBuilder(args);

// ----------------- Logging ------------------
builder.Host.UseSerilog((ctx, services, config) =>
{
    config.ReadFrom.Configuration(ctx.Configuration)
          .Enrich.FromLogContext()
          .WriteTo.Console();
});
 
// ----------------- AWS S3 -------------------
var awsOptions = builder.Configuration.GetSection("AWS");
builder.Services.AddSingleton<IAmazonS3>(sp =>
{
    var config = new AmazonS3Config
    {
        ServiceURL = awsOptions["ServiceURL"],
        ForcePathStyle = true,
        AuthenticationRegion = awsOptions["Region"]
    };
    var credentials = new BasicAWSCredentials(awsOptions["AccessKey"], awsOptions["SecretKey"]);
    return new AmazonS3Client(credentials, config);
});
 
// ----------------- DB Context ----------------
builder.Services.Configure<HostOptions>(options =>
{
    options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore;
});
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// ----------------- Services ------------------
builder.Services.AddServices();
builder.Services.AddAutoMapper(typeof(Program));
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient();
builder.Services.AddJwtService(builder.Configuration);
builder.Services.AddSwaggerService();

// ----------------- Controllers ----------------
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.JsonSerializerOptions.WriteIndented = true;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ----------------- CORS Configuration ------------------
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(
                "http://localhost:3000",
                "http://172.17.6.87:3000",
                "http://localhost:5173",
                "https://your-production-domain.com"
            )
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials();
    });
});

// ----------------- Build App -----------------
var app = builder.Build();

// ----------------- Send Startup Notification (GLOBAL ADMIN ONLY) -----------------
try
{
    using var scope = app.Services.CreateScope();
    var telegramService = scope.ServiceProvider.GetService<ITelegramNotificationService>();
    await telegramService?.SendGlobalNotificationAsync("🚀 BackPilot API is starting up...");
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogError(ex, "Failed to send startup notification");
}

// ----------------- Apply Migrations & Seeding ----------------
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var db = services.GetRequiredService<AppDbContext>();
        var logger = services.GetRequiredService<ILogger<Program>>();
        var userService = services.GetRequiredService<IUserService>();
        var permissionService = services.GetRequiredService<IPermissionService>();
        var roleService = services.GetRequiredService<IRoleService>();
        var telegramService = services.GetService<ITelegramNotificationService>();

        logger.LogInformation("Starting database migration and seeding...");

        db.Database.Migrate();
        await DbSeeder.SeedAsync(db, userService, permissionService, roleService, logger);

        logger.LogInformation("Database migration and seeding completed.");

        await telegramService?.SendGlobalNotificationAsync("Database migration and seeding completed successfully!");
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        var telegramService = services.GetService<ITelegramNotificationService>();

        logger.LogError(ex, "Database migration and seeding failed.");

        if (telegramService != null)
        {
            var errorDetails = new ErrorDetails
            {
                Timestamp = DateTime.UtcNow,
                StatusCode = 500,
                Path = "Application Startup",
                Method = "MIGRATION",
                ExceptionType = ex.GetType().Name,
                Message = ex.Message,
                StackTrace = ex.StackTrace,
                InnerException = ex.InnerException?.Message,
                IpAddress = "System"
            };

            await telegramService.SendGlobalErrorNotificationAsync(errorDetails);
        }
    }
}

// ----------------- Middleware Configuration ----------------
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// Assign global HttpContextAccessor
if (app.Services.GetService<IHttpContextAccessor>() != null)
    HttpContextHelper.Accessor = app.Services.GetRequiredService<IHttpContextAccessor>();

// ----------------- HTTP Pipeline ----------------
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.UseCors(options => options.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());

// 🧩 Custom middlewares - ORDER IS IMPORTANT!
app.UseMiddleware<GlobalExceptionMiddleware>(); // First - catches all errors (GLOBAL ADMIN ONLY)
app.UseMiddleware<DatabaseLoggingMiddleware>();
app.UseMiddleware<TokenValidationMiddleware>();

app.UseCors("AllowAll");

// ----------------- Controllers ----------------
app.MapControllers();

// ----------------- Startup Complete Notification (GLOBAL ADMIN ONLY) ----------------
try
{
    using var scope = app.Services.CreateScope();
    var telegramService = scope.ServiceProvider.GetService<ITelegramNotificationService>();
    var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    
    var environment = app.Environment.EnvironmentName;
    var urls = configuration["urls"] ?? "Not specified";
    
    // Send GLOBAL notification to admin only
    await telegramService?.SendGlobalNotificationAsync(
        $"🎉 <b>BackPilot API Started Successfully!</b>\n\n" +
        $"🌍 <b>Environment:</b> {environment}\n" +
        $"🔗 <b>URLs:</b> {urls}\n" +
        $"⚡ <b>Status:</b> Ready to handle requests"
    );
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogError(ex, "Failed to send startup complete notification");
}

// ----------------- Graceful Shutdown Handler (GLOBAL ADMIN ONLY) ----------------
var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
lifetime.ApplicationStopping.Register(async () =>
{
    try
    {
        using var scope = app.Services.CreateScope();
        var telegramService = scope.ServiceProvider.GetService<ITelegramNotificationService>();
        
        // Send GLOBAL notification to admin only
        await telegramService?.SendGlobalNotificationAsync("🛑 BackPilot API is shutting down gracefully...");
    }
    catch (Exception ex)
    {
        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Failed to send shutdown notification");
    }
});

app.Run();