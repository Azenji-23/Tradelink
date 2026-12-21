using TradeLink.Models;
using TradeLink.Tests.TestHelpers;

namespace TradeLink.Tests.Models;

[TestFixture]
public class ModelValidationTests
{
    [Test]
    public void LoginViewModel_MissingFields_FailsValidation()
    {
        // Arrange
        var model = new LoginViewModel { Identifier = "", Password = "" };

        // Act
        var results = ModelValidationHelper.Validate(model);

        // Assert
        Assert.That(results.SelectMany(r => r.MemberNames), Is.EquivalentTo(new[] { "Identifier", "Password" }));
    }

    [Test]
    public void LoginViewModel_ValidData_PassesValidation()
    {
        // Arrange
        var model = new LoginViewModel { Identifier = "juan@test.com", Password = "Password123!" };

        // Act
        var results = ModelValidationHelper.Validate(model);

        // Assert
        Assert.That(results, Is.Empty);
    }

    [Test]
    public void SignUpViewModel_ShortPasswordOrMissingRoleOrInvalidPhone_FailsValidation()
    {
        // Arrange
        var model = new SignUpViewModel
        {
            Identifier = "maria@test.com",
            FullName = "Maria Cruz",
            ContactNumber = "not-a-phone",
            Password = "short",
            Role = null
        };

        // Act
        var results = ModelValidationHelper.Validate(model);

        // Assert
        var members = results.SelectMany(r => r.MemberNames).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(members, Does.Contain("ContactNumber"));
            Assert.That(members, Does.Contain("Password"));
            Assert.That(members, Does.Contain("Role"));
        });
    }

    [Test]
    public void SignUpViewModel_ValidData_PassesValidation()
    {
        // Arrange
        var model = new SignUpViewModel
        {
            Identifier = "maria@test.com",
            FullName = "Maria Cruz",
            ContactNumber = "09171234567",
            Password = "StrongPassword123!",
            Role = UserRole.Customer
        };

        // Act
        var results = ModelValidationHelper.Validate(model);

        // Assert
        Assert.That(results, Is.Empty);
    }

    [Test]
    public void ResetPasswordViewModel_MismatchedConfirmPassword_FailsValidation()
    {
        // Arrange
        var model = new ResetPasswordViewModel
        {
            Identifier = "maria@test.com",
            Code = "123456",
            NewPassword = "NewPassword1!",
            ConfirmPassword = "DifferentPassword2!"
        };

        // Act
        var results = ModelValidationHelper.Validate(model);

        // Assert
        Assert.That(results.SelectMany(r => r.MemberNames), Does.Contain("ConfirmPassword"));
    }

    [Test]
    public void CreateJobRequestVm_MissingRequiredFieldsOrOversizedTitle_FailsValidation()
    {
        // Arrange
        var model = new CreateJobRequestVm
        {
            Title = new string('A', 121),
            TradeId = 1,
            CityId = 1,
            Description = ""
        };

        // Act
        var results = ModelValidationHelper.Validate(model);

        // Assert
        var members = results.SelectMany(r => r.MemberNames).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(members, Does.Contain("Title"));
            Assert.That(members, Does.Contain("Description"));
        });
    }

    [Test]
    public void AcceptQuoteVm_ZeroPriceOrInvalidValidDays_FailsValidation()
    {
        // Arrange
        var model = new AcceptQuoteVm
        {
            PriceMin = 0,
            ScopeOfWork = "Fix leak",
            ProposedDateTime = DateTime.UtcNow.AddDays(1),
            ValidDays = 90
        };

        // Act
        var results = ModelValidationHelper.Validate(model);

        // Assert
        var members = results.SelectMany(r => r.MemberNames).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(members, Does.Contain("PriceMin"));
            Assert.That(members, Does.Contain("ValidDays"));
        });
    }

    [Test]
    public void TradesmanProfileVm_YearsOfExperienceOutOfRange_FailsValidation()
    {
        // Arrange
        var model = new TradesmanProfileVm
        {
            DisplayName = "Pedro Builder",
            YearsOfExperience = 75
        };

        // Act
        var results = ModelValidationHelper.Validate(model);

        // Assert
        Assert.That(results.SelectMany(r => r.MemberNames), Does.Contain("YearsOfExperience"));
    }

    [Test]
    public void ErrorViewModel_ShowRequestId_ReflectsRequestIdPresence()
    {
        // Arrange
        var withId = new ErrorViewModel { RequestId = "req-123" };
        var withoutId = new ErrorViewModel { RequestId = null };
        var emptyId = new ErrorViewModel { RequestId = "" };

        // Act & Assert
        Assert.Multiple(() =>
        {
            Assert.That(withId.ShowRequestId, Is.True);
            Assert.That(withoutId.ShowRequestId, Is.False);
            Assert.That(emptyId.ShowRequestId, Is.False);
        });
    }
}
