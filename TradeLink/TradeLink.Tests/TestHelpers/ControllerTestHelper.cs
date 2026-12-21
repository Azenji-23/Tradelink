using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using TradeLink.Models;
using TradeLink.Services;

namespace TradeLink.Tests.TestHelpers;

public sealed class FakeTempDataProvider : ITempDataProvider
{
    private Dictionary<string, object?> _data = new();

    public IDictionary<string, object?> LoadTempData(HttpContext context) =>
        new Dictionary<string, object?>(_data);

    public void SaveTempData(HttpContext context, IDictionary<string, object?> values) =>
        _data = new Dictionary<string, object?>(values);
}

public sealed class FakeAuthenticationService : IAuthenticationService
{
    public List<(string Scheme, ClaimsPrincipal Principal)> SignInCalls { get; } = new();
    public List<string> SignOutCalls { get; } = new();

    public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme) =>
        Task.FromResult(AuthenticateResult.NoResult());

    public Task ChallengeAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) =>
        Task.CompletedTask;

    public Task ForbidAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) =>
        Task.CompletedTask;

    public Task SignInAsync(HttpContext context, string? scheme, ClaimsPrincipal principal, AuthenticationProperties? properties)
    {
        SignInCalls.Add((scheme ?? CookieAuthenticationDefaults.AuthenticationScheme, principal));
        return Task.CompletedTask;
    }

    public Task SignOutAsync(HttpContext context, string? scheme, AuthenticationProperties? properties)
    {
        SignOutCalls.Add(scheme ?? CookieAuthenticationDefaults.AuthenticationScheme);
        return Task.CompletedTask;
    }
}

public sealed class FakeUrlHelper : IUrlHelper
{
    public ActionContext ActionContext { get; set; } = new();

    public string? Action(UrlActionContext actionContext) =>
        $"/{actionContext.Controller}/{actionContext.Action}";

    public string? Content(string? contentPath) => contentPath;

    public bool IsLocalUrl(string? url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return false;
        }

        if (url[0] == '/')
        {
            return url.Length == 1 || (url[1] != '/' && url[1] != '\\');
        }

        return url[0] == '~' && url.Length > 1 && url[1] == '/';
    }

    public string? Link(string? routeName, object? values) => $"/{routeName}";

    public string? RouteUrl(UrlRouteContext routeContext) => $"/{routeContext.RouteName}";
}

public sealed class FakeWebHostEnvironment : IWebHostEnvironment, IDisposable
{
    public string ApplicationName { get; set; } = "TradeLink";
    public string ContentRootPath { get; set; }
    public IFileProvider ContentRootFileProvider { get; set; }
    public string EnvironmentName { get; set; }
    public string WebRootPath { get; set; }
    public IFileProvider WebRootFileProvider { get; set; }

    public FakeWebHostEnvironment(string? environmentName = null)
    {
        EnvironmentName = environmentName ?? Environments.Development;
        ContentRootPath = Path.Combine(Path.GetTempPath(), $"TradeLinkTests_{Guid.NewGuid():N}");
        WebRootPath = Path.Combine(ContentRootPath, "wwwroot");
        Directory.CreateDirectory(WebRootPath);

        ContentRootFileProvider = new PhysicalFileProvider(ContentRootPath);
        WebRootFileProvider = new PhysicalFileProvider(WebRootPath);
    }

    public void Dispose()
    {
        (ContentRootFileProvider as IDisposable)?.Dispose();
        (WebRootFileProvider as IDisposable)?.Dispose();
        if (Directory.Exists(ContentRootPath))
        {
            try
            {
                Directory.Delete(ContentRootPath, recursive: true);
            }
            catch (IOException)
            {
                // Best effort cleanup in temp directory
            }
        }
    }
}

public sealed class FakeOtpDeliveryService : IOtpDeliveryService
{
    public List<(User User, string Code, string Purpose)> SentOtps { get; } = new();
    public OtpSendResult NextResult { get; set; } = new(false, "Email");

    public Task<OtpSendResult> SendOtpAsync(User user, string code, string purpose)
    {
        SentOtps.Add((user, code, purpose));
        return Task.FromResult(NextResult);
    }
}

public static class ControllerTestHelper
{
    public static ClaimsPrincipal CreatePrincipal(int userId, string fullName, UserRole role, string? email = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Name, fullName),
            new(ClaimTypes.Role, role.ToString())
        };

        if (!string.IsNullOrWhiteSpace(email))
        {
            claims.Add(new Claim(ClaimTypes.Email, email));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }

    public static ClaimsPrincipal CreateAnonymousPrincipal() =>
        new(new ClaimsIdentity());

    public static FakeAuthenticationService ConfigureController<T>(
        T controller,
        ClaimsPrincipal? user = null,
        FakeAuthenticationService? authService = null) where T : Controller
    {
        var fakeAuth = authService ?? new FakeAuthenticationService();
        var services = new ServiceCollection();
        services.AddSingleton<IAuthenticationService>(fakeAuth);

        var httpContext = new DefaultHttpContext
        {
            User = user ?? CreateAnonymousPrincipal(),
            RequestServices = services.BuildServiceProvider()
        };

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };
        controller.TempData = new TempDataDictionary(httpContext, new FakeTempDataProvider());
        controller.Url = new FakeUrlHelper();
        return fakeAuth;
    }

    public static IFormFile CreateFormFile(string fileName, int lengthBytes, string contentType = "image/jpeg")
    {
        var bytes = new byte[Math.Max(0, lengthBytes)];
        if (bytes.Length > 0)
        {
            Array.Fill<byte>(bytes, 0xAB);
        }

        var stream = new MemoryStream(bytes);
        return new FormFile(stream, 0, bytes.Length, "file", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }
}

public static class ModelValidationHelper
{
    public static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(model, serviceProvider: null, items: null);
        Validator.TryValidateObject(model, context, results, validateAllProperties: true);
        return results;
    }
}
