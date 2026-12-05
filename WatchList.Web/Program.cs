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
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Listen(address, port);
});
builder.Configuration["AllowedHosts"] = address.ToString();

var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
var databasePath = builder.Configuration["DatabasePath"]
                   ?? Path.Combine(localData, "User Name", "com.companyname.watchlists", "Data", "watchlist.db");
SQLitePCL.Batteries_V2.Init();
builder.Services.AddSingleton(new WatchListReader(Path.GetFullPath(databasePath)));
builder.Services.AddRazorPages();

var app = builder.Build();
app.Use(async (context, next) =>
{
    context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.CacheControl = "no-store";
    if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
    {
        context.Response.Headers.Allow = "GET, HEAD";
        context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
        return;
    }

    await next(context);
});
app.UseStaticFiles();
app.MapRazorPages();
app.Run();
