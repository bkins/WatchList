using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using WatchList.Web;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args            = args
  , ContentRootPath = AppContext.BaseDirectory
});

var addressText = builder.Configuration["ListenAddress"] ?? "127.0.0.1";
if (!IPAddress.TryParse(addressText, out var address)
    || address.AddressFamily != AddressFamily.InterNetwork
    || address.Equals(IPAddress.Any))
{
    throw new ArgumentException("ListenAddress must be a specific IPv4 address.");
}

var port = builder.Configuration.GetValue("Port", 48123);
var certificateName = builder.Configuration["FullClientCertificateThumbprint"];
using var certificate = certificateName is null ? null : FullClientAccess.LoadCertificate(certificateName);
var fullClient = certificate is not null;
var discoveryInterface = builder.Configuration.GetValue<uint>("DiscoveryInterface");
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Listen(address, port, endpoint =>
    {
        if (certificate is not null)
            endpoint.UseHttps(certificate);
    });
});
builder.Configuration["AllowedHosts"] = discoveryInterface == 0
    ? address.ToString()
    : $"{address};{LocalDiscovery.HostName}";

var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
var databasePath = builder.Configuration["DatabasePath"]
                   ?? Path.Combine(localData, "User Name", "com.companyname.watchlists", "Data", "watchlist.db");
databasePath = Path.GetFullPath(databasePath);
var pairingPath = Path.Combine(localData, "WatchListWeb", "Firebase.pairing");
#if DEBUG
pairingPath = builder.Configuration["TestPairingPath"] ?? pairingPath;
#endif
var pairingStore = new WebCloudPairingStore(pairingPath);
var accessPath = Path.Combine(localData, "WatchListWeb", "BrowserAccess");
#if DEBUG
accessPath = builder.Configuration["TestBrowserAccessPath"] ?? accessPath;
#endif
if (builder.Configuration.GetValue<bool>("CreateBrowserAccess"))
{
    Console.WriteLine(FullClientAccess.Create(accessPath));
    return;
}
if (builder.Configuration["CloudSetup"] is { } cloudSetup)
{
    try
    {
        switch (cloudSetup)
        {
            case "pair":
                await WebCloudSetup.PairAsync(pairingStore, databasePath);
                break;
            case "remove":
                pairingStore.Remove();
                Console.WriteLine("WatchList Web was unpaired. Restart the web host to show the Windows list.");
                break;
            default:
                throw new ArgumentException("Use --CloudSetup pair or --CloudSetup remove.");
        }
    }
    catch (Exception exception) when (exception is InvalidDataException or InvalidOperationException or ArgumentException)
    {
        Console.Error.WriteLine(exception.Message);
        Environment.ExitCode = 1;
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"WatchList Web setup failed ({exception.GetType().Name}).");
        Environment.ExitCode = 1;
    }
    return;
}

SQLitePCL.Batteries_V2.Init();
builder.Services.AddSingleton(new WatchListReader(databasePath));
builder.Services.AddSingleton(pairingStore);
builder.Services.AddSingleton<WebCloudFeed>();
builder.Services.AddSingleton<ICloudBrowseFeed>(services => services.GetRequiredService<WebCloudFeed>());
builder.Services.AddHostedService(services => services.GetRequiredService<WebCloudFeed>());
builder.Services.AddRazorPages();
if (fullClient)
{
    if (!pairingStore.Exists)
        throw new InvalidOperationException("Pair the host with Firebase before starting the full client.");

    builder.Services.AddSingleton(FullClientAccess.Load(accessPath));
    builder.Services.AddSingleton(_ => new WebSyncConnection(pairingStore));
    builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
    builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
           .AddCookie(options =>
           {
               options.LoginPath = "/SignIn";
               options.Cookie.Name = "__Host-WatchList";
               options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
               options.Cookie.SameSite = SameSiteMode.Strict;
               options.ExpireTimeSpan = TimeSpan.FromHours(8);
               options.SlidingExpiration = false;
           });
    builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser().Build());
    builder.Services.AddAntiforgery(options => options.Cookie.SecurePolicy = CookieSecurePolicy.Always);
}

var app = builder.Build();
app.Use(async (context, next) =>
{
    context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.CacheControl = "no-store";
    if (!fullClient && !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
    {
        context.Response.Headers.Allow = "GET, HEAD";
        context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
        return;
    }

    await next(context);
});
app.UseStaticFiles();
app.UseRouting();
if (fullClient)
{
    app.UseAuthentication();
    app.UseAuthorization();
}
else
{
    app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/SignIn") || context.Request.Path.StartsWithSegments("/EditTitle"))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await next(context);
    });
}
app.MapRazorPages();
await app.StartAsync();
using var discovery = discoveryInterface == 0
    ? null
    : LocalDiscovery.Start(address, checked((ushort)port), fullClient, app.Logger);
await app.WaitForShutdownAsync();
