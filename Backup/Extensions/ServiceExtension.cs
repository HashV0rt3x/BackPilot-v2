using System.Text;
using Backup.Database.IRepositorys;
using Backup.Database.Repositorys;
using Backup.Service.Helpers;
using Backup.Service.IServices;
using Backup.Service.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

public static class ServiceExtension
{
    public static void AddServices(this IServiceCollection collection)
    {
        // Generic repository
        collection.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));

        // Background services
        collection.AddHostedService<CronJobService>();
        collection.AddSingleton<BackgroundErrorNotificationService>();
        collection.AddHostedService(provider => provider.GetService<BackgroundErrorNotificationService>());

        // Service with interfaces
        collection.AddScoped<IBotService, BotService>();
        collection.AddScoped<IDatabaseService, DatabaseService>();
        collection.AddScoped<ILogService, LogService>();
        collection.AddScoped<IRoleService, RoleService>();
        collection.AddScoped<IUserService, UserService>();
        collection.AddScoped<IPermissionService, PermissionService>();
        collection.AddScoped<ITokenService, TokenService>();
        collection.AddScoped<IAuthService, AuthService>();
        
        // Add Telegram notification service
        collection.AddScoped<ITelegramNotificationService, TelegramNotificationService>();

        // Direct concrete services
        collection.AddScoped<BackupJobService>();
        collection.AddScoped<S3Service>();
        collection.AddScoped<DatabaseBackupService>();
        collection.AddScoped<BackupTriggerService>();
    }
    
    public static void AddJwtService(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuthentication(x =>
        {
            x.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            x.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        }).AddJwtBearer(o =>
        {
            var Key = Encoding.UTF8.GetBytes(configuration["JWT:Key"]);
            o.SaveToken = true;
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = configuration["JWT:Issuer"],
                ValidAudience = configuration["JWT:Audience"],
                IssuerSigningKey = new SymmetricSecurityKey(Key)
            };
        });

        services.AddControllers();
    }

    public static void AddSwaggerService(this IServiceCollection services)
    {
        services.AddSwaggerGen(p =>
        {
            p.ResolveConflictingActions(ad => ad.First());
            p.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme()
            {
                Name = "Authorization",
                Type = SecuritySchemeType.ApiKey,
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
            });

            p.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme()
                    {
                        Reference = new OpenApiReference()
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "Bearer"
                        }
                    },
                    new string[] { }
                }
            });
        });
    }
}