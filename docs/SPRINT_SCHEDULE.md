# TradeLink (Project Hail Mary) — 4-Sprint Agile Schedule & Backlog

**Project Window:** November 27 – December 14, 2026 (18 days across 4 Sprints)  
**Repository:** `Azenji-23/Project_Hail_Mary`  
**Stack:** .NET 10 (`net10.0`) ASP.NET Core MVC, Entity Framework Core SQLite, Cookie Auth + SMTP OTP, Bootstrap 5 & jQuery

---

## Sprint Roadmap

```mermaid
flowchart LR
    S1["Sprint 1: Foundation & DB (Nov 27 - Dec 1)"] --> S2["Sprint 2: Auth & OTP UI (Dec 2 - Dec 5)"]
    S2 --> S3["Sprint 3: Portals, Messaging & RA 10173 (Dec 6 - Dec 10)"]
    S3 --> S4["Sprint 4: Hardening & UX Polish (Dec 11 - Dec 14)"]
```

---

## Team Roster & Scrum Ownership

| Contributor | GitHub Handle | Primary Ownership |
| --- | --- | --- |
| **Seanjohn9** | `@Seanjohn9` | Solution architecture, project scaffolding, Bootstrap/layout foundation, lookup & messaging models, guest browsing, customer request flows, and documentation |
| **Azenji** | `@Azenji-23` | EF Core SQLite schema & migrations, domain entities, `DbInitializer`, SMTP `OtpDeliveryService`, `JobLifecycleHelper`, cookie auth middleware, and controller business logic |
| **KALinga-1** | `@KALinga-1` | Client assets & validation scripts, Razor views, authentication & OTP UI/UX, branding, R.A. 10173 Privacy/TOS page, customer/tradesman portals, and design system CSS/JS |

---

## Sprint 1 — Project Setup, Architecture & Database 1.0
**Dates:** November 27 – December 1, 2026 (5 days) | **Planned / Completed:** 21 / 21 SP  
**Sprint Goal:** Establish the ASP.NET Core MVC (.NET 10) solution structure, client-side libraries, full domain model, and initial EF Core SQLite migration.  
**Ceremonies:** Sprint Planning (Nov 27), Mid-Sprint Schema Check-in (Nov 29), Sprint Review & DB Migration Demo (Dec 1).

| Story ID | User Story | Owner | SP | Deliverables & Files | Acceptance Criteria | Status |
| --- | --- | --- | --- | --- | --- | --- |
| `TL-101` | Initialize repository, Visual Studio/SQLite `.gitignore`, and `.NET 10` MVC solution scaffold | `Seanjohn9` | 3 | `.gitignore`, `TradeLink.slnx`, `TradeLink.csproj`, `Program.cs`, `launchSettings.json`, `appsettings*.json` | Solution builds cleanly; `bin/`, `obj/`, `*.db*`, and `**/wwwroot/uploads/` are ignored | Done |
| `TL-102` | Bundle Bootstrap 5, jQuery, jQuery Validation, favicon, and base `_Layout.cshtml` shell | `KALinga-1` | 3 | `wwwroot/lib/*`, `wwwroot/favicon.ico`, `Views/Shared/_Layout.cshtml`, `_ViewImports.cshtml`, `_ViewStart.cshtml`, `Error.cshtml` | Base MVC layout renders responsive Bootstrap navbar and client validation scripts | Done |
| `TL-103` | Define core domain enums and lookup tables for cities and trades | `Azenji` | 3 | `Models/Enums/*.cs` (7 enums), `Models/Lookups/City.cs`, `Models/Lookups/Trade.cs` | Strongly typed enums (`UserRole`, `Availability`, `RateType`, `JobStatus`, `QuoteStatus`, `RecipientResponse`, `ReportStatus`) compile cleanly | Done |
| `TL-104` | Model Account, Tradesman, Job, Messaging, and Trust/Audit entities | `Azenji` | 6 | `Models/Accounts/*`, `Models/Tradesmen/*`, `Models/Jobs/*`, `Models/Messaging/*`, `Models/Trust/*` | All foreign keys, navigation properties, and domain constraints modeled across 18 entity classes | Done |
| `TL-105` | Implement `AppDbContext`, initial `SeedData`, and EF Core SQLite `InitialCreate` migration | `Azenji` | 6 | `Data/AppDbContext.cs`, `Data/SeedData.cs`, `Migrations/20261129074953_InitialCreate*.cs`, `AppDbContextModelSnapshot.cs` | SQLite database creates all tables, unique indexes, and default lookup seed data | Done |

