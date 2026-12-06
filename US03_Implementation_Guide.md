# US-03 Implementation Guide: Dashboard, Tier Pricing, Family Members, Appliances Management, Settings & Logout

---

## 1. Architecture & Database Changes

### 1.1 Architectural Alignment (Clean Architecture)
US-03 follows the existing 4-layer Clean Architecture solution without introducing conflicting patterns:

- **`PowerSave.Domain`**: Entities (`ApplicationUser`, `UserAppliance`, `DashboardCalculationJob`, `DashboardSnapshot`, `UserNotification`) and Enums (`AccountRole`, `AppTheme`, `CalculationJobStatus`).
- **`PowerSave.Application`**: Interfaces (`ITierCalculationService`, `ICalculationJobQueue`, `IDashboardCalculationService`, `IDashboardQueryService`, `IFamilyMemberService`, `ISettingsService`, `IApplianceUnitManagementService`, updated `IAuthService`), DTOs (`Us03Dtos.cs`, updated `UserProfileResponseDto`), Services (`TierCalculationService`, `DashboardCalculationService`, `DashboardQueryService`, `FamilyMemberService`, `SettingsService`, `ApplianceUnitManagementService`, updated `AuthService` and US-02 onboarding services), Localization (`AuthErrorCode`, `AuthMessages`).
- **`PowerSave.Infrastructure`**: EF Core Entity Configurations (`ApplicationUserConfiguration`, `UserApplianceConfiguration`, `DashboardCalculationJobConfiguration`, `DashboardSnapshotConfiguration`, `UserNotificationConfiguration`), Background Worker & Channel Queue (`CalculationJobQueue`, `DashboardCalculationBackgroundService`), JWT Claim Generation (`JwtTokenService`), EF Core Migration (`20261206172344_AddUs03DashboardAndFamilyMembers`), and cleanup guard in `UnverifiedUserCleanupService`.
- **`Power Save` (API)**: Controllers (`DashboardController`, `FamilyMembersController`, `SettingsController`, updated `AuthController`, `AppliancesController`, `PersonalizationController`, `DevicesController`), Role Authorization Filter (`MainUserOnlyAttribute`), Claim Helpers (`ClaimsPrincipalExtensions`), and JWT SecurityStamp validation (`JwtBearerEvents.OnTokenValidated` in `Program.cs`).

---

### 1.2 Database Schema Changes (`20261206172344_AddUs03DashboardAndFamilyMembers`)

#### A. Modified Table: `Users` (`ApplicationUser`)
| Column | SQL Type | Nullable | Default | Purpose / Constraint |
|---|---|---|---|---|
| `PhoneNumber` | `nvarchar(15)` | `true` | `NULL` | Changed to nullable for `FamilyMember` accounts; filtered unique index `IX_Users_PhoneNumber` (`[PhoneNumber] IS NOT NULL`). |
| `Role` | `int` (`AccountRole`) | `false` | `1` (`MainUser`) | `1 = MainUser`, `2 = FamilyMember`. |
| `MainUserId` | `uniqueidentifier` | `true` | `NULL` | Self-referencing FK (`FK_Users_Users_MainUserId`, `ON DELETE NO ACTION / Restrict`) linking sub-account to `MainUser.Id`. Indexed (`IX_Users_MainUserId`). |
| `Theme` | `int` (`AppTheme`) | `false` | `1` (`Light`) | Per-account theme (`1 = Light`, `2 = Dark`). |
| `NotificationsEnabled` | `bit` | `false` | `1` (`true`) | Per-account notifications toggle. |
| `FullName` | `nvarchar(150)` | `true` | `NULL` | Optional display name shown in dashboard header. |
| `AvatarUrl` | `nvarchar(500)` | `true` | `NULL` | Optional profile image URL for dashboard header. |

#### B. Modified Table: `UserAppliances` (`UserAppliance`)
| Column | SQL Type | Nullable | Default | Purpose |
|---|---|---|---|---|
| `IsOn` | `bit` | `false` | `1` (`true`) | Unit power state toggled by `MainUser` or `FamilyMember` (triggers AC-2.6 recalculation). |
| `RecordedOperatingHours` | `float` | `true` | `NULL` | Actual user-recorded daily operating hours (`0..24`). Distinct from `DailyOperatingHours` (US-02 average estimate). When `NULL`, `IsUsageDataIncomplete = true` and unit/type shares return `null` (`"—%"`). |

