using AutoMapper;
using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Identity;
using Azure.Messaging.ServiceBus;
using Azure.Security.KeyVault.Secrets;
using Hangfire;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Azure;
using Microsoft.FeatureManagement;
using NHA.Helpers.HtmlStringCleaner;
using NHA.Helpers.ImageDataSourceTranslator;
using NHA.Website.Software.DBContext;
using NHA.Website.Software.Entities.Identity;
using NHA.Website.Software.HangfireFilters;
using NHA.Website.Software.Profiles;
using NHA.Website.Software.RequestDurationMiddleware;
using NHA.Website.Software.Services.AccessWarden;
using NHA.Website.Software.Services.Anime;
using NHA.Website.Software.Services.CacheGoblin;
using NHA.Website.Software.Services.CacheLoadingManager;
using NHA.Website.Software.Services.ChatSystem;
using NHA.Website.Software.Services.CookieMonster;
using NHA.Website.Software.Services.FileExtensionValidator;
using NHA.Website.Software.Services.Forums;
using NHA.Website.Software.Services.FriendSystem;
using NHA.Website.Software.Services.Game;
using NHA.Website.Software.Services.Mailgun;
using NHA.Website.Software.Services.notifications;
using NHA.Website.Software.Services.Notifications;
using NHA.Website.Software.Services.ProfilePicture;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NHA.Website.Software.Services.SendGrid.Configuration;
using NHA.Website.Software.Services.SessionHistory;
using NHA.Website.Software.Services.Social;
using NHA.Website.Software.Services.Social.PostBuilderService;
using NHA.Website.Software.Services.Sponsors;
using NHA.Website.Software.Services.TestDataSeeding;
using NHA.Website.Software.Services.Time;
using NHA.Website.Software.SessionTrackingMiddleware;

//Creates instance of WebApplicationBuilder Class
var builder = WebApplication.CreateBuilder(args);
const long maxVideoUploadBytes = 100L * 1024 * 1024;

// gets the connectionString from Configuration.
var connectionString = builder.Configuration["ConnectionStrings:DefaultConnection"];

if (builder.Environment.IsProduction())
{
    var secretClient = new SecretClient(
        new Uri($"https://{builder.Configuration["KeyVaultName"]}.vault.azure.net/"),
        new DefaultAzureCredential());

    builder.Configuration.AddAzureKeyVault(secretClient, new KeyVaultSecretManager());
}

if (builder.Environment.IsProduction())
{
    builder.Configuration.AddAzureAppConfiguration(options =>
    {
        options.Connect(builder.Configuration["ConnectionStrings:AppConfigurationConnection"]).UseFeatureFlags();
    });

    builder.Services.AddApplicationInsightsTelemetry(
        builder.Configuration["ApplicationInsights:ConnectionString"]
    );

}



var mapperConfig = new MapperConfiguration(mc =>
{
    //Automapper configuration.
    mc.AddProfile(new MappingProfile());
});
IMapper mapper = mapperConfig.CreateMapper();

#region ManageBuilderServices

//Application database config
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString!, sql => sql.EnableRetryOnFailure()));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();
builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = builder.Environment.IsProduction();
}).AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = maxVideoUploadBytes;
});

builder.Services.Configure<IISServerOptions>(options =>
{
    options.MaxRequestBodySize = maxVideoUploadBytes;
});

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = maxVideoUploadBytes;
});

builder.Services.AddControllersWithViews();
#region CorsPolicy

//CORS policy setup. Allows calls to Binance api ----------------------------------------------------------------------->

const string myAllowSpecificOrigins = "_myAllowSpecificOrigins";

builder.Services.AddCors(options =>
{
    options.AddPolicy(name: myAllowSpecificOrigins,
        corsPolicyBuilder =>
        {
            corsPolicyBuilder.WithOrigins(
                "https://api.binance.com/",
                "http://localhost:8081"
            )
            .AllowAnyHeader()
            .AllowAnyMethod();
        });
});

//CORS policy setup End ------------------------------------------------------------------------------------------------->

#endregion

builder.Services.AddSingleton(mapper);

//Hangfire service setup.
builder.Services.AddHangfire(options =>
{
    options.UseSqlServerStorage(builder.Configuration.GetConnectionString("DefaultConnection"));
});

//Send Grid service setup
builder.Services.Configure<SendGridEmailSenderOptions>(options =>
{
    // Gets sendgrid secrets from azure key config / azure key vault. 
    options.ApiKey = builder.Configuration["SendGrid:ApiKey"]!;
    options.SenderEmail = builder.Configuration["SendGrid:SenderEmail"]!;
    options.SenderName = "NHA Industry";
});

//Setup for azure dynamic configurations / feature management
builder.Services.AddAzureAppConfiguration();
builder.Services.AddFeatureManagement();