---

## Sprint 2 — Authentication, OTP Verification UI & Branding
**Dates:** December 2 – December 5, 2026 (4 days) | **Planned / Completed:** 16 / 16 SP  
**Sprint Goal:** Deliver cookie-based user authentication, registration with role selection, OTP verification UI, branding assets, and the public About page.  
**Ceremonies:** Sprint Planning (Dec 2), Auth & UI Walkthrough (Dec 4), Sprint Review (Dec 5).

| Story ID | User Story | Owner | SP | Deliverables & Files | Acceptance Criteria | Status |
| --- | --- | --- | --- | --- | --- | --- |
| `TL-201` | Design TradeLink brand logo and dedicated `_AuthLayout.cshtml` shell | `KALinga-1` | 3 | `wwwroot/css/Images/Logo.png`, `Views/Shared/_AuthLayout.cshtml` | Auth pages render centered branded card layout independent of main portal chrome | Done |
| `TL-202` | Configure Cookie Authentication middleware and `AuthViewModels` | `Azenji` | 3 | `Program.cs`, `Models/Accounts/AuthViewModels.cs` | Unauthenticated protected requests redirect to `/Account/Login`; login/signup/OTP models validate inputs | Done |
| `TL-203` | Implement `AccountController` login, registration, and OTP verification handlers | `KALinga-1` | 5 | `Controllers/AccountController.cs` | Users can register as Customer or Tradesman, verify OTP, and sign in with cookie session | Done |
| `TL-204` | Build `Login`, `SignUp`, and `Otp` Razor views with `auth.css` and `auth.js` | `KALinga-1` | 3 | `Views/Account/Login.cshtml`, `SignUp.cshtml`, `Otp.cshtml`, `wwwroot/css/auth.css`, `wwwroot/js/auth.js` | Forms display inline validation errors and OTP digit entry works smoothly | Done |
| `TL-205` | Update `HomeController` routing, add `About` page, and wire navbar auth links | `Seanjohn9` | 2 | `Models/Accounts/HomeController.cs`, `Views/Home/About.cshtml`, `Views/Shared/_Layout.cshtml` | Main navigation links Home, About, Login, and Sign Up cleanly | Done |

---

## Sprint 3 — Core Services, Dual-Role Marketplace, Messaging & R.A. 10173
**Dates:** December 6 – December 10, 2026 (5 days) | **Planned / Completed:** 34 / 34 SP  
**Sprint Goal:** Complete end-to-end Customer and Tradesman marketplaces, dual-role switching, SMTP OTP delivery, direct messaging, Guest mode, and R.A. 10173 Data Privacy compliance.  
**Ceremonies:** Sprint Planning (Dec 6), Marketplace Integration Check-in (Dec 8), End-to-End Sprint Review (Dec 10).

| Story ID | User Story | Owner | SP | Deliverables & Files | Acceptance Criteria | Status |
| --- | --- | --- | --- | --- | --- | --- |
| `TL-301` | Implement `DbInitializer`, `JobLifecycleHelper`, and SMTP `OtpDeliveryService` | `Azenji` | 6 | `Data/DbInitializer.cs`, `Services/OtpDeliveryService.cs`, `Services/JobLifecycleHelper.cs`, `appsettings.json` | Startup migrates & seeds demo accounts; SMTP delivers OTPs via User Secrets; job transitions & uploads are validated | Done |
| `TL-302` | Add password recovery, `AccessDenied`, and dual-role switching in `AccountController` | `Azenji` | 5 | `Controllers/AccountController.cs`, `ForgotPassword.cshtml`, `ResetPassword.cshtml`, `AccessDenied.cshtml` | Dual-role users can switch between Customer and Tradesman roles; password reset validates OTP before updating credentials | Done |
| `TL-303` | Build `NavUserViewComponent`, upgraded `_Layout`, Guest browsing mode, and R.A. 10173 Privacy/TOS | `Seanjohn9` / `KALinga-1` | 5 | `Components/NavUserViewComponent.cs`, `Views/Shared/Components/NavUser/Default.cshtml`, `Views/Home/Index.cshtml`, `Views/Home/Privacy.cshtml` | Guests can browse showcase; authenticated navbar shows active role & notifications; Privacy page covers R.A. 10173 & TOS | Done |
| `TL-304` | Implement Customer Portal (search/filter tradesmen, job requests, quotes, reviews, favorites) | `Azenji` / `Seanjohn9` | 8 | `Controllers/CustomerController.cs`, `CustomerViewModels.cs`, `Views/Customer/*.cshtml` | Customers can browse/filter tradesmen, dispatch job requests with photos, accept quotes, favorite pros, and submit reviews | Done |
| `TL-305` | Implement Tradesman Portal (dashboard, incoming leads, quote builder, active jobs, profile/portfolio) | `Azenji` / `KALinga-1` | 6 | `Controllers/TradesmanController.cs`, `TradesmanViewModels.cs`, `Views/Tradesman/*.cshtml` | Tradesmen can respond to leads, submit quotes, update job completion status, and manage services, areas, & portfolio photos | Done |
| `TL-306` | Implement Direct Messaging inbox with attachments and full marketplace design system | `Seanjohn9` / `KALinga-1` | 4 | `Controllers/MessagesController.cs`, `MessagingViewModels.cs`, `Views/Messages/Index.cshtml`, `wwwroot/css/site.css`, `wwwroot/js/site.js` | Customers and tradesmen exchange messages and attachments per conversation inside responsive UI | Done |

