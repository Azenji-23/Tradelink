using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradeLink.Data;
using TradeLink.Models;
using TradeLink.Services;

namespace TradeLink.Controllers
{
    public class AccountController : Controller
    {
        private const int OtpLifetimeMinutes = 10;
        private const int OtpResendCooldownSeconds = 60;
        private const int OtpMaxCodesPerHour = 5;
        private const int OtpMaxFailedAttempts = 5;
        private const int OtpRateWindowMinutes = 60;
        private const string GenericPasswordResetNotice = "If an account exists for that email or mobile number, we've sent a password reset code.";

        private readonly AppDbContext _db;
        private readonly IPasswordHasher<User> _hasher;
        private readonly IOtpDeliveryService _otpDelivery;
        private readonly IWebHostEnvironment _env;

        public AccountController(
            AppDbContext db,
            IPasswordHasher<User> hasher,
            IOtpDeliveryService otpDelivery,
            IWebHostEnvironment env)
        {
            _db = db;
            _hasher = hasher;
            _otpDelivery = otpDelivery;
            _env = env;
        }

        // ---------- Log in ----------

        [HttpGet]
        public IActionResult Index() => RedirectToAction(nameof(Login));

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToRoleHome();
            }

            ViewData["ReturnUrl"] = returnUrl;
            return View(new LoginViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var id = model.Identifier.Trim();
            var idLower = id.ToLowerInvariant();

            var user = await _db.Users
                .FirstOrDefaultAsync(u => u.DeletedAt == null &&
                    ((u.Email != null && u.Email.ToLower() == idLower) ||
                     u.MobileNumber == id ||
                     u.ContactNumber == id));

            if (user == null ||
                _hasher.VerifyHashedPassword(user, user.PasswordHash, model.Password) == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(string.Empty, "Invalid username/email or password.");
                return View(model);
            }

            if (user.IsSuspended)
            {
                ModelState.AddModelError(string.Empty, "Your account has been suspended.");
                return View(model);
            }

            if (!user.IsVerified)
            {
                var otpResult = await TryIssueAndDeliverOtpAsync(user, "Account Verification");
                if (!otpResult.Issued)
                {
                    if (otpResult.CooldownSeconds > 0)
                    {
                        TempData["Notice"] = "A verification code was recently sent. Please enter it below.";
                    }
                    else
                    {
                        TempData["Error"] = otpResult.ErrorMessage;
                    }
                }
                TempData["PendingOtpUserId"] = user.Id;
                return RedirectToAction(nameof(Otp));
            }

            await SignInUserAsync(user);

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToRoleHome(user.Role);
        }

        // ---------- Sign up ----------