#### C. New Table: `DashboardCalculationJobs`
| Column | SQL Type | Nullable | Purpose |
|---|---|---|---|
| `Id` | `uniqueidentifier` | `false` | Primary Key (`PK_DashboardCalculationJobs`). |
| `UserId` | `uniqueidentifier` | `false` | FK to `Users.Id` (`HomeOwnerId`, Cascade). Indexed with `CreatedAtUtc`. |
| `Status` | `int` | `false` | `Queued (0)`, `ReviewingHomeData (1)`, `CalculatingApplianceConsumption (2)`, `EstimatingBillAndTier (3)`, `Completed (4)`, `Failed (5)`. |
| `CurrentStep` | `nvarchar(100)` | `false` | Active step name matching `CalculationJobStatus`. |
| `ProgressPercentage` | `int` | `false` | `0` → `25` → `60` → `85` → `100`. |
| `ErrorMessage` | `nvarchar(500)` | `true` | Stores `"مقدرناش نجهز لوحتك، جرّب تاني. إجاباتك محفوظة."` on failure. |
| `AttemptCount` | `int` | `false` | Increments on `POST /api/dashboard/calculation-retry`. |
| `CreatedAtUtc` | `datetime2` | `false` | Job creation timestamp. |
| `StartedAtUtc` | `datetime2` | `true` | Execution start timestamp. |
| `CompletedAtUtc` | `datetime2` | `true` | Completion timestamp. |
| `LastUpdatedAtUtc` | `datetime2` | `false` | Last update timestamp. |

#### D. New Table: `DashboardSnapshots`
| Column | SQL Type | Nullable | Purpose |
|---|---|---|---|
| `Id` | `uniqueidentifier` | `false` | Primary Key (`PK_DashboardSnapshots`). |
| `UserId` | `uniqueidentifier` | `false` | FK to `Users.Id` (`HomeOwnerId`, Cascade). Unique composite index `(UserId, Year, Month)`. |
| `Year`, `Month` | `int` | `false` | Billing month and year. |
| `CycleStartDate`, `CycleEndDate` | `datetime2` | `false` | Billing cycle boundaries (`1st..end` for `Card`, payment day cycle for `Regular`). |
| `MeterType`, `BillPaymentDay` | `int` | `false` | Active meter settings snapshot. |
| `DailyAverageKwh` | `decimal(18,4)` | `false` | Daily kWh across active (`IsOn`) appliances. |
| `CurrentConsumedKwh`, `ExpectedConsumptionKwh` | `decimal(18,2)` | `false` | Accrued consumption to date and projected consumption until cycle end. |
| `CurrentBillEgp`, `ExpectedBillEgp` | `decimal(18,2)` | `false` | Official Egyptian tier bills (`decimal`). |
| `CurrentTierNumber`, `CurrentTierPricePerKwh`, `CurrentTierMinKwh`, `CurrentTierMaxKwh` | `int` / `decimal` | `Max` nullable | Active tier number (`1..7`), price/kWh, and tier boundaries. |
| `CurrentTierUsedPercentage`, `RemainingPercentageInTier`, `KwhLeftBeforeNextTier` | `decimal` | `false` | Current tier fill percentage, remaining percentage, and `TierMaxKwh - CurrentConsumedKwh`. |
| `ExpectedTierNumber` | `int` | `false` | Projected tier for `ExpectedConsumptionKwh`. |
| `HasHighConsumptionWarning`, `WarningCurrentTier`, `WarningNextTier`, `WarningKwhLeft`, `WarningDaysUntilCross`, `WarningMessage` | `bit` / `int?` / `decimal?` / `nvarchar(500)` | flags/message nullable | AC-3.2 warning metadata (triggered 2–3 days before crossing into Tier 3+). |
| `PrepaidNextResetDate`, `PrepaidLumpSumDifferenceEgp`, `PrepaidServiceFeeEgp` | `datetime2?` / `decimal?` | `true` | AC-3.3 prepaid card cycle reset date and jump deduction details. |
| `PreviousMonthConsumptionKwh`, `ComparisonPercentage`, `IsBetterPerformance` | `decimal?` / `bit` | nullable | AC-2.4 comparison vs last month and `"Better performance this month"` trigger. |
| `SavingTipText` | `nvarchar(500)` | `true` | AC-2.4 / AC-6.4 hook tip referencing top consuming appliance and target. |
| `TopAppliancesJson` | `nvarchar(max)` | `false` | JSON array of Top 5 consuming appliances (`TopApplianceDto`). |
| `CalculatedAtUtc`, `LastUpdatedAtUtc` | `datetime2` | `false` | Snapshot timestamps. |

