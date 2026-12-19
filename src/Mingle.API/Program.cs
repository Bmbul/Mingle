using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Anthropic;
using Mingle.API;
using Mingle.API.Admin;
using Mingle.API.Controllers;
using Mingle.API.Ai;
using Mingle.API.Email;
using Mingle.API.Hubs;
using Mingle.API.Rooms;
using Mingle.Contracts;
using Mingle.DAL;
using Mingle.DAL.Entities;
using Mingle.Engine;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMingleDal(builder.Configuration.GetConnectionString("Mingle")
    ?? throw new InvalidOperationException("Missing connection string 'Mingle'."));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<RoomRegistry>();
builder.Services.AddSingleton<Mingle.API.Controllers.IAppleTokens, Mingle.API.Controllers.AppleTokens>();
builder.Services.AddSingleton<GameConfigStore>();
builder.Services.AddSingleton<Mingle.API.StarterDeckFiles>();
builder.Services.AddScoped<Mingle.API.XpAwards>();
builder.Services.AddScoped<Mingle.API.PlayerProgress>();
builder.Services.AddScoped<Mingle.API.IBadgePayer>(s => s.GetRequiredService<Mingle.API.PlayerProgress>());
builder.Services.AddControllers();
builder.Services.AddRateLimiter(o =>
{
    DecksController.AddWriteLimit(o);
    AdminController.AddLimit(o);
    AccountController.AddLimit(o);
    FriendsController.AddLimit(o);
});

// Accounts (.NET Identity): email, username and password; signed in with a cookie for months on that phone.
// The cookie keys live in the database, so a deploy or a restart does not sign everyone out.
builder.Services.AddDataProtection().PersistKeysToDbContext<MingleDbContext>().SetApplicationName("Mingle");
// The website signs in with the cookie; the phone apps with a token (POST api/account/token), sent as
// "Authorization: Bearer …", or for the game hub's live connection as ?access_token=….
const string CookieOrToken = "CookieOrToken";
var authentication = builder.Services.AddAuthentication(CookieOrToken);
authentication.AddPolicyScheme(CookieOrToken, null, o => o.ForwardDefaultSelector = c =>
    c.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.Ordinal)
    || (c.Request.Path.StartsWithSegments(HubRoutes.Game) && c.Request.Query.ContainsKey("access_token"))
        ? IdentityConstants.BearerScheme : IdentityConstants.ApplicationScheme);
authentication.AddIdentityCookies();
authentication.AddBearerToken(IdentityConstants.BearerScheme, o =>
{
    o.RefreshTokenExpiration = TimeSpan.FromDays(180); // like the cookie; the access token lasts an hour
    o.Events.OnMessageReceived = c =>
    {
        // Web sockets cannot send a header, so the hub takes the token from the address.
        if (c.Request.Path.StartsWithSegments(HubRoutes.Game) && c.Request.Query["access_token"].ToString() is { Length: > 0 } token)
            c.Token = token;
        return Task.CompletedTask;
    };
});
// "Continue with Google". Without the keys the button does not show.
if (builder.Configuration["Google:ClientId"] is { Length: > 0 } googleId && builder.Configuration["Google:ClientSecret"] is { Length: > 0 } googleSecret)
{
    authentication.AddGoogle(o =>
    {
        (o.ClientId, o.ClientSecret) = (googleId, googleSecret);
        o.SignInScheme = IdentityConstants.ExternalScheme;
        o.CorrelationCookie.SameSite = SameSiteMode.Lax; // the default (None) needs HTTPS, which local runs do not have
        o.Events.OnRemoteFailure = c =>
        {
            // They said no on Google's page, or the answer came too late.
            c.Response.Redirect(AccountController.AfterGoogle("failed", c.Properties?.Items.TryGetValue("next", out var next) == true ? next : null));
            c.HandleResponse();
            return Task.CompletedTask;
        };
    });
}
builder.Services.AddAuthorization();
builder.Services.AddIdentityCore<Account>(o =>
    {
        o.Password.RequiredLength = AccountController.MinPassword;
        o.Password.RequireDigit = o.Password.RequireLowercase = o.Password.RequireUppercase = o.Password.RequireNonAlphanumeric = false;
        o.Password.RequiredUniqueChars = 1;
        o.User.RequireUniqueEmail = true;
        o.User.AllowedUserNameCharacters = ""; // AccountController checks names itself (Armenian and Russian letters too)
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<MingleDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "mingle.auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // HTTPS on the site; plain HTTP only for local runs
    o.ExpireTimeSpan = TimeSpan.FromDays(180);
    o.SlidingExpiration = true;
    // An API answers with a status code, not a redirect to a sign-in page.
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
});
// "Forgot your password?" by email. Without the email service the button does not show.
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(ResetMail.LinkHours));
if (builder.Configuration.GetSection(EmailOptions.Section).Get<EmailOptions>() is { Host.Length: > 0, Password.Length: > 0 } email)
    builder.Services.AddSingleton<IMailer>(new SmtpMailer(email));
