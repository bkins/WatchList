using System.Net;
using System.Net.Sockets;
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
var editingEnabled = builder.Configuration.GetValue<bool>("EnableEditing");
var discoveryInterface = builder.Configuration.GetValue<uint>("DiscoveryInterface");
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Listen(address, port);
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
builder.Services.AddSingleton(new WebTitleSettings(Path.GetDirectoryName(databasePath)!));
builder.Services.AddSingleton<WebCloudFeed>();
builder.Services.AddSingleton<ICloudBrowseFeed>(services => services.GetRequiredService<WebCloudFeed>());
builder.Services.AddHostedService(services => services.GetRequiredService<WebCloudFeed>());
builder.Services.AddRazorPages();
if (editingEnabled)
{
    if (!pairingStore.Exists)
        throw new InvalidOperationException("Pair the host with Firebase before starting the full client.");

    builder.Services.AddSingleton(_ => new WebSyncConnection(pairingStore));
}

var app = builder.Build();
app.Use(async (context, next) =>
{
    context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'self'; img-src https: http:; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.CacheControl = "no-store";
    if (!editingEnabled && !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
    {
        context.Response.Headers.Allow = "GET, HEAD";
        context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
        return;
    }

    await next(context);
});
app.UseStaticFiles();
app.UseRouting();
if (!editingEnabled)
{
    app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/EditTitle") || context.Request.Path.StartsWithSegments("/DeleteTitles"))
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
    : LocalDiscovery.Start(address, checked((ushort)port), app.Logger);
await app.WaitForShutdownAsync();
