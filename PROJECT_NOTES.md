# Local Gym Manager - Project Notes

This document records what has been done so far so the project can be continued later without guessing.

## Project Goal

Build a Windows desktop app for a local gym using .NET MAUI. The app is intended to run on one PC at the gym and manage members, subscriptions, attendance, plans, plan types, trainers, and settings.

## Current Solution Structure

- Solution: `GymSystem.sln`
- Core project: `GymManager.Core/GymManager.Core.csproj`
- Business project: `GymManager.Business/GymManager.Business.csproj`
- MAUI view project: `GymManager/GymManager.MauiView.csproj`
- Target SDK: `.NET 8`, pinned by `global.json` to `8.0.300`
- MAUI target framework: `net8.0-windows10.0.19041.0`
- App title: `إدارة الجيم`
- Local database: SQLite file `gym-manager.db` at `FileSystem.AppDataDirectory`

The MAUI project file is named `GymManager.MauiView.csproj`. The physical folder is still `GymManager` because the folder rename was blocked while the project was open/locked by another process. The project name and architecture are already correct.

## Architecture Rules

The solution is split into three layers:

```text
GymManager.MauiView -> GymManager.Business -> GymManager.Core
```

### `GymManager.Core`
Holds database-shaped models and enums only. Does not reference Business or MAUI.

**Models:**
- `Models/Member.cs` — Id, FullName, PhoneNumber, DateOfBirth?, CreatedAt (height/weight moved to separate MemberMeasurements table)
- `Models/MemberMeasurement.cs` — Id, MemberId, Height, Weight, CreatedAt (track height/weight history over time)
- `Models/PlanType.cs` — Id, Name, Status (Active/NotActive), CreatedAt
- `Models/Plan.cs` — Id, Name, Description, Price, Period, PlanTypeId, Status (Active/NotActive), CreatedAt
- `Models/Trainer.cs` — Id, Name, Members (csv), Experiences (csv), Courses (csv), YearsOfExperience, StartAt, Status, ActiveAt, SalaryPerMonth, SalaryPerMember, SalaryType, PlanTypeId (required int), CreatedAt
- `Models/Subscription.cs` — Id, MemberId, PlanId, TrainerId?, Price, CreatedAt, ActivatedAt, FinishedDate, Status
- `Models/Attendance.cs` — Id, MemberId, MemberName, AttendDateTime, AttendDay, AttendMonth, AttendYear, PlayType, Status, SubscriptionId?

**Enums:**
- `Enums/MembershipPlan.cs`
- `Enums/MembershipStatus.cs`
- `Enums/SubscriptionStatus.cs` — Active=1, AboutToFinish=2, Finished=3
- `Enums/PlanTypeStatus.cs` — Active=1, NotActive=2
- `Enums/PlanStatus.cs` — Active=1, NotActive=2 (also contains `Period` enum: Daily=1, Monthly=2, Quarter=3, Year=4)
- `Enums/TrainerStatus.cs` — Active=1, NotActive=2
- `Enums/SalaryType.cs` — Monthly=1, PerMember=2, MonthlyPlusPerMember=3

### `GymManager.Business`
Holds application logic and SQLite data access. References `GymManager.Core`. Does not reference MAUI.

**Services (all use `Microsoft.Data.Sqlite` 8.0.0 with hardcoded DB path):**
- `Services/MemberDirectoryService.cs` — Member CRUD (add + edit + update), search, dashboard summary, measurement history (add/list), ClearAllData(), creates Subscriptions + MemberMeasurements tables, migration drops old Member columns (Plan, StartDate, EndDate, etc.) + adds DateOfBirth column
- `Services/SubscriptionService.cs` — Create subscription (with dynamic FinishedDate from Plan.Period), reactivate, search (by member name/id, plan type, trainer, plan), member subscriptions, delegates to PlanService/TrainerService/PlanTypeService for cascading lookups
- `Services/AttendanceService.cs` — Check-in (with SubscriptionId), today/month counts, member attendance history with date filters, search by member ID
- `Services/PlanTypeService.cs` — CRUD, status toggle, delete, GetPlanTypeById()
- `Services/PlanService.cs` — CRUD, status toggle, delete, GetPlanDetails() with trainer/member counts (via Subscriptions subquery), Period migration
- `Services/TrainerService.cs` — CRUD, salary calculation (Monthly/PerMember/MonthlyPlusPerMember), status toggle, AssignMemberToTrainer(), FormatList(), GetTrainersByPlanTypeId(), PlanTypeId migration