#### E. New Table: `UserNotifications`
Stores generated alerts/events (such as the AC-3.2 high-consumption tier warning) scoped to `(UserId, BillingYear, BillingMonth, NotificationType)`.

---

### 1.3 `MainUser` vs `FamilyMember` Data Isolation & Immediate Revocation

1. **JWT Claims (`JwtTokenService`):** Every login issues a JWT containing:
   - `NameIdentifier` / `user_id`: The logged-in user's own `Id` (`MainUser.Id` or `FamilyMember.Id`).
   - `home_owner_id`: `user.MainUserId ?? user.Id` (points `FamilyMember` directly to their `MainUser.Id`).
   - `Role` (`ClaimTypes.Role` & `role`): `"MainUser"` or `"FamilyMember"`.
   - `AspNet.Identity.SecurityStamp`: Current user's `SecurityStamp`.
2. **Shared Home Data vs Individual Preferences:**
   - Dashboard reads, Appliance/Unit reads, `IsOn` toggles, and `RecordedOperatingHours` edits resolve `HomeOwnerId` (`User.GetHomeOwnerId()`) so members read and mutate the Main User's home data directly (`AC-4.3`, `AC-4.5`).
   - `SettingsController` (`Theme`, `NotificationsEnabled`), `GET /api/auth/me`, `POST /api/auth/logout`, and Dashboard Header preferences resolve `CurrentUserId` (`User.GetUserId()`) so member preferences remain strictly isolated (`AC-6.1`, `AC-6.2`).
3. **Server-Side Authorization Enforcement (`AC-4.4`, `AC-4.5`):**
   - `[MainUserOnly(MainUserLockScope.Screen)]` blocks `FamilyMember` on `FamilyMembersController` and Personalization `GET` screens with `403 Forbidden`: `"الشاشة دي للمستخدم الأساسي بس."`.
   - `[MainUserOnly(MainUserLockScope.Action)]` + service-layer guards block `FamilyMember` on unit delete, model updates (`UpdateUnitRequestDto.ModelId`), appliance creation/deletion, personalization writes, calculation retry, and catalog writes with `403 Forbidden`: `"التعديل ده للمستخدم الأساسي بس."`.
4. **Immediate Session Revocation (`AC-4.2`, `AC-6.3`):**
   - `JwtBearerEvents.OnTokenValidated` in `Program.cs` queries `Users` (`AsNoTracking()`) on every request to confirm the account still exists, `IsActive == true`, the JWT `AspNet.Identity.SecurityStamp` matches the database `SecurityStamp`, and any linked `MainUser` is active.
   - Deleting a family member (`DELETE /api/family-members/{id}`), resetting their password (`UpdateSecurityStampAsync`), or logging out (`POST /api/auth/logout` -> `UpdateSecurityStampAsync`) invalidates active JWTs immediately (`401 Unauthorized`).

---

## 2. Calculation & Background Job Flow

### 2.1 Official Egyptian Electricity Tier Formulas (`TierCalculationService`)
All calculations use `decimal` precision rounded to 2 decimal places (`MidpointRounding.AwayFromZero`):

| Tier | Range (kWh) | Rate (EGP/kWh) | Formula (`decimal`) | Jump Tier? |
|---|---|---|---|---|
| Tier 1 | `0 – 50` | `0.68` | `0.68m * kWh` | No |
| Tier 2 | `51 – 100` | `0.87` | `34.00m + 0.87m * (kWh - 50m)` | No |
| Tier 3 | `0 – 200` *(when > 100)* | `1.06` | `1.06m * kWh` | **Yes (from 0)** |
| Tier 4 | `201 – 350` | `1.74` | `212.00m + 1.74m * (kWh - 200m)` | No |
| Tier 5 | `351 – 650` | `2.18` | `473.00m + 2.18m * (kWh - 350m)` | No |
| Tier 6 | `0 – 1,000` *(when > 650)* | `2.35` | `2.35m * kWh` | **Yes (from 0)** |
| Tier 7 | `Over 1,000` *(from zero)* | `2.89` | `2.89m * kWh` | **Yes (from 0)** |