        [HttpGet]
        public async Task<IActionResult> SignUp()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToRoleHome();
            }

            return View(new SignUpViewModel { Trades = await LoadTradesAsync() });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SignUp(SignUpViewModel model)
        {
            var trades = await LoadTradesAsync();

            if (model.Role is null or UserRole.Admin)
            {
                ModelState.AddModelError(nameof(model.Role), "Choose a type of user.");
            }

            var validTradeIds = model.SelectedTradeIds
                .Where(id => trades.Any(t => t.Id == id))
                .Distinct()
                .ToList();

            if (model.Role == UserRole.Tradesman && validTradeIds.Count == 0)
            {
                ModelState.AddModelError(nameof(model.SelectedTradeIds), "Pick at least one trade.");
            }

            var rawIdentifier = model.Identifier.Trim();
            var rawContact = model.ContactNumber.Trim();
            var isEmail = rawIdentifier.Contains('@');
            string? email = isEmail ? rawIdentifier.ToLowerInvariant() : null;
            string? mobile = isEmail ? (string.IsNullOrWhiteSpace(rawContact) ? null : rawContact) : rawIdentifier;

            if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(mobile))
            {
                ModelState.AddModelError(nameof(model.Identifier), "Enter an email address or mobile number.");
            }

            if (email != null && await _db.Users.AnyAsync(u => u.DeletedAt == null && u.Email != null && u.Email.ToLower() == email))
            {
                ModelState.AddModelError(nameof(model.Identifier), "That email is already registered.");
            }

            if (mobile != null && await _db.Users.AnyAsync(u => u.DeletedAt == null && u.MobileNumber == mobile))
            {
                ModelState.AddModelError(isEmail ? nameof(model.ContactNumber) : nameof(model.Identifier), "That mobile number is already registered.");
            }

            if (!ModelState.IsValid)
            {
                model.Trades = trades;
                return View(model);
            }

            // Release unique identifiers on any legacy soft-deleted records before inserting the new user
            var legacyDeleted = await _db.Users
                .Where(u => u.DeletedAt != null &&
                    ((email != null && u.Email != null && u.Email.ToLower() == email) ||
                     (mobile != null && u.MobileNumber == mobile)))
                .ToListAsync();
            if (legacyDeleted.Count > 0)
            {
                foreach (var oldUser in legacyDeleted)
                {
                    if (email != null && string.Equals(oldUser.Email, email, StringComparison.OrdinalIgnoreCase))
                    {
                        oldUser.Email = null;
                    }
                    if (mobile != null && oldUser.MobileNumber == mobile)
                    {
                        oldUser.MobileNumber = null;
                        oldUser.ContactNumber = null;
                    }
                }
                await _db.SaveChangesAsync();
            }

            var user = new User
            {
                Email = email,
                MobileNumber = mobile,
                ContactNumber = string.IsNullOrWhiteSpace(rawContact) ? mobile : rawContact,
                FullName = model.FullName.Trim(),
                Role = model.Role!.Value,
                IsVerified = false
            };
            user.PasswordHash = _hasher.HashPassword(user, model.Password);

            _db.Users.Add(user);
            await _db.SaveChangesAsync();

            if (user.Role == UserRole.Tradesman)
            {
                var profile = new TradesmanProfile
                {
                    UserId = user.Id,
                    DisplayName = user.FullName,
                    MainTradeId = validTradeIds[0],
                    Availability = Availability.Available,
                    Description = string.Empty
                };
                _db.TradesmanProfiles.Add(profile);
                await _db.SaveChangesAsync();

                foreach (var tradeId in validTradeIds.Skip(1))
                {
                    _db.TradesmanTrades.Add(new TradesmanTrade
                    {
                        TradesmanProfileId = profile.Id,
                        TradeId = tradeId
                    });
                }
                await _db.SaveChangesAsync();
            }

            await TryIssueAndDeliverOtpAsync(user, "Account Verification");
            TempData["PendingOtpUserId"] = user.Id;
            return RedirectToAction(nameof(Otp));
        }

        // ---------- OTP ----------

        [HttpGet]
        public async Task<IActionResult> Otp()
        {
            if (TempData.Peek("PendingOtpUserId") is not int userId)
            {
                return RedirectToAction(nameof(Login));
            }

            ViewData["OtpCooldownSeconds"] = await GetOtpCooldownRemainingAsync(userId);
            return View(new OtpViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Otp(OtpViewModel model)
        {
            if (TempData.Peek("PendingOtpUserId") is not int userId)
            {
                TempData["Notice"] = "Your verification session expired. Please log in.";
                return RedirectToAction(nameof(Login));
            }

            var now = DateTime.UtcNow;
            var recent = await GetRecentOtpsAsync(userId, now);
            ViewData["OtpCooldownSeconds"] = GetCooldownSeconds(recent, now);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            var totalAttempts = recent.Sum(o => o.Attempts);
            var otp = recent.FirstOrDefault();

            if (totalAttempts >= OtpMaxFailedAttempts)
            {
                ModelState.AddModelError(string.Empty, "Too many failed attempts. Verification is temporarily locked. Please try again later.");
                return View(model);
            }

            if (otp == null || otp.ExpiresAt < now)
            {
                ModelState.AddModelError(string.Empty, "Code expired. Please request a new OTP.");
                return View(model);
            }

            if (!string.Equals(otp.Code, model.Code.Trim(), StringComparison.Ordinal))
            {
                otp.Attempts += 1;
                await _db.SaveChangesAsync();
                if (totalAttempts + 1 >= OtpMaxFailedAttempts)
                {
                    ModelState.AddModelError(nameof(model.Code), "Incorrect OTP code. Too many failed attempts — verification is now temporarily locked.");
                }
                else
                {
                    ModelState.AddModelError(nameof(model.Code), "Incorrect OTP code.");
                }
                return View(model);
            }

            user.IsVerified = true;
            var allOtps = await _db.OtpCodes.Where(o => o.UserId == userId).ToListAsync();
            _db.OtpCodes.RemoveRange(allOtps);
            await _db.SaveChangesAsync();

            TempData.Remove("PendingOtpUserId");
            TempData.Remove("DevOtpHint");

            await SignInUserAsync(user);
            return RedirectToRoleHome(user.Role);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendOtp()
        {
            if (TempData.Peek("PendingOtpUserId") is not int userId)
            {
                return RedirectToAction(nameof(Login));
            }

            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            var otpResult = await TryIssueAndDeliverOtpAsync(user, "Account Verification");
            if (!otpResult.Issued)
            {
                TempData["Error"] = otpResult.ErrorMessage;
            }
            return RedirectToAction(nameof(Otp));
        }

        // ---------- Forgot / Reset Password (FR-004) ----------

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View(new ForgotPasswordViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var id = model.Identifier.Trim();
            var idLower = id.ToLowerInvariant();

            var user = await _db.Users.FirstOrDefaultAsync(u =>
                u.DeletedAt == null &&
                ((u.Email != null && u.Email.ToLower() == idLower) ||
                 u.MobileNumber == id ||
                 u.ContactNumber == id));

            TempData["Notice"] = GenericPasswordResetNotice;

            if (user != null && !user.IsSuspended)
            {
                await TryIssueAndDeliverOtpAsync(user, "Password Reset", preserveGenericNotice: true);
            }
            else
            {
                TempData.Remove("DevOtpHint");
            }

            return RedirectToAction(nameof(ResetPassword), new { identifier = id });
        }

        [HttpGet]
        public IActionResult ResetPassword(string? identifier)
        {
            return View(new ResetPasswordViewModel { Identifier = identifier ?? string.Empty });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var id = model.Identifier.Trim();
            var idLower = id.ToLowerInvariant();
            var user = await _db.Users.FirstOrDefaultAsync(u =>
                u.DeletedAt == null &&
                ((u.Email != null && u.Email.ToLower() == idLower) ||
                 u.MobileNumber == id ||
                 u.ContactNumber == id));

            if (user == null || user.IsSuspended)
            {
                ModelState.AddModelError(string.Empty, "Invalid or expired reset code.");
                return View(model);
            }

            var now = DateTime.UtcNow;
            var recent = await GetRecentOtpsAsync(user.Id, now);
            var totalAttempts = recent.Sum(o => o.Attempts);
            var otp = recent.FirstOrDefault();

            if (totalAttempts >= OtpMaxFailedAttempts || otp == null || otp.ExpiresAt < now)
            {
                ModelState.AddModelError(string.Empty, "Reset code expired or locked. Request a new code.");
                return View(model);
            }

            if (!string.Equals(otp.Code, model.Code.Trim(), StringComparison.Ordinal))
            {
                otp.Attempts += 1;
                await _db.SaveChangesAsync();
                ModelState.AddModelError(nameof(model.Code), "Incorrect reset code.");
                return View(model);
            }

            user.PasswordHash = _hasher.HashPassword(user, model.NewPassword);
            user.IsVerified = true;
            var oldOtps = await _db.OtpCodes.Where(o => o.UserId == user.Id).ToListAsync();
            _db.OtpCodes.RemoveRange(oldOtps);
            await _db.SaveChangesAsync();

            TempData["Notice"] = "Password updated. You can now log in.";
            return RedirectToAction(nameof(Login));
        }

        // ---------- Logout & Access Denied ----------

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // ---------- Role Switching (Dual-Role Single Account, Exclusive Active Session) ----------

        [Authorize(Roles = "Customer,Tradesman")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SwitchRole(UserRole targetRole)
        {
            if (targetRole == UserRole.Admin)
            {
                return Forbid();
            }

            var uid = JobLifecycleHelper.GetUserId(User);
            if (uid == null)
            {
                return Challenge();
            }

            var user = await _db.Users
                .Include(u => u.TradesmanProfile)
                .FirstOrDefaultAsync(u => u.Id == uid.Value && u.DeletedAt == null && !u.IsSuspended);

            if (user == null || user.Role == UserRole.Admin)
            {
                return Forbid();
            }

            if (targetRole == UserRole.Tradesman && user.TradesmanProfile == null)
            {
                TempData["Error"] = "You do not have a tradesman profile yet. Create one below to switch to Tradesman mode.";
                return RedirectToAction("Profile", "Customer");
            }

            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            await SignInUserAsync(user, targetRole);

            TempData["Notice"] = targetRole == UserRole.Tradesman
                ? "Switched to Tradesman mode."
                : "Switched to Customer mode.";

            return RedirectToRoleHome(targetRole);
        }

        [Authorize(Roles = nameof(UserRole.Customer))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateTradesmanProfile(
            int mainTradeId,
            List<int>? otherTradeIds,
            int yearsOfExperience,
            string? description)
        {
            var uid = JobLifecycleHelper.GetUserId(User);
            if (uid == null)
            {
                return Challenge();
            }

            var user = await _db.Users
                .Include(u => u.TradesmanProfile)
                .FirstOrDefaultAsync(u => u.Id == uid.Value && u.DeletedAt == null && !u.IsSuspended);

            if (user == null || user.Role == UserRole.Admin)
            {
                return Forbid();
            }

            if (user.TradesmanProfile == null)
            {
                var activeTradeIds = await _db.Trades
                    .Where(t => t.IsActive)
                    .Select(t => t.Id)
                    .ToHashSetAsync();

                if (!activeTradeIds.Contains(mainTradeId))
                {
                    TempData["Error"] = "Select a valid main trade.";
                    return RedirectToAction("Profile", "Customer");
                }

                var profile = new TradesmanProfile
                {
                    UserId = user.Id,
                    DisplayName = user.FullName,
                    MainTradeId = mainTradeId,
                    YearsOfExperience = Math.Clamp(yearsOfExperience, 0, 70),
                    Description = (description ?? string.Empty).Trim(),
                    Availability = Availability.Available,
                    PhotoPath = user.PhotoPath
                };
                _db.TradesmanProfiles.Add(profile);
                await _db.SaveChangesAsync();

                foreach (var tid in (otherTradeIds ?? new List<int>())
                    .Where(id => id != mainTradeId && activeTradeIds.Contains(id))
                    .Distinct())
                {
                    _db.TradesmanTrades.Add(new TradesmanTrade
                    {
                        TradesmanProfileId = profile.Id,
                        TradeId = tid
                    });
                }
                await _db.SaveChangesAsync();
            }

            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            await SignInUserAsync(user, UserRole.Tradesman);

            TempData["Notice"] = "Tradesman profile created! You are now in Tradesman mode.";
            return RedirectToAction("Profile", "Tradesman");
        }

        // ---------- helpers ----------

        private async Task<(bool Issued, string? ErrorMessage, int CooldownSeconds)> TryIssueAndDeliverOtpAsync(
            User user,
            string purpose,
            bool preserveGenericNotice = false)
        {
            var result = await TryIssueOtpAsync(user.Id);
            if (!result.Issued || result.Code == null)
            {
                return (false, result.ErrorMessage, result.CooldownSeconds);
            }

            var delivery = await _otpDelivery.SendOtpAsync(user, result.Code, purpose);

            if (delivery.DeliveredExternally && !string.IsNullOrWhiteSpace(user.Email))
            {
                if (!preserveGenericNotice)
                {
                    TempData["Notice"] = $"We sent a 6-digit {purpose.ToLowerInvariant()} code to {MaskEmail(user.Email)}.";
                }
                TempData.Remove("DevOtpHint");
                return (true, null, result.CooldownSeconds);
            }

            if (!preserveGenericNotice)
            {
                TempData["Notice"] = delivery.Channel == "SMS"
                    ? "SMS gateway is not configured yet. Use the development code below."
                    : (delivery.ErrorMessage != null
                        ? "Email delivery failed. Check your SMTP settings."
                        : "SMTP email is not configured yet. Use the development code below.");
            }

            if (_env.IsDevelopment())
            {
                TempData["DevOtpHint"] = $"{purpose} code (dev mode): {result.Code}";
            }
            else
            {
                TempData.Remove("DevOtpHint");
            }

            return (true, null, result.CooldownSeconds);
        }

        private static string MaskEmail(string email)
        {
            var at = email.IndexOf('@');
            if (at <= 1) return email;
            var local = email[..at];
            var domain = email[at..];
            return $"{local[0]}***{local[^1]}{domain}";
        }

        private Task<List<OtpCode>> GetRecentOtpsAsync(int userId, DateTime now)
        {
            var windowCutoff = now.AddMinutes(OtpLifetimeMinutes - OtpRateWindowMinutes);
            return _db.OtpCodes
                .Where(o => o.UserId == userId && o.ExpiresAt > windowCutoff)
                .OrderByDescending(o => o.Id)
                .ToListAsync();
        }

        private async Task<int> GetOtpCooldownRemainingAsync(int userId)
        {
            var now = DateTime.UtcNow;
            var recent = await GetRecentOtpsAsync(userId, now);
            return GetCooldownSeconds(recent, now);
        }

        private static int GetCooldownSeconds(List<OtpCode> recent, DateTime now)
        {
            if (recent.Count == 0) return 0;
            var secondsSinceLast = (now - recent[0].ExpiresAt.AddMinutes(-OtpLifetimeMinutes)).TotalSeconds;
            if (secondsSinceLast >= OtpResendCooldownSeconds) return 0;
            return Math.Max(1, (int)Math.Ceiling(OtpResendCooldownSeconds - secondsSinceLast));
        }

        private async Task<(bool Issued, string? Code, string? ErrorMessage, int CooldownSeconds)> TryIssueOtpAsync(int userId)
        {
            var now = DateTime.UtcNow;
            var windowCutoff = now.AddMinutes(OtpLifetimeMinutes - OtpRateWindowMinutes);
            var recent = await GetRecentOtpsAsync(userId, now);

            var totalAttempts = recent.Sum(o => o.Attempts);
            if (totalAttempts >= OtpMaxFailedAttempts)
            {
                return (false, null, "Too many failed OTP attempts. Please try again later.", 0);
            }

            var cooldownRemaining = GetCooldownSeconds(recent, now);
            if (cooldownRemaining > 0)
            {
                return (false, null, $"Please wait {cooldownRemaining} second(s) before requesting a new OTP.", cooldownRemaining);
            }

            if (recent.Count >= OtpMaxCodesPerHour)
            {
                return (false, null, "You have reached the maximum number of OTP requests for this hour. Please try again later.", 0);
            }

            // Only prune OTPs older than the 1-hour rate window so resend history & failed attempts persist across resends
            var expiredWindow = await _db.OtpCodes
                .Where(o => o.UserId == userId && o.ExpiresAt <= windowCutoff)
                .ToListAsync();
            if (expiredWindow.Count > 0)
            {
                _db.OtpCodes.RemoveRange(expiredWindow);
            }

            var code = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
            _db.OtpCodes.Add(new OtpCode
            {
                UserId = userId,
                Code = code,
                ExpiresAt = now.AddMinutes(OtpLifetimeMinutes),
                Attempts = 0
            });
            await _db.SaveChangesAsync();
            return (true, code, null, OtpResendCooldownSeconds);
        }

        private async Task SignInUserAsync(User user, UserRole? activeRole = null)
        {
            var effectiveRole = activeRole ?? user.Role;
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Name, user.FullName),
                new(ClaimTypes.Role, effectiveRole.ToString())
            };

            if (!string.IsNullOrWhiteSpace(user.Email))
            {
                claims.Add(new Claim(ClaimTypes.Email, user.Email));
            }

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties { IsPersistent = true });
        }

        private IActionResult RedirectToRoleHome(UserRole? role = null)
        {
            var resolved = role;
            if (resolved == null)
            {
                var roleClaim = User.FindFirstValue(ClaimTypes.Role);
                if (Enum.TryParse<UserRole>(roleClaim, out var parsed))
                {
                    resolved = parsed;
                }
            }

            return resolved switch
            {
                UserRole.Customer => RedirectToAction("Index", "Customer"),
                UserRole.Tradesman => RedirectToAction("Index", "Tradesman"),
                _ => RedirectToAction("Index", "Home")
            };
        }

        private async Task<List<Trade>> LoadTradesAsync()
        {
            try
            {
                var trades = await _db.Trades
                    .Where(t => t.IsActive)
                    .OrderBy(t => t.Id)
                    .ToListAsync();

                if (trades.Count > 0)
                {
                    return trades;
                }
            }
            catch (Exception)
            {
                // fall through to the seeded names below
            }

            return new List<Trade>
            {
                new Trade { Id = 1, Name = "Plumber" },
                new Trade { Id = 2, Name = "Electrician" },
                new Trade { Id = 3, Name = "Carpenter" },
                new Trade { Id = 4, Name = "Painter" },
                new Trade { Id = 5, Name = "Mason" },
                new Trade { Id = 6, Name = "Welder" }
            };
        }
    }
}