else if (builder.Configuration.GetValue("Email:ToConsole", false))
    builder.Services.AddSingleton<IMailer, ConsoleMailer>();

// "Sign out on all phones" changes the account's stamp; other phones notice within a minute.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

// AI card writing for the "Our topics" game. Without a key, games use library cards instead.
builder.Services.Configure<AiOptions>(builder.Configuration.GetSection(AiOptions.Section));
builder.Services.AddSingleton<DailyLimit>();
var aiKey = builder.Configuration[$"{AiOptions.Section}:ApiKey"] ?? builder.Configuration["ANTHROPIC_API_KEY"];
if (!string.IsNullOrWhiteSpace(aiKey))
{
    builder.Services.AddSingleton(new AnthropicClient { ApiKey = aiKey });
    builder.Services.AddSingleton<ICardWriter, ClaudeCardWriter>();
    builder.Services.AddSingleton<IStoryWriter, ClaudeStoryWriter>();
    builder.Services.AddSingleton<IDeckReviewer, ClaudeDeckReviewer>();
}
else
{
    builder.Services.AddSingleton<ICardWriter, NoCardWriter>();
    builder.Services.AddSingleton<IStoryWriter, NoStoryWriter>();
    builder.Services.AddSingleton<IDeckReviewer, NoDeckReviewer>();
}
builder.Services.AddHostedService<RoomCleanupService>();
builder.Services.AddScoped<RoomBroadcaster>();
builder.Services.AddHostedService<BotService>();
// Behind Azure Container Apps the app sees plain HTTP; the proxy's headers say the visitor used HTTPS.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});
builder.Services.AddSignalR()
    .AddJsonProtocol(o => ContractsJsonContext.Register(o.PayloadSerializerOptions));

var app = builder.Build();

app.UseForwardedHeaders();
app.UseAuthentication();
app.UseRateLimiter(); // after sign-in: friend requests are counted per account
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}

// Bring the schema and the built-in content (topics, stories, starter decks: content migrations) up to date.
if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<MingleDbContext>().Database.MigrateAsync();
    // Content migrations may have changed the decks, prizes or shop items; a shared cache (Redis) would still hold the old ones.
    await app.Services.GetRequiredService<Microsoft.Extensions.Caching.Hybrid.HybridCache>().RemoveAsync([StarterDeckSet.Key, PrizeStore.PairsKey, CoinStore.ItemsKey]);
    await app.Services.GetRequiredService<GameConfigStore>().LoadAsync();
    // Whoever wakes the server needs the decks a moment later: get them ready while the app itself is still downloading.
    app.Lifetime.ApplicationStarted.Register(() => _ = Task.Run(async () =>
    {
        try
        {
            using var warm = app.Services.CreateScope();
            await warm.ServiceProvider.GetRequiredService<IDeckSource>().GetDecksAsync([]);
        }
        catch (Exception ex) { app.Logger.LogWarning(ex, "Could not get the decks ready; the first visitor's request will."); }
    }));
}

// Serves the Blazor WebAssembly client (framework files included) with fingerprinting and compression.
app.MapStaticAssets();

app.MapControllers();

app.MapHub<GameHub>(HubRoutes.Game);

app.MapGet("/health", () => Results.Ok("ok"));

// The admin's game settings the client needs (setup choices); nothing secret in them.
app.MapGet("/api/config", (GameConfigStore config) => Results.Ok(config.Current));

// The lobby's picture to scan: the same link "Share" sends. It says nothing about whether the room exists.
app.MapGet("/api/rooms/{code}/qr", (string code, HttpRequest request) => RoomCodes.LooksRight(code)
    ? Results.Text(QrCodes.Svg($"{request.Scheme}://{request.Host}/join/{code}"), "image/svg+xml")
    : Results.NotFound());

app.MapFallbackToFile("index.html");

app.Run();

// Lets the integration tests start the app with WebApplicationFactory<Program>.
public partial class Program;
