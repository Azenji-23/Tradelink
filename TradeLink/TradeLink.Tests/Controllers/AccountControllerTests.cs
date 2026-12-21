using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLink.Controllers;
using TradeLink.Models;
using TradeLink.Services;
using TradeLink.Tests.TestHelpers;

namespace TradeLink.Tests.Controllers;

[TestFixture]
public class AccountControllerTests
{
    private TestDbScope _db = null!;
    private FakeWebHostEnvironment _env = null!;
    private FakeOtpDeliveryService _otpDelivery = null!;
    private FakeAuthenticationService _auth = null!;
    private AccountController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _db = new TestDbScope();
        _env = new FakeWebHostEnvironment();
        _otpDelivery = new FakeOtpDeliveryService();
        _controller = new AccountController(_db.Context, _db.PasswordHasher, _otpDelivery, _env);
        _auth = ControllerTestHelper.ConfigureController(_controller);
    }

    [TearDown]
    public void TearDown()
    {
        _controller.Dispose();
        _env.Dispose();
        _db.Dispose();
    }

    [Test]
    public void Login_Get_AuthenticatedCustomer_RedirectsToCustomerIndex()
    {
        // Arrange
        var customer = _db.SeedUser("Ana Cruz", UserRole.Customer, email: "ana@test.com");
        ControllerTestHelper.ConfigureController(
            _controller,
            ControllerTestHelper.CreatePrincipal(customer.Id, customer.FullName, UserRole.Customer, customer.Email),
            _auth);

        // Act
        var result = _controller.Login();

        // Assert
        var redirect = result as RedirectToActionResult;
        Assert.That(redirect, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(redirect!.ActionName, Is.EqualTo("Index"));
            Assert.That(redirect.ControllerName, Is.EqualTo("Customer"));
        });
    }

    [Test]
    public async Task Login_Post_ValidVerifiedCustomer_SignsInAndRedirectsToCustomerIndex()
    {
        // Arrange
        _db.SeedUser("Juan Dela Cruz", UserRole.Customer, email: "juan@test.com", password: "Password123!");
        var model = new LoginViewModel { Identifier = "juan@test.com", Password = "Password123!" };

        // Act
        var result = await _controller.Login(model);

        // Assert
        var redirect = result as RedirectToActionResult;
        Assert.That(redirect, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(redirect!.ActionName, Is.EqualTo("Index"));
            Assert.That(redirect.ControllerName, Is.EqualTo("Customer"));
            Assert.That(_auth.SignInCalls, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Login_Post_ValidLocalReturnUrl_RedirectsToReturnUrl()
    {
        // Arrange
        _db.SeedUser("Marco Reyes", UserRole.Customer, email: "marco@test.com", password: "Password123!");
        var model = new LoginViewModel { Identifier = "marco@test.com", Password = "Password123!" };

        // Act
        var result = await _controller.Login(model, returnUrl: "/Customer/Requests");

        // Assert
        var redirect = result as RedirectResult;
        Assert.That(redirect, Is.Not.Null);
        Assert.That(redirect!.Url, Is.EqualTo("/Customer/Requests"));
    }

    [Test]
    public async Task Login_Post_ExternalReturnUrl_IgnoresOpenRedirectAndRedirectsToRoleHome()
    {
        // Arrange
        _db.SeedUser("Nina Lim", UserRole.Customer, email: "nina@test.com", password: "Password123!");
        var model = new LoginViewModel { Identifier = "nina@test.com", Password = "Password123!" };

        // Act
        var result = await _controller.Login(model, returnUrl: "https://evil.example.com/phish");

        // Assert
        var redirect = result as RedirectToActionResult;
        Assert.That(redirect, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(redirect!.ControllerName, Is.EqualTo("Customer"));
            Assert.That(redirect.ActionName, Is.EqualTo("Index"));
        });
    }

    [Test]
    public async Task Login_Post_InvalidPassword_ReturnsViewWithModelError()
    {
        // Arrange
        _db.SeedUser("Omar Dy", UserRole.Customer, email: "omar@test.com", password: "CorrectPassword!");
        var model = new LoginViewModel { Identifier = "omar@test.com", Password = "WrongPassword!" };

        // Act
        var result = await _controller.Login(model);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(_controller.ModelState.IsValid, Is.False);
            Assert.That(_auth.SignInCalls, Is.Empty);
        });
    }

    [Test]
    public async Task Login_Post_SuspendedAccount_ReturnsViewWithSuspendedError()
    {
        // Arrange
        _db.SeedUser("Paul Tan", UserRole.Customer, email: "paul@test.com", password: "Password123!", isSuspended: true);
        var model = new LoginViewModel { Identifier = "paul@test.com", Password = "Password123!" };

        // Act
        var result = await _controller.Login(model);

        // Assert
        var errors = _controller.ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(errors.Any(e => e.Contains("suspended", StringComparison.OrdinalIgnoreCase)), Is.True);
            Assert.That(_auth.SignInCalls, Is.Empty);
        });
    }

    [Test]
    public async Task Login_Post_UnverifiedAccount_IssuesOtpAndRedirectsToOtp()
    {
        // Arrange
        var user = _db.SeedUser("Quinn Go", UserRole.Customer, email: "quinn@test.com", password: "Password123!", isVerified: false);
        var model = new LoginViewModel { Identifier = "quinn@test.com", Password = "Password123!" };

        // Act
        var result = await _controller.Login(model);

        // Assert
        var redirect = result as RedirectToActionResult;
        Assert.That(redirect, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(redirect!.ActionName, Is.EqualTo("Otp"));
            Assert.That(_controller.TempData["PendingOtpUserId"], Is.EqualTo(user.Id));
            Assert.That(_otpDelivery.SentOtps, Has.Count.EqualTo(1));
            Assert.That(_auth.SignInCalls, Is.Empty);
        });
    }

    [Test]
    public async Task SignUp_Post_ValidCustomer_CreatesUnverifiedUserAndIssuesOtp()
    {
        // Arrange
        var model = new SignUpViewModel
        {
            Identifier = "Rosa.Lee@Test.com",
            FullName = "Rosa Lee",
            ContactNumber = "09171234567",
            Password = "Password123!",
            Role = UserRole.Customer
        };

        // Act
        var result = await _controller.SignUp(model);

        // Assert
        var redirect = result as RedirectToActionResult;
        var savedUser = await _db.Context.Users.FirstOrDefaultAsync(u => u.Email == "rosa.lee@test.com");
        Assert.Multiple(() =>
        {
            Assert.That(redirect, Is.Not.Null);
            Assert.That(redirect!.ActionName, Is.EqualTo("Otp"));
            Assert.That(savedUser, Is.Not.Null);
            Assert.That(savedUser!.IsVerified, Is.False);
            Assert.That(savedUser.Role, Is.EqualTo(UserRole.Customer));
            Assert.That(_otpDelivery.SentOtps, Has.Count.EqualTo(1));
            Assert.That(_db.Context.OtpCodes.Any(o => o.UserId == savedUser.Id), Is.True);
        });
    }

    [Test]
    public async Task SignUp_Post_ValidTradesman_CreatesProfileAndSecondaryTrades()
    {
        // Arrange
        var model = new SignUpViewModel
        {
            Identifier = "09181112222",
            FullName = "Tony Fix",
            ContactNumber = "09181112222",
            Password = "Password123!",
            Role = UserRole.Tradesman,
            SelectedTradeIds = new List<int> { 1, 2, 3 }
        };

        // Act
        var result = await _controller.SignUp(model);

        // Assert
        var redirect = result as RedirectToActionResult;
        var user = await _db.Context.Users
            .Include(u => u.TradesmanProfile).ThenInclude(p => p!.OtherTrades)
            .FirstOrDefaultAsync(u => u.MobileNumber == "09181112222");

        Assert.Multiple(() =>
        {
            Assert.That(redirect?.ActionName, Is.EqualTo("Otp"));
            Assert.That(user, Is.Not.Null);
            Assert.That(user!.TradesmanProfile, Is.Not.Null);
            Assert.That(user.TradesmanProfile!.MainTradeId, Is.EqualTo(1));
            Assert.That(user.TradesmanProfile.OtherTrades.Select(ot => ot.TradeId), Is.EquivalentTo(new[] { 2, 3 }));
        });
    }

    [Test]
    public async Task SignUp_Post_AdminRoleAttempt_RejectsWithModelError()
    {
        // Arrange
        var model = new SignUpViewModel
        {
            Identifier = "hacker@test.com",
            FullName = "Evil User",
            ContactNumber = "09170000000",
            Password = "Password123!",
            Role = UserRole.Admin
        };

        // Act
        var result = await _controller.SignUp(model);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(_controller.ModelState.ContainsKey(nameof(model.Role)), Is.True);
            Assert.That(_db.Context.Users, Is.Empty);
        });
    }

    [Test]
    public async Task SignUp_Post_TradesmanWithNoTrades_ReturnsViewWithModelError()
    {
        // Arrange
        var model = new SignUpViewModel
        {
            Identifier = "notrades@test.com",
            FullName = "No Trades",
            ContactNumber = "09170001111",
            Password = "Password123!",
            Role = UserRole.Tradesman,
            SelectedTradeIds = new List<int>()
        };

        // Act
        var result = await _controller.SignUp(model);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(_controller.ModelState.ContainsKey(nameof(model.SelectedTradeIds)), Is.True);
        });
    }

    [Test]
    public async Task SignUp_Post_DuplicateEmail_ReturnsViewWithModelError()
    {
        // Arrange
        _db.SeedUser("Existing User", UserRole.Customer, email: "dup@test.com");
        var model = new SignUpViewModel
        {
            Identifier = "DUP@test.com",
            FullName = "New User",
            ContactNumber = "09179998888",
            Password = "Password123!",
            Role = UserRole.Customer
        };

        // Act
        var result = await _controller.SignUp(model);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(_controller.ModelState.ContainsKey(nameof(model.Identifier)), Is.True);
        });
    }

    [Test]
    public async Task Otp_Post_ValidCode_VerifiesUserRemovesOtpSignsInAndRedirects()
    {
        // Arrange
        var user = _db.SeedUser("Valerie Yu", UserRole.Customer, email: "val@test.com", isVerified: false);
        _db.Context.OtpCodes.Add(new OtpCode
        {
            UserId = user.Id,
            Code = "123456",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            Attempts = 0
        });
        await _db.Context.SaveChangesAsync();
        _controller.TempData["PendingOtpUserId"] = user.Id;

        // Act
        var result = await _controller.Otp(new OtpViewModel { Code = "123456" });

        // Assert
        var redirect = result as RedirectToActionResult;
        var updatedUser = await _db.Context.Users.FindAsync(user.Id);
        Assert.Multiple(() =>
        {
            Assert.That(redirect?.ControllerName, Is.EqualTo("Customer"));
            Assert.That(redirect?.ActionName, Is.EqualTo("Index"));
            Assert.That(updatedUser!.IsVerified, Is.True);
            Assert.That(_db.Context.OtpCodes.Any(o => o.UserId == user.Id), Is.False);
            Assert.That(_auth.SignInCalls, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Otp_Post_WrongCode_IncrementsAttemptsAndReturnsViewWithError()
    {
        // Arrange
        var user = _db.SeedUser("Will Tan", UserRole.Customer, email: "will@test.com", isVerified: false);
        var otp = new OtpCode
        {
            UserId = user.Id,
            Code = "654321",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            Attempts = 0
        };
        _db.Context.OtpCodes.Add(otp);
        await _db.Context.SaveChangesAsync();
        _controller.TempData["PendingOtpUserId"] = user.Id;

        // Act
        var result = await _controller.Otp(new OtpViewModel { Code = "000000" });

        // Assert
        var updatedOtp = await _db.Context.OtpCodes.FindAsync(otp.Id);
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(updatedOtp!.Attempts, Is.EqualTo(1));
            Assert.That(_controller.ModelState.ContainsKey("Code"), Is.True);
            Assert.That(_auth.SignInCalls, Is.Empty);
        });
    }

    [Test]
    public async Task Otp_Post_MaxFailedAttemptsReached_LocksVerification()
    {
        // Arrange
        var user = _db.SeedUser("Xena Cruz", UserRole.Customer, email: "xena@test.com", isVerified: false);
        _db.Context.OtpCodes.Add(new OtpCode
        {
            UserId = user.Id,
            Code = "111222",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            Attempts = 5
        });
        await _db.Context.SaveChangesAsync();
        _controller.TempData["PendingOtpUserId"] = user.Id;

        // Act
        var result = await _controller.Otp(new OtpViewModel { Code = "111222" });

        // Assert
        var errors = _controller.ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(errors.Any(e => e.Contains("locked", StringComparison.OrdinalIgnoreCase)), Is.True);
            Assert.That(_auth.SignInCalls, Is.Empty);
        });
    }

    [Test]
    public async Task Otp_Post_ExpiredCode_ReturnsViewWithExpiredError()
    {
        // Arrange
        var user = _db.SeedUser("Yuri Sy", UserRole.Customer, email: "yuri@test.com", isVerified: false);
        _db.Context.OtpCodes.Add(new OtpCode
        {
            UserId = user.Id,
            Code = "999888",
            ExpiresAt = DateTime.UtcNow.AddMinutes(-2),
            Attempts = 0
        });
        await _db.Context.SaveChangesAsync();
        _controller.TempData["PendingOtpUserId"] = user.Id;

        // Act
        var result = await _controller.Otp(new OtpViewModel { Code = "999888" });

        // Assert
        var errors = _controller.ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<ViewResult>());
            Assert.That(errors.Any(e => e.Contains("expired", StringComparison.OrdinalIgnoreCase)), Is.True);
        });
    }

    [Test]
    public async Task ResetPassword_Post_ValidCode_UpdatesPasswordHashAndRedirectsToLogin()
    {
        // Arrange
        var user = _db.SeedUser("Zack Ong", UserRole.Customer, email: "zack@test.com", password: "OldPassword1!");
        _db.Context.OtpCodes.Add(new OtpCode
        {
            UserId = user.Id,
            Code = "777666",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            Attempts = 0
        });
        await _db.Context.SaveChangesAsync();

        var model = new ResetPasswordViewModel
        {
            Identifier = "zack@test.com",
            Code = "777666",
            NewPassword = "NewPassword99!",
            ConfirmPassword = "NewPassword99!"
        };

        // Act
        var result = await _controller.ResetPassword(model);

        // Assert
        var redirect = result as RedirectToActionResult;
        var updatedUser = await _db.Context.Users.FindAsync(user.Id);
        var verify = _db.PasswordHasher.VerifyHashedPassword(updatedUser!, updatedUser!.PasswordHash, "NewPassword99!");
        Assert.Multiple(() =>
        {
            Assert.That(redirect?.ActionName, Is.EqualTo("Login"));
            Assert.That(verify, Is.Not.EqualTo(PasswordVerificationResult.Failed));
            Assert.That(_db.Context.OtpCodes.Any(o => o.UserId == user.Id), Is.False);
        });
    }

    [Test]
    public async Task SwitchRole_Post_AdminTarget_ReturnsForbid()
    {
        // Arrange
        var user = _db.SeedUser("Dual User", UserRole.Customer, email: "dual@test.com");
        ControllerTestHelper.ConfigureController(
            _controller,
            ControllerTestHelper.CreatePrincipal(user.Id, user.FullName, UserRole.Customer, user.Email),
            _auth);

        // Act
        var result = await _controller.SwitchRole(UserRole.Admin);

        // Assert
        Assert.That(result, Is.InstanceOf<ForbidResult>());
    }

    [Test]
    public async Task SwitchRole_Post_CustomerWithoutTradesmanProfile_RedirectsToCustomerProfileWithError()
    {
        // Arrange
        var user = _db.SeedUser("Customer Only", UserRole.Customer, email: "custonly@test.com");
        ControllerTestHelper.ConfigureController(
            _controller,
            ControllerTestHelper.CreatePrincipal(user.Id, user.FullName, UserRole.Customer, user.Email),
            _auth);

        // Act
        var result = await _controller.SwitchRole(UserRole.Tradesman);

        // Assert
        var redirect = result as RedirectToActionResult;
        Assert.Multiple(() =>
        {
            Assert.That(redirect?.ControllerName, Is.EqualTo("Customer"));
            Assert.That(redirect?.ActionName, Is.EqualTo("Profile"));
            Assert.That(_controller.TempData["Error"], Is.Not.Null);
        });
    }

    [Test]
    public async Task SwitchRole_Post_CustomerWithTradesmanProfile_SignsInAsTradesmanAndRedirects()
    {
        // Arrange
        var (user, _) = _db.SeedTradesman("Dual Mode", email: "dualmode@test.com");
        ControllerTestHelper.ConfigureController(
            _controller,
            ControllerTestHelper.CreatePrincipal(user.Id, user.FullName, UserRole.Customer, user.Email),
            _auth);

        // Act
        var result = await _controller.SwitchRole(UserRole.Tradesman);

        // Assert
        var redirect = result as RedirectToActionResult;
        Assert.Multiple(() =>
        {
            Assert.That(redirect?.ControllerName, Is.EqualTo("Tradesman"));
            Assert.That(redirect?.ActionName, Is.EqualTo("Index"));
            Assert.That(_auth.SignOutCalls, Has.Count.EqualTo(1));
            Assert.That(_auth.SignInCalls, Has.Count.EqualTo(1));
            Assert.That(_auth.SignInCalls[0].Principal.IsInRole(nameof(UserRole.Tradesman)), Is.True);
        });
    }

    [Test]
    public async Task CreateTradesmanProfile_Post_ValidTrade_CreatesProfileClampsExperienceAndSwitchesMode()
    {
        // Arrange
        var user = _db.SeedUser("Builder Wannabe", UserRole.Customer, email: "builder@test.com");
        ControllerTestHelper.ConfigureController(
            _controller,
            ControllerTestHelper.CreatePrincipal(user.Id, user.FullName, UserRole.Customer, user.Email),
            _auth);

        // Act
        var result = await _controller.CreateTradesmanProfile(
            mainTradeId: 2,
            otherTradeIds: new List<int> { 2, 3, 999 },
            yearsOfExperience: 120,
            description: "Skilled electrician");

        // Assert
        var redirect = result as RedirectToActionResult;
        var profile = await _db.Context.TradesmanProfiles
            .Include(p => p.OtherTrades)
            .FirstOrDefaultAsync(p => p.UserId == user.Id);

        Assert.Multiple(() =>
        {
            Assert.That(redirect?.ControllerName, Is.EqualTo("Tradesman"));
            Assert.That(redirect?.ActionName, Is.EqualTo("Profile"));
            Assert.That(profile, Is.Not.Null);
            Assert.That(profile!.MainTradeId, Is.EqualTo(2));
            Assert.That(profile.YearsOfExperience, Is.EqualTo(70));
            Assert.That(profile.OtherTrades.Select(ot => ot.TradeId), Is.EquivalentTo(new[] { 3 }));
            Assert.That(_auth.SignInCalls[0].Principal.IsInRole(nameof(UserRole.Tradesman)), Is.True);
        });
    }

    [Test]
    public async Task Logout_Post_SignsOutAndRedirectsToLogin()
    {
        // Arrange
        var user = _db.SeedUser("Logout User", UserRole.Customer, email: "logout@test.com");
        ControllerTestHelper.ConfigureController(
            _controller,
            ControllerTestHelper.CreatePrincipal(user.Id, user.FullName, UserRole.Customer, user.Email),
            _auth);

        // Act
        var result = await _controller.Logout();

        // Assert
        var redirect = result as RedirectToActionResult;
        Assert.Multiple(() =>
        {
            Assert.That(redirect?.ActionName, Is.EqualTo("Login"));
            Assert.That(_auth.SignOutCalls, Has.Count.EqualTo(1));
        });
    }
}