builder.Services.AddTransient<IEmailSender, MailGunSender>();
builder.Services.AddSingleton<IFileExtensionValidator, FileExtensionValidator>();
builder.Services.AddTransient<IWarden, AccessWarden>();
builder.Services.AddTransient<IHtmlStringCleaner, HtmlStringCleaner>();
builder.Services.AddScoped<IProfilePictureFileScrubber, ProfilePictureFileScrubber>();
builder.Services.Configure<ProfilePictureStorageOptions>(builder.Configuration.GetSection("AzureBlobStorage"));
builder.Services.AddScoped<IProfilePictureStorage, AzureBlobProfilePictureStorage>();
builder.Services.Configure<PostVideoStorageOptions>(builder.Configuration.GetSection("AzureBlobStorage"));
builder.Services.AddScoped<IPostVideoStorage, AzureBlobPostVideoStorage>();

//Setup for generic repository system
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
builder.Services.AddScoped<IForumPostRepository, ForumPostRepository>();
builder.Services.AddScoped<IForumCommentRepository, ForumCommentRepository>();
builder.Services.AddScoped<IForumTopicRepository, ForumTopicRepository>();
builder.Services.AddScoped<IForumSectionRepository, ForumSectionRepository>();
builder.Services.AddScoped<IAnimePageRepository, AnimePageRepository>();
builder.Services.AddScoped<IAnimeEpisodeRepository, AnimeEpisodeRepository>();
builder.Services.AddScoped<IPostRepository, PostRepository>();
builder.Services.AddScoped<IUserLikeRepository, UserLikeRepository>();
builder.Services.AddScoped<IFriendRepository, FriendRepository>();
builder.Services.AddScoped<IFriendRequestRepository, FriendRequestRepository>();
builder.Services.AddScoped<IChatMessageRepository, ChatMessageRepository>();
builder.Services.AddScoped<IMyAnimeListRepository, MyAnimeListRepository>();
builder.Services.AddScoped<IMyGameListRepository, MyGameListRepository>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<ITimeBender, TimeBender>();
builder.Services.AddScoped<IPostBuilder, PostBuilder>();
builder.Services.AddScoped<ISessionHistoryRepository, SessionHistoryRepository>();
builder.Services.AddScoped<ISponsorAdRepository, SponsorAdRepository>();
builder.Services.AddScoped<IActiveSessionTracker, ActiveSessionTracker>();
builder.Services.AddHttpClient<IAnimeLeecher, AnimeLeecher>();
builder.Services.AddScoped<IGameLeecher, GameLeecher>();
builder.Services.AddScoped<IAdMaximizerService, AdMaximizerService>();
builder.Services.AddScoped<SidebarRankingsCache>();


//Cookie service
builder.Services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
builder.Services.AddSingleton<ICookieMonster, CookieMonster>();
builder.Services.AddSingleton(typeof(ICacheGoblin<>), typeof(CacheGoblin<>));
builder.Services.AddScoped<IFriendSystem, FriendSystem>();
builder.Services.AddScoped<IImageDataSourceTranslator, ImageDataSourceTranslator>();
builder.Services.AddSingleton<ICacheLoadingManager, CacheLoadingManager>();


builder.Services.AddHangfireServer();
builder.Services.AddMemoryCache();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Instance =
            $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}";

        context.ProblemDetails.Extensions.TryAdd("requestId", context.HttpContext.TraceIdentifier);
        var activity = context.HttpContext.Features.Get<IHttpActivityFeature>()?.Activity;
        context.ProblemDetails.Extensions.TryAdd("traceId", activity?.Id);
    };
});

//Notification Service Bus Setup
builder.Services.AddAzureClients(clients =>
{
    if (builder.Environment.IsDevelopment())
    {
        var serviceBusConnectionString = builder.Configuration.GetConnectionString("ServiceBus");
        if (string.IsNullOrWhiteSpace(serviceBusConnectionString))
        {
            throw new InvalidOperationException("Configure ConnectionStrings:ServiceBus in user secrets for development.");
        }

        clients.AddServiceBusClient(serviceBusConnectionString);
    }
    else
    {
        clients.AddServiceBusClientWithNamespace("nha-notifications.servicebus.windows.net");
    }

    clients.AddClient<ServiceBusSender, ServiceBusClientOptions>(
            (_, _, sp) => sp.GetRequiredService<ServiceBusClient>().CreateSender("notifications"))
        .WithName("notifications");
    clients.AddClient<ServiceBusReceiver, ServiceBusClientOptions>(
            (_, _, sp) => sp.GetRequiredService<ServiceBusClient>().CreateReceiver("notifications"))
        .WithName("notifications");
});
builder.Services.AddSingleton<INotificationPublisher, ServiceBusNotificationPublisher>();
builder.Services.AddScoped<INotificationSubscriber, ServiceBusNotificationSubscriber>();