#### Verified Boundary Calculations
- `80 kWh` → Tier 2 = `60.10 EGP`
- `100 kWh` → Tier 2 = `77.50 EGP`
- `101 kWh` → Tier 3 (Jump) = `107.06 EGP`
- `130 kWh` → Tier 3 (Jump) = `137.80 EGP`
- `300 kWh` → Tier 4 = `386.00 EGP`
- `650 kWh` → Tier 5 = `1,127.00 EGP`
- `651 kWh` → Tier 6 (Jump) = `1,529.85 EGP`
- `1,001 kWh` → Tier 7 (Jump) = `2,892.89 EGP`

### 2.2 Prepaid (`MeterType.Card`) Cycle Reset & Jump Deductions (`AC-3.3`)
- **Monthly Reset:** `ResolveBillingCycle(MeterType.Card, ...)` sets `CycleStartDate` to the **1st of the month**, `CycleEndDate` to the end of the month, and `PrepaidNextResetDate` to the 1st of the next month (returning count and tier to Tier 1).
- **Lump-Sum Jump Difference + Customer Service Fees (`CalculatePrepaidJumpSummary`):**
  - Crossing `100 kWh` (Tier 2 → Tier 3): Lump-sum difference = `(1.06 * 100) - 77.50 = 28.50 EGP` + Tier 3 service fee (`6.00 EGP`) = `34.50 EGP`.
  - Crossing `650 kWh` (Tier 5 → Tier 6): Lump-sum difference = `(2.35 * 650) - 1127.00 = 400.50 EGP` + Tier 6 service fee (`25.00 EGP`) = `425.50 EGP`.
  - Crossing `1,000 kWh` (Tier 6 → Tier 7): Lump-sum difference = `(2.89 * 1000) - 2350.00 = 540.00 EGP` + Tier 7 service fee (`40.00 EGP`) = `580.00 EGP`.

### 2.3 Forecast & High-Consumption Warning (`AC-3.2`)
For each active unit (`IsOn == true`), daily kWh is `(Wattage * (RecordedOperatingHours ?? DailyOperatingHours)) / 1000m`.
- `CurrentConsumedKwh = DailyAverageKwh * daysElapsedInCycle`
- `ExpectedConsumptionKwh = DailyAverageKwh * totalCycleDays`
- `EvaluateTierCrossWarning` triggers when `ForecastTier >= 3`, `ForecastTier > CurrentTier`, and `EstimatedDaysToCross` (`Ceiling(KwhLeft / DailyBurnKwh)`) is within `0..3` days. It populates `HighConsumptionWarning` and upserts a `UserNotification` record naming `CurrentTier`, `NextTier`, and `KwhLeft`.

### 2.4 Background Queue (`AC-1.1`, `AC-1.2`) & Synchronous Updates (`AC-2.6`)
1. When US-02 finishes saving (`SaveMeterSetupAsync`, `SaveSavingTargetAsync`, `SkipStageAsync(MeterAndTarget)`, or `CompletePersonalizationAsync`), `DashboardCalculationService.TriggerBackgroundCalculationAsync` immediately creates a `DashboardCalculationJob` (`Queued`) and pushes its `Id` into `ICalculationJobQueue` (`Channel<Guid>`).
2. `DashboardCalculationBackgroundService` processes the job asynchronously in 3 persisted stages:
   - `ReviewingHomeData` (25%)
   - `CalculatingApplianceConsumption` (60%)
   - `EstimatingBillAndTier` (85%) → saves `DashboardSnapshot` → `Completed` (100%).
   - On failure: stores `Status = Failed` and `ErrorMessage = "مقدرناش نجهز لوحتك، جرّب تاني. إجاباتك محفوظة."`.
3. `GET /api/dashboard` loads the pre-computed `DashboardSnapshot` (`AsNoTracking()`) without recalculating.
4. Post-setup mutations (`PUT /api/appliances/units/{id}`, `DELETE /api/appliances/units/{id}`, `POST /api/appliances/*`, `POST /api/personalization/meter`, `POST /api/personalization/saving-target`) call `RecalculateCurrentCycleAsync` synchronously so the stored `DashboardSnapshot` updates atomically.

---

## 3. Complete API Reference

> **Common Header for Protected Endpoints:**
> `Authorization: Bearer <accessToken>`
> `Content-Type: application/json`

