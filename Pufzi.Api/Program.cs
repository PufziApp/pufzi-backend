using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Pufzi.Api.BackgroundServices;
using Pufzi.Api.Hubs;
using Pufzi.Api.Notifications;
using Pufzi.Api.Middleware;
using Pufzi.Data.Database;
using Pufzi.Infrastructure.Authentication;
using Pufzi.Infrastructure.Configuration;
using Pufzi.Infrastructure.Email;
using Pufzi.Infrastructure.Notifications;
using Pufzi.Infrastructure.PublicHolidays;
using Pufzi.Infrastructure.Security;
using Pufzi.Infrastructure.Storage;
using Pufzi.Services.AnimalBreeds;
using Pufzi.Services.AnimalSpecies;
using Pufzi.Services.Auth;
using Pufzi.Services.Bookings;
using Pufzi.Services.Bookings.Expiration;
using Pufzi.Services.Bookings.Reminders;
using Pufzi.Services.Businesses;
using Pufzi.Services.BusinessReviews;
using Pufzi.Services.Leave;
using Pufzi.Services.Messaging;
using Pufzi.Services.Messaging.Outbox;
using Pufzi.Services.Notifications;
using Pufzi.Services.Pets;
using Pufzi.Services.Salons;
using Pufzi.Services.Schedules;
using Pufzi.Services.ServicePackages;
using Pufzi.Services.Team;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

const string CorsPolicy = "FrontendCorsPolicy";

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<PufziDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services
    .AddHealthChecks()
    .AddNpgSql(
        connectionString,
        name: "postgresql");

builder.Services.AddControllers();

builder.Services.AddSignalR(options =>
{
    options.EnableDetailedErrors = false;

    options.KeepAliveInterval =
        TimeSpan.FromSeconds(15);

    options.ClientTimeoutInterval =
        TimeSpan.FromSeconds(30);

    options.HandshakeTimeout =
        TimeSpan.FromSeconds(15);

    options.MaximumReceiveMessageSize =
        16 * 1024;
});

builder.Services.AddSingleton<
    IUserIdProvider,
    NotificationHubUserIdProvider>();

builder.Services.AddSingleton<
    INotificationPushSender,
    FirebaseNotificationPushSender>();

builder.Services.AddSingleton<
    INotificationRealtimeSender,
    SignalRNotificationSender>();

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition(
        "Bearer",
        new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Introdu access token-ul JWT."
        });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(
                "Bearer",
                document)] = []
        });

    var apiXmlPath =
        Path.Combine(
            AppContext.BaseDirectory,
            "Pufzi.Api.xml");

    options.IncludeXmlComments(apiXmlPath);

    var contractsXmlPath =
        Path.Combine(
            AppContext.BaseDirectory,
            "Pufzi.Contracts.xml");

    options.IncludeXmlComments(contractsXmlPath);
});

var corsOptions = builder.Configuration
    .GetSection(CorsOptions.SectionName)
    .Get<CorsOptions>()
    ?? throw new InvalidOperationException(
        "CORS configuration was not found.");

