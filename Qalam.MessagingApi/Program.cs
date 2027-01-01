using Microsoft.EntityFrameworkCore;
using Qalam.MessagingApi.BackgroundServices;
using Qalam.MessagingApi.Configuration;
using Qalam.MessagingApi.Data;
using Qalam.MessagingApi.Services;
using Qalam.MessagingApi.Services.Interfaces;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .CreateLogger();
builder.Services.AddSerilog();

// Prevent crash on background service failure
builder.Services.Configure<HostOptions>(options =>
{
    options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore;
});

// Database — own MessagingDbContext (NOT shared IdentityDbContext)
builder.Services.AddDbContext<MessagingDbContext>(options =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("MessagingDb"));
});

// Configuration
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("EmailSettings"));
builder.Services.Configure<ResendSettings>(builder.Configuration.GetSection("ResendSettings"));
builder.Services.Configure<SmsSettings>(builder.Configuration.GetSection("SmsSettings"));
builder.Services.Configure<PushSettings>(builder.Configuration.GetSection("PushNotificationSettings"));
builder.Services.Configure<RabbitMQSettings>(builder.Configuration.GetSection("RabbitMQSettings"));
builder.Services.Configure<OssSettings>(builder.Configuration.GetSection("OssSettings"));
builder.Services.Configure<WasabiSettings>(builder.Configuration.GetSection("WasabiSettings"));
builder.Services.Configure<StorageSettings>(builder.Configuration.GetSection("StorageSettings"));


// Services
builder.Services.AddSingleton<IConsumerLivenessTracker, ConsumerLivenessTracker>();
builder.Services.AddSingleton<IMessageQueueService, RabbitMQService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddHttpClient<IResendEmailClient, ResendEmailClient>();
builder.Services.AddScoped<ISmsService, SmsService>();
builder.Services.AddScoped<IPushNotificationService, PushNotificationService>();
builder.Services.AddScoped<IMessageTrackingService, MessageTrackingService>();
builder.Services.AddScoped<IEmailSuppressionService, EmailSuppressionService>();
builder.Services.AddScoped<OssStorageService>();
builder.Services.AddScoped<WasabiStorageService>();
builder.Services.AddScoped<IObjectStorageService, StorageProviderRouter>();

// Background consumers
builder.Services.AddHostedService<EmailConsumerService>();
builder.Services.AddHostedService<SmsConsumerService>();
builder.Services.AddHostedService<PushConsumerService>();
builder.Services.AddHostedService<TeacherDocUploadConsumer>();
builder.Services.AddHostedService<ProfilePicUploadConsumer>();
builder.Services.AddHostedService<OpenSessionRequestAttachmentConsumer>();
builder.Services.AddHostedService<TeacherContentFileUploadConsumer>();
builder.Services.AddHostedService<CourseImageUploadConsumer>();
builder.Services.AddHostedService<SessionComplaintAttachmentConsumer>();
// IMAP bounce ingestion retired — bounce/complaint handling is now driven by Resend webhooks
// received on Qalam.Api (/Api/V1/Webhooks/Resend).
builder.Services.AddHostedService<LrsStatementConsumer>();

// LRS HTTP client (consumer loads credentials from DB per-request)
builder.Services.AddHttpClient();

// Controllers + Swagger 
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Qalam Messaging API", Version = "v1" });
});

// CORS
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
    });
});

var app = builder.Build();

// MessagingApi uses messaging.MessageLogs created by Qalam.Infrastructure migrations (shared DB).
using (var scope = app.Services.CreateScope())
{
    try
    {
        var context = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
        if (await context.Database.CanConnectAsync())
        {
            Log.Information(
                "MessagingDb connected (table messaging.MessageLogs — apply Qalam.Infrastructure migrations on the main API if missing)");
        }
    }
    catch (Exception ex)
    {
        Log.Error(ex, "MessagingDb connection failed — check ConnectionStrings:MessagingDb");
    }
}

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Qalam Messaging API v1");
    c.RoutePrefix = "swagger";
});

app.UseCors();
app.MapControllers();

Log.Information("Qalam.MessagingApi starting...");
app.Run();