### Exact Arabic Error Messages Reference
| Scenario | Status Code | `errorCode` | `message` |
|---|---|---|---|
| Calculation Failed | `200` (in status payload) | — | `"مقدرناش نجهز لوحتك، جرّب تاني. إجاباتك محفوظة."` |
| Estimate Disclaimer | `200` (always in dashboard) | — | `"الأرقام والأسعار تقديرية وليست فاتورة رسمية."` |
| Username Already Used (Family) | `409 Conflict` | `DuplicateUsername` | `"اسم المستخدم ده مستخدم قبل كده، اختار اسم تاني."` |
| Wrong Username or Password | `401 Unauthorized` | `InvalidCredentials` | `"اسم المستخدم أو كلمة المرور غلط."` |
| Locked Screen (Family Member) | `403 Forbidden` | `ForbiddenMainUserScreen` | `"الشاشة دي للمستخدم الأساسي بس."` |
| Edit Not Allowed (Family Member) | `403 Forbidden` | `ForbiddenMainUserAction` | `"التعديل ده للمستخدم الأساسي بس."` |

---

### 3.1 Authentication & Logout (`AuthController`)

#### 1. `POST /api/auth/login`
- **Role:** Public (`AllowAnonymous`) — supports both `MainUser` (username or phone) and `FamilyMember` (username + password directly).
- **Request Body:**
```json
{
  "identifier": "MemberAhmed",
  "password": "StrongPassword123!"
}
```
- **200 OK Response:**
```json
{
  "success": true,
  "message": "تم تسجيل الدخول بنجاح.",
  "data": {
    "accessToken": "eyJhbGciOiJIUzI1NiIs...",
    "expiresInSeconds": 3600,
    "tokenType": "Bearer",
    "user": {
      "id": "b6d9f1c2-3e4a-4b1e-9b8b-2d4f0190c111",
      "username": "MemberAhmed",
      "phoneNumber": "",
      "isPhoneVerified": false,
      "isActive": true,
      "createdAtUtc": "2026-12-06T12:00:00Z",
      "role": "FamilyMember",
      "mainUserId": "a1b2c3d4-1111-2222-3333-444455556666",
      "homeOwnerId": "a1b2c3d4-1111-2222-3333-444455556666",
      "theme": "Light",
      "notificationsEnabled": true,
      "fullName": "Ahmed",
      "avatarUrl": null
    }
  }
}
```
- **Errors:**
  - `400 BadRequest`: `RequiredFieldMissing`
  - `401 Unauthorized`: `{ "success": false, "message": "اسم المستخدم أو كلمة المرور غلط.", "errorCode": "InvalidCredentials" }`
  - `403 Forbidden`: `AccountPhoneUnverified` / `AccountInactive`

#### 2. `POST /api/auth/logout`
- **Role:** Both (`MainUser` & `FamilyMember`). Immediately rotates `SecurityStamp` so the current JWT fails with `401` on any future call.
- **200 OK Response:**
```json
{
  "success": true,
  "message": "تم تسجيل الخروج بنجاح.",
  "data": null
}
```
- **Errors:** `401 Unauthorized`, `404 NotFound`

#### 3. `GET /api/auth/me`
- **Role:** Both (`MainUser` & `FamilyMember`).
- **200 OK Response:** Returns `ApiResponse<UserProfileResponseDto>` with `role`, `homeOwnerId`, `mainUserId`, `theme`, `notificationsEnabled`.
- **Errors:** `401 Unauthorized`, `404 NotFound`

---

### 3.2 Calculation Status & Dashboard (`DashboardController`)

