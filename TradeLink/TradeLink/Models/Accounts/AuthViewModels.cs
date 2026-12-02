using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace TradeLink.Models;

// form models for the Log in / Sign up / OTP pages (they are not database tables)

public class LoginViewModel
{
    [Required(ErrorMessage = "Enter your username or email.")]
    [MaxLength(254)]
    public string Identifier { get; set; } = "";

    [Required(ErrorMessage = "Enter your password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";
}

public class SignUpViewModel
{
    // matches the "USERNAME / EMAIL" box (User.Email or User.MobileNumber)
    [Required(ErrorMessage = "Enter your username or email.")]
    [MaxLength(254)]
    public string Identifier { get; set; } = "";

    [Required(ErrorMessage = "Enter your name.")]
    [MaxLength(100)]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Enter your number.")]
    [Phone(ErrorMessage = "Enter a valid number.")]
    [MaxLength(30)]
    public string ContactNumber { get; set; } = "";

    [Required(ErrorMessage = "Enter a password.")]
    [MinLength(8, ErrorMessage = "Use at least 8 characters.")]
    [MaxLength(100)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Choose a type of user.")]
    public UserRole? Role { get; set; }

    // ids from the Trades table, only used when Role is Tradesman
    [ValidateNever]
    public List<int> SelectedTradeIds { get; set; } = new();

    // loaded by the controller for the checkbox list, never posted
    [ValidateNever]
    public List<Trade> Trades { get; set; } = new();
}

public class OtpViewModel
{
    [Required(ErrorMessage = "Enter the code we sent you.")]
    [MaxLength(10)]
    public string Code { get; set; } = "";
}

public class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "Enter your email or mobile number.")]
    [MaxLength(254)]
    public string Identifier { get; set; } = "";
}

public class ResetPasswordViewModel
{
    [Required]
    [MaxLength(254)]
    public string Identifier { get; set; } = "";

    [Required(ErrorMessage = "Enter the OTP code.")]
    [MaxLength(10)]
    public string Code { get; set; } = "";

    [Required(ErrorMessage = "Enter a new password.")]
    [MinLength(8, ErrorMessage = "Use at least 8 characters.")]
    [MaxLength(100)]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Confirm your new password.")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = "";
}