#endregion

//Creates the Web application object by calling the WebBuilder.Build() method. All services should be added before here.
var app = builder.Build();
await TestDataSeeder.SeedAsync(app.Services);

var logger = app.Services.GetService<ILogger<Program>>();
logger!.LogTrace($"Web App starting environment is production - {app.Environment.IsProduction().ToString()}");
logger!.LogTrace($"Web App starting environment is development - {app.Environment.IsDevelopment().ToString()}");
logger!.LogTrace($"Web App builder starting environment is production - {builder.Environment.IsProduction().ToString()}");
logger!.LogTrace($"Web App builder environment is development - {builder.Environment.IsDevelopment().ToString()}");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

//Setup fp for azure dynamic app configurations / Feature flags

if (app.Environment.IsProduction())
{
    app.UseAzureAppConfiguration();
}

//Custom Middleware to log request duration
app.UseRequestDurationMiddleware();

app.UseHttpsRedirection();

app.UseStaticFiles();

app.UseRouting();

//Enables app cors property with the Binance api policy.
app.UseCors(myAllowSpecificOrigins);

app.UseAuthentication();
app.UseAuthorization();

//Enable Custom Session Tracker Middleware -> used in friend system for last active
app.UseSessionTrackerMiddleware();

//Force DB Migration
using (var scope = app.Services.GetService<IServiceScopeFactory>()!.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await dbContext.Database.MigrateAsync();

    var startupLogger = scope.ServiceProvider
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("Program.Startup");

    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    await EnsureRoleExistsAsync(roleManager, "basic");
    await EnsureRoleExistsAsync(roleManager, "admin");

    var recurringJobManager = scope.ServiceProvider.GetRequiredService<IRecurringJobManager>();
    TryRegisterRecurringJob(startupLogger, () =>
        recurringJobManager.AddOrUpdate<IProfilePictureFileScrubber>("ProfilePictureScrubber", x => x.RemoveOldProfilePicturesFromFolder(), Cron.Hourly),
        "ProfilePictureScrubber");
    TryRegisterRecurringJob(startupLogger, () =>
        recurringJobManager.AddOrUpdate<IAnimeLeecher>("AnimeLeecher", x => x.LoadExternalAnime(), Cron.Yearly),
        "AnimeLeecher");
    TryRegisterRecurringJob(startupLogger, () =>
        recurringJobManager.AddOrUpdate<IGameLeecher>("GameLeecher", x => x.LoadExternalGameInformation(), Cron.Yearly),
        "GameLeecher");
    TryRegisterRecurringJob(startupLogger, () =>
        recurringJobManager.AddOrUpdate<IAdMaximizerService>("FeaturedAnimeSelector", x => x.PickFeaturedAnime(), Cron.Hourly),
        "FeaturedAnimeSelector");
    TryRegisterRecurringJob(startupLogger, () =>
        recurringJobManager.AddOrUpdate<IAdMaximizerService>("FeaturedGameSelector", x => x.PickFeaturedGame(), Cron.Hourly),
        "FeaturedGameSelector");
    TryRegisterRecurringJob(startupLogger, () =>
            recurringJobManager.AddOrUpdate<INotificationSubscriber>("NotificationSubscriber", x => x.ReadAsync(CancellationToken.None), Cron.Minutely()),
        "NotificationSubscriber");
}

//App Hang fire Configuration.
app.UseHangfireDashboard("/hangfire", new DashboardOptions()
{
    //Passes the authorization to app. 
    Authorization = [new MyAuthorizationFilter()]
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapControllers();
app.MapRazorPages();

//Used by post builder to access claims.current
app.Use(async (context, next) =>
{
    Thread.CurrentPrincipal = context.User;
    await next(context);
});

static async Task EnsureRoleExistsAsync(RoleManager<IdentityRole> roleManager, string roleName)
{
    if (await roleManager.RoleExistsAsync(roleName))
    {
        return;
    }

    var createRoleResult = await roleManager.CreateAsync(new IdentityRole(roleName));

    if (!createRoleResult.Succeeded)
    {
        throw new InvalidOperationException($"Failed to create required identity role '{roleName}'.");
    }
}

static void TryRegisterRecurringJob(ILogger logger, Action registerJob, string jobId)
{
    try
    {
        registerJob();
    }
    catch (Hangfire.Storage.DistributedLockTimeoutException ex)
    {
        logger.LogWarning(ex, "Skipping Hangfire recurring job registration for {JobId} because the distributed lock could not be acquired during startup.", jobId);
    }
}

app.Run();