#### 4. `GET /api/dashboard/calculation-status`
- **Role:** Both (`MainUser` & `FamilyMember` — reads `HomeOwnerId` job status without triggering calculation).
- **200 OK Response:**
```json
{
  "success": true,
  "message": "",
  "data": {
    "jobId": "c1f3b210-1234-4567-89ab-cdef01234567",
    "status": 4,
    "statusName": "Completed",
    "currentStep": "Completed",
    "progressPercentage": 100,
    "errorMessage": null,
    "isReady": true,
    "isFailed": false,
    "attemptCount": 1,
    "createdAtUtc": "2026-12-06T12:00:00Z",
    "completedAtUtc": "2026-12-06T12:00:01Z",
    "steps": [
      { "stepKey": "ReviewingHomeData", "titleAr": "مراجعة بيانات المنزل والروتين", "titleEn": "Reviewing home data", "status": "Completed", "isCompleted": true },
      { "stepKey": "CalculatingApplianceConsumption", "titleAr": "حساب استهلاك الأجهزة", "titleEn": "Calculating appliance consumption", "status": "Completed", "isCompleted": true },
      { "stepKey": "EstimatingBillAndTier", "titleAr": "تقدير الفاتورة والشريحة", "titleEn": "Estimating bill and tier", "status": "Completed", "isCompleted": true }
    ]
  }
}
```
- **Failed State Payload (`status: 5`):** `errorMessage` contains `"مقدرناش نجهز لوحتك، جرّب تاني. إجاباتك محفوظة."`, `isFailed: true`.
- **Errors:** `401 Unauthorized`

#### 5. `POST /api/dashboard/calculation-retry`
- **Role:** `MainUser` only.
- **200 OK Response:** Same shape as `CalculationStatusResponseDto` with `statusName: "Queued"` and incremented `attemptCount`.
- **Errors:**
  - `401 Unauthorized`
  - `403 Forbidden`: `{ "success": false, "message": "التعديل ده للمستخدم الأساسي بس.", "errorCode": "ForbiddenMainUserAction" }`

#### 6. `GET /api/dashboard`
- **Role:** Both (`MainUser` & `FamilyMember`). Reads pre-computed `DashboardSnapshot` for `HomeOwnerId` combined with the logged-in user's individual `Header` & `Notifications`.
- **Query Params:** `?month=12&year=2026` (both optional; default to current UTC month/year).
- **200 OK Response:**
```json
{
  "success": true,
  "message": "",
  "data": {
    "header": {
      "userId": "b6d9f1c2-...",
      "homeOwnerId": "a1b2c3d4-...",
      "username": "MemberAhmed",
      "displayName": "Ahmed",
      "avatarUrl": null,
      "role": "FamilyMember",
      "theme": "Dark",
      "notificationsEnabled": true,
      "unreadNotificationsCount": 1
    },
    "summary": {
      "year": 2026,
      "month": 12,
      "cycleStartDate": "2026-12-01T00:00:00Z",
      "cycleEndDate": "2026-12-31T23:59:59Z",
      "meterType": 2,
      "billPaymentDay": 1,
      "dailyAverageKwh": 6.0,
      "currentConsumedKwh": 80.0,
      "expectedConsumptionKwh": 130.0,
      "currentBillEgp": 60.10,
      "expectedBillEgp": 137.80
    },
    "tierInfo": {
      "currentTierNumber": 2,
      "currentTierNameAr": "الشريحة الثانية",
      "currentTierNameEn": "Tier 2",
      "currentTierPricePerKwh": 0.87,
      "tierMinKwh": 51.0,
      "tierMaxKwh": 100.0,
      "usedPercentageInTier": 60.0,
      "remainingPercentageInTier": 40.0,
      "kwhLeftBeforeNextTier": 20.0,
      "expectedTierNumber": 3,
      "tiers": [ ... ]
    },
    "topAppliances": [
      {
        "userApplianceId": "99999999-...",
        "applianceName": "تكييف",
        "unitLabel": "تكييف 1",
        "monthlyKwh": 120.0,
        "sharePercentage": 64.52
      }
    ],
    "comparison": {
      "previousMonthConsumptionKwh": 200.0,
      "currentExpectedConsumptionKwh": 130.0,
      "percentageChange": -35.0,
      "directionLabel": "35% lower",
      "isBetterPerformance": true,
      "badgeText": "Better performance this month",
      "savingTip": "أعلى جهاز استهلاكاً هو تكييف بنسبة 64.5% من استهلاكك المتوقع."
    },
    "highConsumptionWarning": {
      "hasWarning": true,
      "currentTier": 2,
      "nextTier": 3,
      "kwhLeft": 20.0,
      "estimatedDaysToCross": 2,
      "warningMessage": "تنبيه استهلاك مرتفع: أنت حالياً في الشريحة الثانية (الشريحة 2)، ومتبقي 20 كيلووات ساعة قبل الانتقال إلى الشريحة الثالثة (الشريحة 3) خلال 2 أيام."
    },
    "prepaidMeterDetails": {
      "nextResetDate": "2027-01-01T00:00:00Z",
      "daysUntilReset": 26,
      "lumpSumTierDifferenceEgp": 28.50,
      "serviceFeeEgp": 6.00,
      "totalJumpDeductionEgp": 34.50
    },
    "notifications": [],
    "estimateNote": "الأرقام والأسعار تقديرية وليست فاتورة رسمية.",
    "calculatedAtUtc": "2026-12-06T12:00:01Z",
    "isFromPrecomputedSnapshot": true
  }
}
```
- **Errors:** `400 BadRequest` (invalid month/year), `401 Unauthorized`, `404 NotFound`

