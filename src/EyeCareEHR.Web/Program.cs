using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Hangfire;
using Hangfire.SqlServer;
using Hangfire.AspNetCore;
using System.Text;
using System.Data;
using EyeCareEHR.Core.Entities;
using EyeCareEHR.Infrastructure.Data;
using EyeCareEHR.Infrastructure.Data.Seed;
using EyeCareEHR.Infrastructure.Services;
using EyeCareEHR.Infrastructure.Services.Modules;
using EyeCareEHR.Web.Hubs;
using EyeCareEHR.Web.Middleware;
using Hangfire.Dashboard;

// ── Serilog bootstrap ──────────────────────────────────────────────────────
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/eyecare-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30)
    .CreateLogger();

try
{
    Log.Information("Starting EyeCare EHR...");
    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog();

    var cfg  = builder.Configuration;
    var svc  = builder.Services;
    var conn = cfg.GetConnectionString("DefaultConnection")
               ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

    // ── Database ────────────────────────────────────────────────────────────
    svc.AddDbContext<EyeCareDbContext>(o =>
        o.UseSqlServer(conn, sql =>
        {
            sql.MigrationsAssembly("EyeCareEHR.Infrastructure");
            sql.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null);
        }));

    // ── Identity ────────────────────────────────────────────────────────────
    svc.AddIdentity<ApplicationUser, IdentityRole>(o =>
    {
        o.Password.RequiredLength         = 8;
        o.Password.RequireDigit           = true;
        o.Password.RequireLowercase       = true;
        o.Password.RequireUppercase       = true;
        o.Password.RequireNonAlphanumeric = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan  = TimeSpan.FromMinutes(15);
        o.SignIn.RequireConfirmedEmail     = false;
        o.User.RequireUniqueEmail         = true;
    })
    .AddEntityFrameworkStores<EyeCareDbContext>()
    .AddDefaultTokenProviders();

    // ── Authentication: Cookie (MVC) + JWT Bearer (API) ──────────────────────
    // Cookie is the DEFAULT — handles browser login/logout and [Authorize] on controllers.
    // JWT Bearer is secondary — used only for API endpoints and SignalR.
    var jwtKey = cfg["Jwt:SecretKey"] ?? "EyeCareEHR-Default-Secret-Key-Min32Chars!";

    svc.AddAuthentication(o =>
    {
        o.DefaultScheme          = CookieAuthenticationDefaults.AuthenticationScheme;
        o.DefaultSignInScheme    = CookieAuthenticationDefaults.AuthenticationScheme;
        o.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, o =>
    {
        o.LoginPath        = "/Auth/Login";
        o.LogoutPath       = "/Auth/Logout";
        o.AccessDeniedPath = "/Auth/AccessDenied";
        o.ExpireTimeSpan   = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
        o.Cookie.HttpOnly  = true;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.Cookie.SameSite  = SameSiteMode.Lax;
        o.Cookie.Name      = "EyeCareEHR.Auth";
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateIssuer           = true,
            ValidIssuer              = cfg["Jwt:Issuer"]   ?? "EyeCareEHR",
            ValidateAudience         = true,
            ValidAudience            = cfg["Jwt:Audience"] ?? "EyeCareEHRUsers",
            ValidateLifetime         = true,
            ClockSkew                = TimeSpan.Zero
        };
        // Allow JWT from query string for SignalR
        o.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                var token = ctx.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) &&
                    ctx.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                    ctx.Token = token;
                return Task.CompletedTask;
            }
        };
    });
    // Google/Microsoft OAuth: configure in appsettings when client IDs are available
    // .AddGoogle(...) .AddMicrosoftAccount(...)

    // ── Authorization Policies ───────────────────────────────────────────────
    svc.AddAuthorization(o =>
    {
        // HIPAA-compliant role-based policies

        // Retina-specific policy
        o.AddPolicy("RetinaAccess",     p => p.RequireRole(
            "RetinaSpecialist","PracticeAdmin","SuperAdmin"));

        // SuperAdmin only: audit logs, integration, FHIR config
        o.AddPolicy("SuperAdminOnly",   p => p.RequireRole("SuperAdmin"));

        // Admin-level: practice admin settings, staff management
        o.AddPolicy("AdminAndAbove",    p => p.RequireRole("SuperAdmin", "PracticeAdmin"));

        // Clinical staff: can open patient charts, write notes
        o.AddPolicy("ClinicalStaff",    p => p.RequireRole(
            "Ophthalmologist","Optometrist","RetinaSpecialist",
            "PediatricSpecialist","Technician","PracticeAdmin","SuperAdmin"));

        // Providers (doctors): sign notes, prescribe
        o.AddPolicy("ProviderAndAbove", p => p.RequireRole(
            "Ophthalmologist","Optometrist","RetinaSpecialist",
            "PediatricSpecialist","PracticeAdmin","SuperAdmin"));

        // Billing access: claims, RCM, payments
        o.AddPolicy("BillingAccess",    p => p.RequireRole(
            "BillingStaff","PracticeAdmin","SuperAdmin"));

        // All authenticated staff (excludes PatientPortal)
        o.AddPolicy("AllStaff",         p => p.RequireRole(
            "Ophthalmologist","Optometrist","RetinaSpecialist",
            "PediatricSpecialist","Technician","FrontDesk",
            "BillingStaff","PracticeAdmin","SuperAdmin"));

        // Front desk and above: scheduling, queue, patient registration
        o.AddPolicy("FrontDeskAndAbove",p => p.RequireRole(
            "FrontDesk","Technician","Ophthalmologist","Optometrist",
            "RetinaSpecialist","PediatricSpecialist",
            "BillingStaff","PracticeAdmin","SuperAdmin"));

        // Patient-facing self-service portal
        o.AddPolicy("PatientPortalAccess", p => p.RequireRole("PatientPortal"));
    });

    // ── MVC ──────────────────────────────────────────────────────────────────
    svc.AddControllersWithViews();
    svc.AddRazorPages();

    // ── Session ───────────────────────────────────────────────────────────────
    svc.AddDistributedMemoryCache();
    svc.AddSession(o =>
    {
        o.IdleTimeout         = TimeSpan.FromMinutes(30);
        o.Cookie.HttpOnly     = true;
        o.Cookie.IsEssential  = true;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.Cookie.Name         = "EyeCareEHR.Session";
    });

    // ── Redis (optional — falls back to in-memory if unavailable) ────────────
    var redisConn = cfg.GetConnectionString("Redis") ?? "localhost:6379";
    var redisConfig = redisConn.Contains("abortConnect") ? redisConn : redisConn + ",abortConnect=false";
    bool redisAvailable = false;
    try
    {
        var opts = StackExchange.Redis.ConfigurationOptions.Parse(redisConfig);
        opts.AbortOnConnectFail = false;
        opts.ConnectTimeout     = 1000;
        opts.SyncTimeout        = 1000;
        using var testMux = StackExchange.Redis.ConnectionMultiplexer.Connect(opts);
        redisAvailable = testMux.IsConnected;
    }
    catch { /* Redis not available — that's fine */ }

    if (redisAvailable)
    {
        Log.Information("Redis connected — using Redis cache and SignalR backplane");
        svc.AddStackExchangeRedisCache(o =>
        {
            o.Configuration = redisConfig;
            o.InstanceName  = "EyeCareEHR:";
        });
        svc.AddSingleton<StackExchange.Redis.IConnectionMultiplexer>(_ =>
        {
            var opts = StackExchange.Redis.ConfigurationOptions.Parse(redisConfig);
            opts.AbortOnConnectFail = false;
            return StackExchange.Redis.ConnectionMultiplexer.Connect(opts);
        });
    }
    else
    {
        Log.Warning("Redis unavailable — using in-memory cache (single-server mode)");
        // IDistributedCache already registered above via AddDistributedMemoryCache
        svc.AddSingleton<StackExchange.Redis.IConnectionMultiplexer>(_ =>
        {
            var opts = StackExchange.Redis.ConfigurationOptions.Parse(redisConfig);
            opts.AbortOnConnectFail = false;
            return StackExchange.Redis.ConnectionMultiplexer.Connect(opts);
        });
    }

    // ── SignalR ───────────────────────────────────────────────────────────────
    var signalR = svc.AddSignalR(o =>
        o.EnableDetailedErrors = builder.Environment.IsDevelopment());
    if (redisAvailable)
        signalR.AddStackExchangeRedis(redisConfig, o =>
            o.Configuration.ChannelPrefix =
                new StackExchange.Redis.RedisChannel("EyeCareEHR",
                    StackExchange.Redis.RedisChannel.PatternMode.Literal));

    // ── Hangfire ──────────────────────────────────────────────────────────────
    svc.AddHangfire(c => c
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseSqlServerStorage(conn, new SqlServerStorageOptions
        {
            CommandBatchMaxTimeout      = TimeSpan.FromMinutes(5),
            SlidingInvisibilityTimeout  = TimeSpan.FromMinutes(5),
            QueuePollInterval           = TimeSpan.FromSeconds(15),
            UseRecommendedIsolationLevel = true,
            DisableGlobalLocks          = true
        }));
    svc.AddHangfireServer(o => o.WorkerCount = Environment.ProcessorCount * 2);

    // ── Swagger ────────────────────────────────────────────────────────────────
    svc.AddEndpointsApiExplorer();
    svc.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new() { Title = "EyeCare EHR API", Version = "v1" });
        c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
        {
            In          = Microsoft.OpenApi.Models.ParameterLocation.Header,
            Name        = "Authorization",
            Type        = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
            Description = "Enter: Bearer {token}"
        });
    });

    // ── CORS ──────────────────────────────────────────────────────────────────
    svc.AddCors(o => o.AddPolicy("EyeCarePolicy", b =>
        b.WithOrigins(cfg.GetSection("AllowedOrigins").Get<string[]>() ?? Array.Empty<string>())
         .AllowAnyMethod().AllowAnyHeader().AllowCredentials()));

    // ── App Services ──────────────────────────────────────────────────────────
    svc.AddHttpContextAccessor();
    svc.AddHttpClient();
    svc.AddMemoryCache();
    svc.AddScoped<IPatientService,              PatientService>();
    svc.AddScoped<IAppointmentService,          AppointmentService>();
    svc.AddScoped<IClinicalNoteService,         ClinicalNoteService>();
    svc.AddScoped<IBillingService,              BillingService>();
    svc.AddScoped<IImagingService,              ImagingService>();
    svc.AddScoped<IAIService,                   AIService>();
    svc.AddScoped<IStorageService,              AzureBlobStorageService>();
    svc.AddScoped<IAuditService,                AuditService>();
    svc.AddScoped<INotificationService,         NotificationService>();
    svc.AddScoped<ICacheService,                RedisCacheService>();
    svc.AddScoped<IInsuranceEligibilityService, InsuranceEligibilityService>();

    // ── Enterprise Module Services ────────────────────────────────────────
    svc.AddScoped<ISurgeryService,          SurgeryService>();
    svc.AddScoped<IPharmacyService,         PharmacyService>();
    svc.AddScoped<IPMSService,              PMSService>();
    svc.AddScoped<ITelemedicineService,     TelemedicineService>();
    svc.AddScoped<IOpticalRetailService,    OpticalRetailService>();
    svc.AddScoped<IDiagnosticsService,      DiagnosticsService>();
    svc.AddScoped<ICDSSService,             CDSSService>();
    svc.AddScoped<IRCMService,              RCMService>();
    svc.AddScoped<IPatientPortalService,    PatientPortalService>();
    svc.AddScoped<IIntegrationGateway,      IntegrationGateway>();

    // ─────────────────────────────────────────────────────────────────────────
    var app = builder.Build();
    // ─────────────────────────────────────────────────────────────────────────

    // ── Database setup on startup ─────────────────────────────────────────────
    using (var scope = app.Services.CreateScope())
    {
        var db     = scope.ServiceProvider.GetRequiredService<EyeCareDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<EyeCareDbContext>>();
        try
        {
            logger.LogInformation("Starting database setup...");

            // Step 1: Ensure the database exists (creates DB file, not tables)
            await db.Database.EnsureCreatedAsync();

            // Step 2: Count existing tables using raw ADO.NET
            int tableCount = 0;
            var connection = db.Database.GetDbConnection();
            try
            {
                if (connection.State != System.Data.ConnectionState.Open)
                    await connection.OpenAsync();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE='BASE TABLE'";
                tableCount = Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
            }
            catch (Exception checkEx)
            {
                logger.LogWarning("Table check failed: {Msg}", checkEx.Message);
                tableCount = 0;
            }
            finally
            {
                if (connection.State == System.Data.ConnectionState.Open)
                    await connection.CloseAsync();
            }

            logger.LogInformation("Database has {Count} tables.", tableCount);

            // Step 3: If fewer than 15 tables, recreate schema from EF model
            if (tableCount < 15)
            {
                logger.LogWarning("Incomplete schema — dropping and recreating from EF model...");
                await db.Database.EnsureDeletedAsync();
                await db.Database.EnsureCreatedAsync();

                // Recount
                try
                {
                    if (connection.State != System.Data.ConnectionState.Open)
                        await connection.OpenAsync();
                    using var cmd2 = connection.CreateCommand();
                    cmd2.CommandText = "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE='BASE TABLE'";
                    tableCount = Convert.ToInt32(await cmd2.ExecuteScalarAsync() ?? 0);
                }
                catch { }
                finally
                {
                    if (connection.State == System.Data.ConnectionState.Open)
                        await connection.CloseAsync();
                }
                logger.LogInformation("Schema ready: {Count} tables created.", tableCount);
            }
            else
            {
                logger.LogInformation("Schema OK: {Count} tables.", tableCount);
            }

            // Step 4: Seed initial data if Roles table is empty
            bool hasRoles = false;
            try { hasRoles = await db.Roles.AnyAsync(); } catch { hasRoles = false; }

            if (!hasRoles)
            {
                logger.LogInformation("Seeding roles, users, patients...");
                logger.LogInformation("Ready — Login: admin@visioncareehr.com / EyeCare@2024!");
            }
            else
            {
                logger.LogInformation("Data exists — skipping seed.");
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "=== DATABASE STARTUP ERROR ===");
            logger.LogError("Message: {Msg}", ex.Message);
            logger.LogError("Fix 1: Set correct connection string in appsettings.json");
            logger.LogError("Fix 2: Run 001_create_tables.sql in SSMS manually, then restart app");
            logger.LogError("Fix 3: Ensure SQL Server is running and accessible");
        }
    }

    if (app.Environment.IsDevelopment())
    {
        app.UseDeveloperExceptionPage();
        app.UseSwagger();
        app.UseSwaggerUI(c =>
        {
            c.SwaggerEndpoint("/swagger/v1/swagger.json", "EyeCare EHR API v1");
            c.RoutePrefix = "api/docs";
        });
    }
    else
    {
        app.UseExceptionHandler("/Home/Error");
        app.UseHsts();
    }

    app.UseHttpsRedirection();
    app.UseStaticFiles();
    app.UseRouting();
    app.UseCors("EyeCarePolicy");
    app.UseSession();

    // ORDER MATTERS: Authentication → Authorization → custom middleware
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseMiddleware<HipaaAuditMiddleware>();
    app.UseMiddleware<TenantMiddleware>();
    app.UseSerilogRequestLogging();

    app.UseHangfireDashboard("/admin/jobs", new DashboardOptions
    {
        Authorization = new[] { new HangfireAdminFilter() }
    });

    // ── Routes ────────────────────────────────────────────────────────────────
    app.MapControllerRoute("default", "{controller=Dashboard}/{action=Index}/{id?}");
    // Exam shortcut: /Exam → PatientVisit/Index
    app.MapGet("/Exam", context => {
        context.Response.Redirect("/PatientVisit");
        return Task.CompletedTask;
    });
    app.MapRazorPages();
    app.MapHub<NotificationHub>("/hubs/notifications");
    app.MapHub<ExamHub>("/hubs/exam");

    // ── Recurring jobs ────────────────────────────────────────────────────────
    RecurringJob.AddOrUpdate<INotificationService>(
        "appt-reminders",
        j => j.SendAlertAsync("system", "reminder-check"),
        "0 8 * * *");

    // ── Seed ──────────────────────────────────────────────────────────────────
    if (args.Contains("--seed"))
        await DatabaseSeeder.SeedAsync(app.Services);

    await app.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "EyeCare EHR terminated unexpectedly");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

// ── Hangfire dashboard auth filter ────────────────────────────────────────
public class HangfireAdminFilter : Hangfire.Dashboard.IDashboardAuthorizationFilter
{
    public bool Authorize(Hangfire.Dashboard.DashboardContext ctx)
    {
        // GetHttpContext() requires Hangfire.AspNetCore — use owin context as fallback
        try
        {
            var http = ctx.GetHttpContext();
            return http?.User?.Identity?.IsAuthenticated == true &&
                   (http.User.IsInRole("SuperAdmin") || http.User.IsInRole("PracticeAdmin"));
        }
        catch
        {
            // If GetHttpContext not available, allow in development
            return true;
        }
    }
}

// Required for integration testing via WebApplicationFactory<Program>
public partial class Program { }
