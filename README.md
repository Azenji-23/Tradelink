# TradeLink (Project Hail Mary)

TradeLink is an ASP.NET Core MVC (.NET 10) marketplace platform connecting customers with verified local tradesmen. It supports dual-role accounts (Customer and Tradesman), OTP-verified authentication, job request dispatching, quote comparison, direct messaging, and R.A. 10173 Data Privacy compliance.

## Tech Stack

- **Framework:** .NET 10 (`net10.0`) ASP.NET Core MVC
- **Database:** SQLite via Entity Framework Core (`Microsoft.EntityFrameworkCore.Sqlite`)
- **Authentication:** Cookie Authentication with salted password hashing and SMTP OTP verification
- **Frontend:** Razor Views, Bootstrap 5, jQuery / jQuery Validation, custom CSS & vanilla JS

## Key Features

- **Dual-Role Accounts & Guest Mode:** Users can browse as a Guest, register as a Customer or Tradesman, and switch seamlessly between Customer and Tradesman roles when enabled.
- **OTP Verification & Password Recovery:** Registration and password reset flows backed by `OtpCode` records and `OtpDeliveryService` (SMTP).
- **Customer Portal:** Search tradesmen by trade, city, availability, and rating; save favorites; create job requests with photos; compare and accept quotes; leave verified reviews.
- **Tradesman Portal:** Manage public profile, hourly/fixed rates, service areas, services offered, and portfolio photos; respond to leads; submit quotes; track active jobs through completion.
- **Direct Messaging:** Per-conversation inbox (`MessagesController`) with attachment support.
- **Trust & Compliance:** Audit logging, user reports, and Philippine Republic Act No. 10173 (Data Privacy Act of 2012) notice and Terms of Service (`Home/Privacy`).

## Getting Started

1. **Prerequisites:** Install the [.NET 10 SDK](https://dotnet.microsoft.com/download) (or newer compatible SDK).
2. **Configure SMTP (Optional for email OTP delivery):**
   ```powershell
   cd TradeLink/TradeLink
   dotnet user-secrets set "Smtp:Host" "smtp.example.com"
   dotnet user-secrets set "Smtp:Port" "587"
   dotnet user-secrets set "Smtp:Username" "your-user"
   dotnet user-secrets set "Smtp:Password" "your-app-password"
   dotnet user-secrets set "Smtp:FromEmail" "no-reply@example.com"
   ```
3. **Run the application:**
   ```powershell
   dotnet run --project TradeLink/TradeLink/TradeLink.csproj
   ```
   `DbInitializer` applies pending EF Core SQLite migrations and seeds initial lookup/demo data on startup.

## Project Documentation

- [Sprint Schedule & Backlog](docs/SPRINT_SCHEDULE.md)