#### 7. `GET /api/dashboard/tier-rates`
- **Role:** Both (`MainUser` & `FamilyMember`). Returns all 7 official tariff tiers (`AllTiers`).

---

### 3.3 Family Members (`FamilyMembersController`)
> **All endpoints require `MainUser`. A `FamilyMember` always receives `403 Forbidden`: `"الشاشة دي للمستخدم الأساسي بس."`**

#### 8. `GET /api/family-members`
- **Role:** `MainUser` only.
- **200 OK Response:** `ApiResponse<List<FamilyMemberResponseDto>>`.

#### 9. `POST /api/family-members`
- **Role:** `MainUser` only.
- **Request Body:**
```json
{
  "username": "SaraHome1",
  "password": "StrongPassword123!",
  "fullName": "Sara"
}
```
- **201 Created Response:**
```json
{
  "success": true,
  "message": "تم إضافة عضو الأسرة بنجاح.",
  "data": {
    "id": "b6d9f1c2-...",
    "username": "SaraHome1",
    "fullName": "Sara",
    "role": "FamilyMember",
    "mainUserId": "a1b2c3d4-...",
    "isActive": true,
    "theme": "Light",
    "notificationsEnabled": true,
    "createdAtUtc": "2026-12-06T12:00:00Z",
    "lastLoginAtUtc": null
  }
}
```
- **Errors:**
  - `400 BadRequest` (username/password policy violation)
  - `403 Forbidden`: `"الشاشة دي للمستخدم الأساسي بس."`
  - `409 Conflict`: `{ "success": false, "message": "اسم المستخدم ده مستخدم قبل كده، اختار اسم تاني.", "errorCode": "DuplicateUsername" }`

#### 10. `PUT /api/family-members/{memberId}/password`
- **Role:** `MainUser` only.
- **Request Body:**
```json
{
  "newPassword": "UpdatedPassword456!"
}
```
- **200 OK Response:** `{ "success": true, "message": "تم تحديث كلمة مرور عضو الأسرة بنجاح." }`
- **Errors:** `400 BadRequest`, `403 Forbidden`, `404 NotFound` (`FamilyMemberNotFound`)

#### 11. `DELETE /api/family-members/{memberId}`
- **Role:** `MainUser` only. Deletes member and invalidates active JWTs immediately.
- **200 OK Response:** `{ "success": true, "message": "تم حذف عضو الأسرة وإنهاء جميع جلساته بنجاح." }`
- **Errors:** `403 Forbidden`, `404 NotFound`

---

### 3.4 Appliances & Units Management (`AppliancesController`)

#### 12. `GET /api/appliances/summary`
- **Role:** Both (`MainUser` & `FamilyMember` — reads `HomeOwnerId` appliances).
- **200 OK Response:**
```json
{
  "success": true,
  "message": "",
  "data": {
    "totalRegisteredAppliancesCount": 3,
    "canAddAppliance": true,
    "applianceTypes": [
      {
        "typeKey": "d4e5f6a7-...",
        "applianceCatalogId": "d4e5f6a7-...",
        "nameAr": "تكييف 1.5 حصان",
        "nameEn": "AC 1.5 HP",
        "unitCount": 2,
        "consumptionSharePercentage": null,
        "hasIncompleteUsageData": true
      }
    ]
  }
}
```

