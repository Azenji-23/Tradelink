using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using TradeLink.Controllers;
using TradeLink.Models;
using TradeLink.Tests.TestHelpers;

namespace TradeLink.Tests.Controllers;

[TestFixture]
public class HomeControllerTests
{
    private TestDbScope _db = null!;
    private HomeController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _db = new TestDbScope();
        _controller = new HomeController(_db.Context);
        ControllerTestHelper.ConfigureController(_controller);
    }

    [TearDown]
    public void TearDown()
    {
        _controller.Dispose();
        _db.Dispose();
    }

    [Test]
    public async Task Index_GuestUser_ReturnsVerifiedActiveTradesmenWithIsGuestTrue()
    {
        // Arrange
        var (_, active) = _db.SeedTradesman("Active Guest Visible", email: "agv@test.com", isVerified: true);
        _db.SeedTradesman("Hidden Unverified", email: "hu@test.com", isVerified: false);

        // Act
        var result = await _controller.Index(null, null, null, null, null, null, null);

        // Assert
        var vm = (result as ViewResult)?.Model as CustomerHomeVm;
        Assert.That(vm, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(vm!.IsGuest, Is.True);
            Assert.That(vm.Tradesmen.Select(t => t.ProfileId), Is.EqualTo(new[] { active.Id }));
        });
    }

    [TestCase(UserRole.Customer, "Customer")]
    [TestCase(UserRole.Tradesman, "Tradesman")]
    public async Task Index_AuthenticatedCustomerOrTradesman_RedirectsToRoleHome(UserRole role, string expectedController)
    {
        // Arrange
        ControllerTestHelper.ConfigureController(
            _controller,
            ControllerTestHelper.CreatePrincipal(1, "Auth User", role));

        // Act
        var result = await _controller.Index(null, null, null, null, null, null, null);

        // Assert
        var redirect = result as RedirectToActionResult;
        Assert.Multiple(() =>
        {
            Assert.That(redirect?.ControllerName, Is.EqualTo(expectedController));
            Assert.That(redirect?.ActionName, Is.EqualTo("Index"));
        });
    }

    [Test]
    public async Task Tradesman_GuestUser_ReturnsDetailVmWithHiddenContactNumber()
    {
        // Arrange
        var (_, profile) = _db.SeedTradesman("Guest View Pro", email: "gvp@test.com", mobile: "09171234567");

        // Act
        var result = await _controller.Tradesman(profile.Id);

        // Assert
        var vm = (result as ViewResult)?.Model as TradesmanDetailVm;
        Assert.That(vm, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(vm!.IsGuest, Is.True);
            Assert.That(vm.ContactNumber, Is.Null);
            Assert.That(vm.DisplayName, Is.EqualTo("Guest View Pro"));
        });
    }

    [Test]
    public async Task Tradesman_NonExistentOrDeletedProfile_ReturnsNotFound()
    {
        // Arrange
        var deletedUser = _db.SeedUser("Deleted Pro", UserRole.Tradesman, deletedAt: DateTime.UtcNow);
        var deletedProfile = new TradesmanProfile { UserId = deletedUser.Id, DisplayName = "Deleted Pro", MainTradeId = 1 };
        _db.Context.TradesmanProfiles.Add(deletedProfile);
        await _db.Context.SaveChangesAsync();

        // Act
        var missingResult = await _controller.Tradesman(9999);
        var deletedResult = await _controller.Tradesman(deletedProfile.Id);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(missingResult, Is.InstanceOf<NotFoundResult>());
            Assert.That(deletedResult, Is.InstanceOf<NotFoundResult>());
        });
    }

    [Test]
    public void AllControllers_StateChangingHttpPostActions_HaveValidateAntiForgeryTokenAttribute()
    {
        // Arrange
        var controllerTypes = new[]
        {
            typeof(AccountController),
            typeof(CustomerController),
            typeof(TradesmanController),
            typeof(MessagesController),
            typeof(HomeController)
        };

        var missing = new List<string>();

        // Act
        foreach (var type in controllerTypes)
        {
            var postActions = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttribute<HttpPostAttribute>() != null);

            foreach (var method in postActions)
            {
                if (method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() == null)
                {
                    missing.Add($"{type.Name}.{method.Name}");
                }
            }
        }

        // Assert
        Assert.That(missing, Is.Empty, $"POST actions missing [ValidateAntiForgeryToken]: {string.Join(", ", missing)}");
    }
}