**Business DTOs:**
- `Models/AddMemberRequest.cs` — FullName, PhoneNumber, DateOfBirth? (height/weight removed — added via measurements separately)
- `Models/MemberListItem.cs` — Includes Plan/Status from latest subscription (joined via MAX(Id) subquery)
- `Models/MemberDetails.cs` — Name, Phone, DateOfBirthText, AgeText, CurrentHeightText, CurrentWeightText, CreatedAtText (height/weight come from latest MemberMeasurement)
- `Models/MemberMeasurementListItem.cs` — HeightText, WeightText, Date (for history list)
- `Models/AddSubscriptionRequest.cs` — MemberId, PlanId, ActivatedAt, TrainerId?
- `Models/SubscriptionListItem.cs` — Status (calculated dynamically), HasAttendedToday, CanCheckIn, CanReactivate
- `Models/SubscriptionDetails.cs`
- `Models/AddPlanTypeRequest.cs`, `Models/PlanTypeListItem.cs`
- `Models/AddPlanRequest.cs`, `Models/UpdatePlanRequest.cs`
- `Models/PlanListItem.cs` — includes TrainerCount (from Trainers via PlanTypeId), MemberCount (from Subscriptions via latest per member)
- `Models/PlanDetails.cs`
- `Models/AddTrainerRequest.cs` — includes PlanTypeId (required int), Experiences, Courses
- `Models/TrainerListItem.cs` — includes PlanTypeId, PlanTypeName
- `Models/TrainerDetails.cs` — includes PlanTypeName, MembersCountText
- `Models/DashboardSummary.cs` — ActiveSubscriptions, AboutToFinishSubscriptions, TodayCheckIns, FinishedSubscriptions

### `GymManager.MauiView`
Holds only the app UI and page event handling. References `GymManager.Business`. Does not contain business rules directly.

**Pages:**
- `App.xaml.cs`
- `AppShell.xaml` — 7 flyout items: الرئيسية, الاشتراكات, سجل الحضور, أنواع الخطط, الخطط, المدربين, الإعدادات
- `MainPage.xaml` + `.cs` — Dashboard (4 summary cards), add member form (name, phone, birth date — no height/weight), member list (no check-in button)
- `SubscriptionPage.xaml` + `.cs` — Add subscription form (member ID entry with auto-resolve, plan type→period→plan cascade, trainer picker, date), subscription list with search/filters/reactivate
- `MemberDetailsPage.xaml` + `.cs` — Member info with edit/view toggle (name, phone, date of birth, age, height, weight, created date) + measurements section (current values, add measurement form, history list) + subscription history (each with check-in button) + attendance history with date filters
- `AttendancePage.xaml` + `.cs` — Today's attendance list, today/month counts, search by member ID
- `PlanTypePage.xaml` + `.cs` — Add/search/toggle/delete plan types
- `PlanPage.xaml` + `.cs` — Add/edit/duplicate/search/period filter/toggle/delete plans
- `PlanDetailPage.xaml` + `.cs` — Plan info + member/trainer stat cards
- `TrainersPage.xaml` + `.cs` — Add (with multi-line experiences/courses, plan type picker), search, filter by plan type
- `TrainerDetailsPage.xaml` + `.cs` — Full info + bulleted lists + activate button
- `SettingsPage.xaml` + `.cs` — Clear all data button with confirmation

**Navigation:**
- `AppShell.xaml.cs` — Routes: MemberDetailsPage, SubscriptionPage, PlanTypePage, PlanPage, TrainerDetailsPage, PlanDetailPage
- Windows Shell handler in `MauiProgram.cs` sets `NavigationView.FlowDirection = RightToLeft` for flyout on right, but `NavigationViewBackButton.FlowDirection = LeftToRight` so back button stays correct

## Completed Work

### Architecture & Setup
- Created .NET 8 MAUI app for Windows (`net8.0-windows10.0.19041.0`).
- Added `WindowsSdkPackageVersion` for Windows App SDK compatibility.
- Set up strict 3-layer architecture (Core → Business → MauiView).
- All services instantiated inline via `new ServiceName(Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"))`.
- Arabic RTL throughout (culture `ar-EG`, XAML `FlowDirection="RightToLeft"`).
- Shell flyout on right via native `NavigationView.FlowDirection = RightToLeft`.
- Git ignores `*.db`, `*.sqlite`, `*.sqlite3`.

### Members & Subscriptions (Decoupled)
- Members are created independently with just name, phone, optional height/weight.
- No seed data — all added manually via the add member form on MainPage.
- Member IDs auto-generated by SQLite (`INTEGER PRIMARY KEY AUTOINCREMENT`).
- Subscriptions are created separately (from SubscriptionPage or MemberDetailsPage).
- A member can have multiple subscriptions over time (subscription history).
- Subscription status calculated dynamically from `FinishedDate`:
  - Finished if `FinishedDate < today`
  - AboutToFinish if `FinishedDate <= today + 7 days`
  - Active otherwise