#### 13. `GET /api/appliances/types/{typeKey}/units`
- **Role:** Both (`MainUser` & `FamilyMember`). `typeKey` is the `ApplianceCatalogId` GUID or URL-encoded `custom:{CustomName}`.
- **200 OK Response:**
```json
{
  "success": true,
  "message": "",
  "data": {
    "typeKey": "d4e5f6a7-...",
    "nameAr": "تكييف 1.5 حصان",
    "nameEn": "AC 1.5 HP",
    "units": [
      {
        "unitId": "e1112222-...",
        "applianceCatalogId": "d4e5f6a7-...",
        "typeKey": "d4e5f6a7-...",
        "unitLabel": "تكييف 1.5 حصان 1",
        "sequenceNumber": 1,
        "modelId": null,
        "modelName": "Not registered",
        "modelBrand": null,
        "modelNameOrNumber": null,
        "isModelRegistered": false,
        "averageDailyHours": 8.0,
        "recordedOperatingHours": null,
        "isOn": true,
        "wattage": 1200.0,
        "isWattageEstimated": true,
        "consumptionSharePercentage": null,
        "isUsageDataIncomplete": true,
        "canEditModel": true,
        "canDeleteUnit": true
      }
    ]
  }
}
```
- **Errors:** `401 Unauthorized`, `404 NotFound`

#### 14. `PUT /api/appliances/units/{unitId}`
- **Role:** Both (`MainUser` can update `modelId`, `isOn`, `recordedOperatingHours`; `FamilyMember` can **only** update `isOn` and `recordedOperatingHours`). Triggers synchronous AC-2.6 recalculation.
- **Request Body:**
```json
{
  "modelId": null,
  "isOn": true,
  "recordedOperatingHours": 5.5
}
```
- **200 OK Response:** Updated `ApplianceUnitDetailDto`.
- **Errors:**
  - `400 BadRequest` (`InvalidOperatingHours`: hours not in `0..24`)
  - `403 Forbidden`: `{ "success": false, "message": "التعديل ده للمستخدم الأساسي بس.", "errorCode": "ForbiddenMainUserAction" }` (when `FamilyMember` sends `modelId`)
  - `404 NotFound`

#### 15. `DELETE /api/appliances/units/{unitId}`
- **Role:** `MainUser` only. Deletes unit, synchronously recalculates dashboard, and returns `nextUnitId` or `typeRemoved: true` if it was the last unit of that type.
- **200 OK Response:**
```json
{
  "success": true,
  "message": "تم حذف الوحدة بنجاح.",
  "data": {
    "deletedUnitId": "e1112222-...",
    "nextUnitId": "e2223333-...",
    "typeRemoved": false,
    "remainingUnitsInTypeCount": 1,
    "message": "تم حذف الوحدة بنجاح."
  }
}
```
- **Errors:** `401 Unauthorized`, `403 Forbidden` (`"التعديل ده للمستخدم الأساسي بس."`), `404 NotFound`

*(Locked US-02/Admin Routes for `FamilyMember`: `POST /api/appliances/selections`, `POST /api/appliances/custom`, `DELETE /api/appliances/{userApplianceId}`, `DELETE /api/appliances/all`, `POST /api/appliances/models/selections`, and `POST /api/personalization/*` all return `403 Forbidden` with `"التعديل ده للمستخدم الأساسي بس."`; `GET /api/personalization/*` returns `403 Forbidden` with `"الشاشة دي للمستخدم الأساسي بس."`; `POST/PUT/DELETE /api/devices/*` require Identity `"Admin"` role via `[Authorize(Roles = "Admin")]`.)*

---

### 3.5 Settings (`SettingsController`)
> **All endpoints apply strictly to the currently logged-in account (`CurrentUserId`), keeping `MainUser` and each `FamilyMember` isolated (`AC-6.1`, `AC-6.2`).**

#### 16. `GET /api/settings`
- **Role:** Both (`MainUser` & `FamilyMember`).
- **200 OK Response:**
```json
{
  "success": true,
  "message": "",
  "data": {
    "userId": "b6d9f1c2-...",
    "username": "MemberAhmed",
    "role": "FamilyMember",
    "theme": 1,
    "themeName": "Light",
    "notificationsEnabled": true
  }
}
```

#### 17. `PUT /api/settings/theme`
- **Role:** Both.
- **Request Body:** `{ "theme": 2 }` (`1 = Light`, `2 = Dark`)
- **200 OK Response:** Updated `UserSettingsResponseDto` (`themeName: "Dark"`).
- **Errors:** `400 BadRequest`, `401 Unauthorized`

#### 18. `PUT /api/settings/notifications`
- **Role:** Both.
- **Request Body:** `{ "notificationsEnabled": false }`
- **200 OK Response:** Updated `UserSettingsResponseDto`.
- **Errors:** `401 Unauthorized`, `404 NotFound`