if (corsOptions.AllowedOrigins.Length == 0)
{
    throw new InvalidOperationException(
        "At least one CORS allowed origin must be configured.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicy, policy =>
    {
        policy
            .WithOrigins(corsOptions.AllowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.Configure<JwtOptions>(
    builder.Configuration.GetSection(
        JwtOptions.SectionName));

builder.Services.Configure<GoogleAuthOptions>(
    builder.Configuration.GetSection(
        GoogleAuthOptions.SectionName));

builder.Services.Configure<FrontendOptions>(
    builder.Configuration.GetSection(
        FrontendOptions.SectionName));

var jwtOptions = builder.Configuration
    .GetSection(JwtOptions.SectionName)
    .Get<JwtOptions>()
    ?? throw new InvalidOperationException(
        "JWT configuration was not found.");

builder.Services.AddScoped<
    IPasswordHasher,
    PasswordHasher>();

builder.Services.AddSingleton<
    ISecureTokenGenerator,
    SecureTokenGenerator>();

builder.Services.AddScoped<
    IJwtService,
    JwtService>();

builder.Services.AddScoped<
    IAuthService,
    AuthService>();

builder.Services.AddScoped<
    IAuthSessionValidator,
    AuthSessionValidator>();

builder.Services.AddScoped<
    IGoogleAuthService,
    GoogleAuthService>();

builder.Services.AddSingleton<
    ISecureTokenService, 
    SecureTokenService>();

builder.Services
    .AddAuthentication(
        JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = jwtOptions.Issuer,

                ValidateAudience = true,
                ValidAudience = jwtOptions.Audience,

                ValidateIssuerSigningKey = true,
                IssuerSigningKey =
                    new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(
                            jwtOptions.SigningKey)),

                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,

                NameClaimType =
                    JwtRegisteredClaimNames.Email,

                RoleClaimType =
                    "platform_role"
            };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken =
                    context.Request.Query["access_token"];

                var path =
                    context.HttpContext.Request.Path;

                if (!string.IsNullOrEmpty(accessToken) &&
                    path.StartsWithSegments(
                        "/hubs/notifications"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            },

            OnTokenValidated = async context =>
            {
                var userIdClaim =
                    context.Principal?
                        .FindFirst("sub")?
                        .Value;

                var sessionIdClaim =
                    context.Principal?
                        .FindFirst("sid")?
                        .Value;

                if (!Guid.TryParse(
                        userIdClaim,
                        out var userId) ||
                    userId == Guid.Empty ||
                    !Guid.TryParse(
                        sessionIdClaim,
                        out var sessionId) ||
                    sessionId == Guid.Empty)
                {
                    context.Fail(
                        "Invalid authentication session.");

                    return;
                }

                var sessionValidator =
                    context.HttpContext.RequestServices
                        .GetRequiredService<
                            IAuthSessionValidator>();

                var isActive =
                    await sessionValidator.IsActiveAsync(
                        userId,
                        sessionId,
                        context.HttpContext.RequestAborted);

                if (!isActive)
                {
                    context.Fail(
                        "Authentication session expired or revoked.");
                }
            }
        };
    });

builder.Services.Configure<BrevoOptions>(
    builder.Configuration.GetSection(
        BrevoOptions.SectionName));

builder.Services.AddHttpClient<
    IEmailService,
    BrevoEmailService>(
        client =>
        {
            client.BaseAddress =
                new Uri("https://api.brevo.com/");
        });

builder.Services.Configure<AzureBlobStorageOptions>(
    builder.Configuration.GetSection(
        AzureBlobStorageOptions.SectionName));

builder.Services.AddSingleton<
    IBlobStorageService,
    AzureBlobStorageService>();

builder.Services.AddScoped<
    IBusinessService,
    BusinessService>();

builder.Services.AddScoped<
    IBusinessAccessService,
    BusinessAccessService>();

builder.Services.AddScoped<
    IBusinessReviewService,
    BusinessReviewService>();

builder.Services.AddScoped<
    IScheduleService,
    ScheduleService>();

builder.Services.AddScoped<
    IServicePackageService,
    ServicePackageService>();

builder.Services.AddScoped<
    IAnimalSpeciesService,
    AnimalSpeciesService>();

builder.Services.AddScoped<
    ITeamInvitationService, 
    TeamInvitationService>();

builder.Services.AddScoped<
    ITeamService,
    TeamService>();

builder.Services.AddScoped<
    ILeaveService,
    LeaveService>();

builder.Services.AddScoped<
    IAnimalBreedService, 
    AnimalBreedService>();

builder.Services.AddScoped<
    IPetService, 
    PetService>();

builder.Services.AddScoped<
    ISalonDiscoveryService,
    SalonDiscoveryService>();

builder.Services.AddScoped<
    ISalonPackageService,
    SalonPackageService>();

builder.Services.AddScoped<
    IAppointmentAvailabilityService,
    AppointmentAvailabilityService>();

builder.Services.AddScoped<
    IBookingService,
    BookingService>();

builder.Services.AddScoped<
    IBookingExpirationService,
    BookingExpirationService>();

builder.Services.AddScoped<
    IBookingReminderService,
    BookingReminderService>();

builder.Services.AddScoped<
    IChatAccessService,
    ChatAccessService>();

builder.Services.AddScoped<
    IChatOutboxWriter,
    ChatOutboxWriter>();

builder.Services.AddScoped<
    IConversationService,
    ConversationService>();

builder.Services.AddScoped<
    IChatCustomerSearchService,
    ChatCustomerSearchService>();

builder.Services.AddScoped<
    IChatMembershipService,
    ChatMembershipService>();

builder.Services.AddScoped<
    ChatMembershipInitializationService>();

builder.Services.Configure<FirebaseOptions>(
    builder.Configuration.GetSection(
        FirebaseOptions.SectionName));

var firebaseOptions = builder.Configuration
    .GetSection(FirebaseOptions.SectionName)
    .Get<FirebaseOptions>()
    ?? throw new InvalidOperationException(
        "Firebase configuration was not found.");

if (firebaseOptions.Enabled)
{
    if (string.IsNullOrWhiteSpace(
            firebaseOptions.ProjectId))
    {
        throw new InvalidOperationException(
            "Firebase ProjectId was not configured.");
    }

    var firebaseApp = FirebaseApp.Create(
        new AppOptions
        {
            Credential =
                GoogleCredential.GetApplicationDefault(),

            ProjectId = firebaseOptions.ProjectId
        });

    builder.Services.AddSingleton(firebaseApp);
}

builder.Services.AddSingleton<
    INotificationLocalizationService,
    NotificationLocalizationService>();

builder.Services.AddScoped<
    INotificationService,
    NotificationService>();

builder.Services.AddScoped<
    INotificationPublisher,
    NotificationPublisher>();

builder.Services.AddScoped<
    INotificationOutboxProcessor,
    NotificationOutboxProcessor>();

builder.Services.AddScoped<
    INotificationDeliveryService,
    NotificationDeliveryService>();

builder.Services.AddScoped<
    INotificationDeliveryProcessor,
    NotificationDeliveryProcessor>();

builder.Services.AddScoped<
    INotificationCleanupService,
    NotificationCleanupService>();

builder.Services.AddHostedService<
    BookingExpirationBackgroundService>();

builder.Services.AddHostedService<
    BookingReminderBackgroundService>();

builder.Services.AddHostedService<
    NotificationOutboxBackgroundService>();

builder.Services.AddHostedService<
    NotificationDeliveryBackgroundService>();

builder.Services.AddHostedService<
    NotificationCleanupBackgroundService>();

builder.Services.AddMemoryCache();

builder.Services.AddHttpClient<IPublicHolidayService, NagerPublicHolidayService>(
    client =>
    {
        client.BaseAddress = new Uri("https://date.nager.at/");
        client.Timeout = TimeSpan.FromSeconds(10);
    });

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;

    options.AddPolicy("auth-login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("auth-strict", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(5),
                QueueLimit = 0
            }));

    options.AddPolicy("auth-general", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey:
                httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Configuration.GetValue<bool>(
        "Messaging:InitializeMemberships"))
{
    app.Logger.LogInformation(
        "Starting Messaging membership initialization.");

    await using var scope =
        app.Services.CreateAsyncScope();

    var initializationService =
        scope.ServiceProvider
            .GetRequiredService<
                ChatMembershipInitializationService>();

    var synchronizedBusinesses =
        await initializationService.InitializeAsync(
            app.Lifetime.ApplicationStopping);

    app.Logger.LogInformation(
        "Messaging membership initialization completed. " +
        "Synchronized businesses: {BusinessCount}.",
        synchronizedBusinesses);
}

if (firebaseOptions.Enabled)
{
    app.Logger.LogInformation(
        "Firebase Admin SDK initialized for project {ProjectId}.",
        firebaseOptions.ProjectId);
}
else
{
    app.Logger.LogInformation(
        "Firebase Cloud Messaging is disabled.");
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseCors(CorsPolicy);

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");

app.MapControllers();

app.MapHub<NotificationHub>(
    "/hubs/notifications",
    options =>
    {
        options.CloseOnAuthenticationExpiration = true;
    })
    .RequireAuthorization();

app.Run();