---

## Sprint 4 — Stabilization, Validation Hardening, UX Polish & Release Docs
**Dates:** December 11 – December 14, 2026 (4 days) | **Planned / Completed:** 13 / 13 SP  
**Sprint Goal:** Harden edge-case validation across authentication and job lifecycle workflows, polish UI feedback, and finalize project documentation.  
**Ceremonies:** Sprint Planning (Dec 11), QA Bug Triage (Dec 12), Final Release Retrospective & Sign-off (Dec 14).

| Story ID | User Story | Owner | SP | Deliverables & Files | Acceptance Criteria | Status |
| --- | --- | --- | --- | --- | --- | --- |
| `TL-401` | Harden `AccountController` OTP resend cooldowns, session guards, and guest/startup handling | `Azenji` | 4 | `Controllers/AccountController.cs`, `Models/Accounts/HomeController.cs`, `Program.cs` | OTP resend enforces cooldowns; role/session edge cases handle expired or guest states safely | Done |
| `TL-402` | Enhance `CustomerController` and `TradesmanController` request validation and status guards | `Azenji` | 4 | `Controllers/CustomerController.cs`, `Controllers/TradesmanController.cs` | Invalid state transitions, missing fields, and unauthorized job/quote actions are blocked cleanly | Done |
| `TL-403` | Polish OTP countdown, Reset Password feedback, Customer/Tradesman cards, modals, and `site.js` | `KALinga-1` / `Seanjohn9` | 3 | `Views/Account/Otp.cshtml`, `ResetPassword.cshtml`, `Views/Customer/*.cshtml`, `Views/Tradesman/*.cshtml`, `auth.css`, `site.css`, `site.js` | Interactive timers, status badges, and modal confirmations render consistently across viewports | Done |
| `TL-404` | Finalize `README.md` setup guide and comprehensive `docs/SPRINT_SCHEDULE.md` | `Seanjohn9` / `Azenji` | 2 | `README.md`, `docs/SPRINT_SCHEDULE.md` | Clean `dotnet build` (`0 Warnings, 0 Errors`) and complete onboarding/sprint documentation | Done |

---

## Velocity & Contribution Summary

| Sprint | Date Window | Planned SP | Completed SP | Completion Rate | Primary Focus |
| --- | --- | --- | --- | --- | --- |
| **Sprint 1** | Nov 27 – Dec 1, 2026 | 21 | 21 | 100% | Solution scaffold, static libs, domain model, EF Core SQLite |
| **Sprint 2** | Dec 2 – Dec 5, 2026 | 16 | 16 | 100% | Cookie auth, `AccountController`, Login/SignUp/OTP UI, branding |
| **Sprint 3** | Dec 6 – Dec 10, 2026 | 34 | 34 | 100% | SMTP OTP, dual-role switching, Customer/Tradesman portals, Messaging, R.A. 10173 |
| **Sprint 4** | Dec 11 – Dec 14, 2026 | 13 | 13 | 100% | Validation hardening, cooldowns, UX polish, documentation |
| **Total** | **Nov 27 – Dec 14, 2026** | **84** | **84** | **100%** | **All 4 Sprints Delivered** |
