using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TradeLink.Models;
using TradeLink.Services;

namespace TradeLink.Tests.Services;

[TestFixture]
public class OtpDeliveryServiceTests
{
    [Test]
    public async Task SendOtpAsync_UserWithoutEmail_ReturnsUndeliveredSmsChannel()
    {
        // Arrange
        var options = Options.Create(new SmtpOptions { Host = "smtp.example.com", FromEmail = "noreply@example.com" });
        var service = new SmtpOtpDeliveryService(options, NullLogger<SmtpOtpDeliveryService>.Instance);
        var user = new User { FullName = "SMS User", MobileNumber = "09171234567", Email = null };

        // Act
        var result = await service.SendOtpAsync(user, "123456", "Account Verification");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.DeliveredExternally, Is.False);
            Assert.That(result.Channel, Is.EqualTo("SMS"));
            Assert.That(result.ErrorMessage, Is.Null);
        });
    }

    [Test]
    public async Task SendOtpAsync_SmtpHostNotConfigured_ReturnsUndeliveredEmailChannel()
    {
        // Arrange
        var options = Options.Create(new SmtpOptions { Host = "", FromEmail = "noreply@example.com" });
        var service = new SmtpOtpDeliveryService(options, NullLogger<SmtpOtpDeliveryService>.Instance);
        var user = new User { FullName = "Email User", Email = "user@example.com" };

        // Act
        var result = await service.SendOtpAsync(user, "654321", "Password Reset");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.DeliveredExternally, Is.False);
            Assert.That(result.Channel, Is.EqualTo("Email"));
            Assert.That(result.ErrorMessage, Is.Null);
        });
    }

    [Test]
    public async Task SendOtpAsync_SmtpFromEmailMissing_ReturnsUndeliveredEmailChannel()
    {
        // Arrange
        var options = Options.Create(new SmtpOptions { Host = "smtp.example.com", FromEmail = "   " });
        var service = new SmtpOtpDeliveryService(options, NullLogger<SmtpOtpDeliveryService>.Instance);
        var user = new User { FullName = "Email User", Email = "user@example.com" };

        // Act
        var result = await service.SendOtpAsync(user, "112233", "Account Verification");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.DeliveredExternally, Is.False);
            Assert.That(result.Channel, Is.EqualTo("Email"));
            Assert.That(result.ErrorMessage, Is.Null);
        });
    }
}