- The member list shows the latest subscription per member via `MAX(Id)` subquery.
- Search: by member ID (numeric, exact match) or name (LIKE).
- `CanCheckIn` on member list only when the member has an active subscription.

### Attendance (Linked to Subscriptions)
- Check-in button appears **per subscription** on `MemberDetailsPage`.
- Each attendance record stores `SubscriptionId` to identify which subscription the member attended under.
- Attendance records track: MemberId, MemberName, AttendDateTime, PlayType (plan name), SubscriptionId.
- Check-in is hidden for finished subscriptions.
- Checkmark (✓) appears if already checked in today for that subscription.
- Attendance history on MemberDetailsPage with year/month/day filter pickers.
- AttendancePage shows today's records with summary cards (today count, month count).
- Dashboard shows today's check-in count.

### Plan Types & Plans
- Plan types are categories (e.g., "تخسيس", "تضخيم") with Active/NotActive status.
- Plans are specific offerings with name, description, price, period (Daily/Monthly/Quarter/Year), and a PlanTypeId.
- PlanType picker in plan form shows only active plan types.
- Plans can be duplicated, searched, filtered by period, enabled/disabled, deleted.
- `PlanDetailPage` shows plan info with member count (from Subscriptions) and trainer count (from Trainers via PlanTypeId).
- Trainer count on plan = count of trainers whose `PlanTypeId` matches the plan's `PlanTypeId`.

### Trainers
- Trainers belong to a PlanType (training category), not a specific plan.
- Salary types: Monthly, PerMember (× member count), MonthlyPlusPerMember (base + per-head).
- `SalaryTotal` is calculated dynamically — not stored in DB.
- Lists (Members, Experiences, Courses) stored as comma-separated text.
- `FormatList()` converts to bulleted display (`• item`).
- Experiences and Courses input via multi-line Editor.
- Trainers can be activated/deactivated.
- When a subscription is created with a trainer, the member name is appended to the trainer's `Members` field via `AssignMemberToTrainer()`.

### Database Design
- Single file: `gym-manager.db`.
- Tables: `Members`, `Subscriptions`, `Attendance`, `PlanTypes`, `Plans`, `Trainers`.
- `Subscriptions` table created in both `MemberDirectoryService.InitializeDatabase()` and `SubscriptionService.InitializeDatabase()` (since MemberDirectoryService queries it directly).
- Migrations: all old Member columns (Plan, StartDate, EndDate, IsCanceled, CanceledAt, PlanId, PlanName, TrainerId, TrainerName) are dropped via `ALTER TABLE DROP COLUMN` on first run if detected via `PRAGMA table_info`.
- Column migrations: `Height`/`Weight` on Members, `Period` on Plans, `PlanTypeId` on Trainers, `SubscriptionId` on Attendance — all via try-catch `ALTER TABLE ADD COLUMN`.
- `SubscriptionId` on Attendance is nullable (old records remain valid).

### Key Decisions
- **No seed data** — all data entered manually by the user.
- **Members and subscriptions decoupled** — members exist without plans.
- **Status calculated dynamically** — subscription status from `FinishedDate`, not stored in DB.
- **Trainer ↔ PlanType** — trainer attached to category, not specific plan.
- **Comma-separated lists** — trainer members/experiences/courses stored as text for simplicity.
- **Inline service instantiation** — no DI; each page creates its own service instances.
- **Height/Weight as history** — separate `MemberMeasurements` table stores each measurement as a row with timestamp. Latest measurement determines current values. Supports tracking changes over time.
- **Edit mode** — MemberDetailsPage toggles between view/edit for basic info. Edit button switches to editable entries; save/cancel switches back.

## Current Limitations

- No delete member workflow.
- No edit/delete subscription workflow.
- No reports (revenue, attendance trends, etc.).
- No export/backup functionality.
- No pagination — member list limited to 30, subscription list to 50.
- No localization/resx — all Arabic strings hardcoded.
- Height/Weight measurement form accepts any decimal — no validation for reasonable ranges.

## Recommended Next Steps

Potential areas to work on:
1. Delete member functionality (with cascade to subscriptions/attendance/measurements).
2. Subscription edit functionality.
3. Reports page (revenue by period, attendance trends, trainer performance).
4. Data export (Excel/CSV).
5. Backup/restore functionality.
6. Subscription renewal with price adjustments.
