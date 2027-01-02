using System.Text;
using Hotel.Api.Auth;
using Hotel.Api.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Hotel.Api.Services;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddDbContext<HotelDbContext>(o =>
    o.UseMySQL(config.GetConnectionString("CSDL")
        ?? throw new InvalidOperationException("Undefined ConnectionStrings:CSDL")));

builder.Services.AddIdentityCore<AppUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 12;
        o.Password.RequireNonAlphanumeric = false;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        o.Stores.MaxLengthForKeys = 128;
    })
    .AddRoles<IdentityRole<long>>()
    .AddEntityFrameworkStores<HotelDbContext>()
    .AddDefaultTokenProviders();

builder.Services.Configure<DataProtectionTokenProviderOptions>(o =>
    o.TokenLifespan = TimeSpan.FromHours(1));

var jwtKey = config["Jwt:Key"] ?? throw new InvalidOperationException("Undefined Jwt:Key");
builder.Services.AddSingleton<TokenService>();
builder.Services.AddScoped<SettingService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<AccountEmailService>();
builder.Services.AddScoped<AdminSeeder>();
builder.Services.AddScoped<AccountRuleService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<PriceService>();
builder.Services.AddScoped<AvailabilityService>();
builder.Services.AddScoped<RoomSearchService>();
builder.Services.AddScoped<StayRuleService>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<VnpayService>();
builder.Services.AddScoped<BookingEmailService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<QrCodeService>();
builder.Services.AddScoped<BookingCancellationService>();
builder.Services.AddScoped<RefundService>();
builder.Services.AddScoped<RefundQueryService>();
builder.Services.AddScoped<DocumentProtector>();
builder.Services.AddScoped<CheckInService>();
builder.Services.AddScoped<CheckOutService>();
builder.Services.AddScoped<DeclarationPage>();
builder.Services.AddScoped<HousekeepingService>();
builder.Services.AddScoped<FrontDeskService>();
builder.Services.AddScoped<WalkInService>();
builder.Services.AddScoped<RoomChangeService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<ReportExcelService>();
builder.Services.AddHttpClient<CloudinaryService>(o => o.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddScoped<RoomTierImageService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<AppUser>>();
            string userId = context.Principal!.FindFirst("sub")!.Value;
            string? stamp = context.Principal.FindFirst("stamp")?.Value;

            AppUser? user = await userManager.FindByIdAsync(userId);
            if (user == null || user.LockReason != null || SessionService.Hash(user.SecurityStamp!) != stamp)
            {
                context.Fail("Session ended");
            }
        },
        OnForbidden = async context =>
            {
                AuditService auditService = context.HttpContext.RequestServices.GetRequiredService<AuditService>();
                await auditService.LogAsync(new AuditLog
                {
                    Category = "Security",
                    Action = "AccessDenied",
                    Result = "Blocked",
                    Reason = context.HttpContext.Request.Method + " " + context.HttpContext.Request.Path
                });
            }
        };
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = config["Jwt:Issuer"],
        ValidAudience = config["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        NameClaimType = "name",
        RoleClaimType = "role",
        ClockSkew = TimeSpan.FromSeconds(30),
    };
});

builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy("Confirmed", policy => policy.RequireAuthenticatedUser().RequireClaim("confirmed", "yes"));

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("email", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions {PermitLimit = 10, Window = TimeSpan.FromMinutes(1)}
    ));
});

var app = builder.Build();

using (IServiceScope scope = app.Services.CreateScope())
{
    AdminSeeder seeder = scope.ServiceProvider.GetRequiredService<AdminSeeder>();
    await seeder.SeedAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();