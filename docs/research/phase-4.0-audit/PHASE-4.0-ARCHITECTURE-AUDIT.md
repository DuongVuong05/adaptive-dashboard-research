# PHASE 4.0 — ARCHITECTURE AUDIT

## 1. KIỂM KÊ DỰ ÁN (A1)

### 1.1 Cấu trúc thực tế

```
AdaptiveDashboardResearch/
├── backend/AdaptiveDashboard.Backend/   # ASP.NET Core Web API (.NET 10, EF Core 10, Npgsql, JwtBearer, ClosedXML)
│   ├── Controllers/        # 12 controller (Auth, AdminAccount, AdminUserImport, StudentImport,
│   │                       #   Academic, Dashboard, Schedules, Experiments, Interactions,
│   │                       #   Preferences, RecommendationFeedbacks, Recommendations)
│   ├── Services/           # RecommendationEngineService, AdaptiveDashboardDomainService,
│   │                       #   AdminBootstrapService, ExcelImportService, UserExcelImportService,
│   │                       #   SmtpEmailService, IEmailService
│   ├── Entities/           # 6 file: Identity, AccountAndSecurity, AcademicDemo, Widget,
│   │                       #   BehaviorAndPreference, LayoutAndRecommendation, Experiment
│   ├── Data/               # ApplicationDbContext (25 DbSet + Identity), 1 EF migration
│   ├── Data/SqlMigrations/ # 6 file SQL thủ công (000_Baseline..., 001_GroupA...)
│   ├── Seeding/            # DatabaseSeeder, AcademicP2Seeder
│   ├── Security/           # TokenRevocationService (in-memory)
│   ├── Models/             # DomainConstants, ImportDtos, UserImportDtos
│   └── Program.cs          # Pipeline, DI, JWT validation, seeding
├── backend/AdaptiveDashboard.Tests/     # xUnit 2.9.2, 15 lớp, 152 test methods
├── backend/schema.sql                   # Khởi tạo DB cho Docker
├── backend/backup_*.sql                 # 2 file backup DB trong cây nguồn (nhạy cảm!)
├── frontend/                            # React 19 + TS + Vite + react-grid-layout 1.5
│   └── src/ (views, components/grid, components/widgets, context, api/services, mock)
├── ai-service/                          # Python 3.10: evaluation/ (database, data_extractor,
│   │                                    #   data_cleaner, data_validator, data_exporter) — KHÔNG có ML
├── scripts/                             # extract_experiment_data, prepare_experiment_dataset,
│   │                                    #   validate_experiment_data (Python, gọi ai-service/evaluation)
├── data/                                # raw/ (10 CSV snapshot), processed/ (4 CSV + JSON), synthetic/ (rỗng)
├── docs/                                # 30+ tài liệu phase, architecture/, audits/ (26 file),
│   │                                    #   evidence/ (13 PNG), experiments/, phase-3.8/, research/
├── results/P8-DATA-QUALITY-REPORT.md    # Báo cáo chất lượng dữ liệu (generate từ pipeline)
├── docker-compose.yml                   # db + backend + frontend + ai-service (profile tools)
├── requirements.txt                     # psycopg2, pandas, numpy*, scipy* (*khai báo nhưng không dùng)
└── README.md
```

### 1.2 Bảng phân loại module

| Module | File chính | Chức năng dự kiến | Implementation thực tế | Trạng thái |
|---|---|---|---|---|
| Authentication | `Controllers/AuthController.cs` (965 dòng) | Đăng nhập/JWT/OTP admin/invitation/reset | Đầy đủ: JWT HS256 + cookie HttpOnly, OTP 6 số cho admin, invitation token, reset token | HOẠT ĐỘNG (có lỗ hổng — xem Security) |
| Authorization | `Program.cs:141-191`, `Security/TokenRevocationService.cs` | RBAC + xác thực lại mỗi request | Chuẩn: join DB kiểm tra vai trò, jti, trạng thái mỗi request | HOẠT ĐỘNG |
| Domain models | `Entities/*.cs` | 25 bảng nghiệp vụ | Đầy đủ | HOẠT ĐỘNG |
| Application services | `Services/*.cs` | Recommendation, domain, import, email, bootstrap | RecommendationEngine (542 dòng) + DomainService (513 dòng); còn lại là import/email | HOẠT ĐỘNG |
| Recommendation Engine | `Services/RecommendationEngineService.cs` | Ranking 6 thuật toán | Có, thuần C# deterministic | HOẠT ĐỘNG |
| User Preference Modeling | `Controllers/InteractionsController.cs:656-728`, `Controllers/PreferencesController.cs` | Điểm ưu tiên implicit/explicit | Có (xem Algorithm Audit) | HOẠT ĐỘNG (có lỗi B-09, B-14) |
| Interaction Tracking | `Controllers/InteractionsController.cs` (729 dòng) | Ghi nhận 10 loại event | Có, kèm duplicate guard (race-prone) | HOẠT ĐỘNG (PARTIAL) |
| Layout Management | `Controllers/DashboardController.cs:274-728`, `Controllers/RecommendationsController.cs` | Layout D0/D1/D2, save/undo/reset, version | Có, versioned + ParentLayoutId | HOẠT ĐỘNG |
| Experiment Management | `Controllers/ExperimentsController.cs` (1808 dòng) | Session/task/result/survey/metrics | Có (xem Experiment Audit) | PARTIAL |
| Python AI/ML service | `ai-service/` | Dự kiến AI (SASRec...) | **KHÔNG có ML** — chỉ extract/clean/validate/export | **KHÔNG TRIỂN KHAI** (misnamed) |
| Evaluation & Research scripts | `scripts/*.py` | NDCG/Precision/thống kê | Chỉ làm sạch/kiểm tra dữ liệu; **không có metric nào** | PARTIAL |
| Frontend | `frontend/src/` | 13 màn hình | Đầy đủ màn hình chính; RoleSubView tĩnh | HOẠT ĐỘNG (xem Business Audit) |
| Unit/Integration tests | `AdaptiveDashboard.Tests/` | 152 methods | Có nhưng **nguy hiểm**: 8/15 lớp fallback DB thật | PARTIAL |
| Deployment | `docker-compose.yml`, `Dockerfile` x3, `nginx.conf` | 4 service | Hoạt động; ai-service profile tools, không có consumer | HOẠT ĐỘNG |

### 1.3 Module còn thiếu / không dùng / lệch pha

| Loại | Module/File | Bằng chứng |
|---|---|---|
| Thiếu (đã hứa trong tài liệu) | Mô hình ML/SASRec + training + inference | `ai-service/` chỉ có 6 file data; grep toàn repo không có torch/tf/sklearn; `docs/architecture/system-architecture.md:76` tự thừa nhận |
| Thiếu | Script NDCG@K/Precision@K/MRR@K | `docs/phase-3.8/PHASE-3.8A-REPORT.md:47`; `scripts/` chỉ 3 file cleaning |
| Thiếu | Thống kê suy luận (t-test, Wilcoxon, CI, effect size) | Không có code; numpy/scipy khai báo trong `requirements.txt` nhưng không import |
| Thiếu | Endpoint widget data riêng (`/api/widgets/total-students`...) | 14/15 URL cấu hình trong `Widgets.Configuration` không có handler (chỉ có feedback routes) |
| Không được dùng | `frontend/src/api/services/dashboardService.ts` | Legacy mock `/dashboard`; chỉ re-export ở `api/index.ts:4`, không view nào gọi |
| Không được dùng | `Policy LeaderOnly/LecturerOnly/StudentOnly/AdminOnly` | Định nghĩa `Program.cs:195-205`, grep toàn repo không nơi nào áp dụng |
| Không được dùng | `_domainService` trong DashboardController | Khai báo `DashboardController.cs:19,52` nhưng không bao giờ đọc |
| Không được dùng | Components chết frontend | `ScheduleWidget`, `ActivityListWidget`, `UserProfileDesk`, `WelcomeBanner`, `CampusCoverBanner`, `WidgetWrapper` (không import ở đâu) |
| Không được dùng | `ROLE_RECOMMENDATIONS` trong `mock/data.ts:238-285` | Không có import |
| Không được dùng | `Student1UserId/Student2UserId` trong `DatabaseSeeder.cs:21-22` | Khai báo không dùng |
| API có nhưng FE chưa gọi | `GET /api/dashboard/grades`, `GET /api/schedules/my`, `GET /api/dashboard/widgets/catalog` | Định nghĩa trong `academicDashboardService.ts` nhưng không view nào gọi |
| API có nhưng FE chưa gọi | `GET /api/auth/verify-email` | Alias invitation-details (`AuthController.cs:765-770`) |
| UI có nhưng BE chưa đủ | RoleSubView (Khóa học/Sinh viên/Lớp học/Điểm số) | Toàn bộ dữ liệu tĩnh hard-code trong `RoleSubView.tsx:24-29,105-111,203-209,267-273` |
| UI có nhưng BE chưa đủ | Nút Export báo cáo | `RoleHeaderBanner.tsx:31-34` chỉ `alert()`, không tạo file |

## 2. KIỂM TRA DEPENDENCY VÀ KIẾN TRÚC (A2)

### 2.1 Mô hình kiến trúc thực tế

Hệ thống là **Modular Monolith lỏng lẻo**, không phải Clean Architecture:

```
Frontend (React SPA) → Nginx → ASP.NET Core API
   ├── Controllers  ← chứa PHẦN LỚN business logic (fat controllers)
   ├── Services     ← 2 service nghiệp vụ chính + import/email/bootstrap
   ├── Entities + ApplicationDbContext (EF Core, PostgreSQL)
   └── Seeding (chạy mỗi lần khởi động!)
ai-service (Python) → PostgreSQL (đọc trực tiếp, KHÔNG qua backend, chỉ chạy thủ công)
```

### 2.2 Phát hiện kiến trúc

| # | Vấn đề | Bằng chứng | Mức |
|---|---|---|---|
| AR-01 | **Fat controllers:** business logic nằm trực tiếp trong controller, không qua service layer | `ExperimentsController.cs` (1.808 dòng), `DashboardController.cs` (1.720 dòng), `AuthController.cs` (965 dòng) — chứa cả công thức SUS/NASA-TLX, logic layout, logic survey | MEDIUM |
| AR-02 | **Dependency ngược nhẹ:** `RecommendationsController` gọi trực tiếp `AdaptiveDashboardDomainService` + `RecommendationEngineService`; `DashboardController` copy code layout từ Recommendations (2 nơi cùng logic preview) | So sánh `DashboardController.cs:435-604` vs `RecommendationsController.cs:583-903` | MEDIUM |
| AR-03 | **Logic nghiệp vụ lặp:** công thức preference tính ở 2 nơi (`InteractionsController.ComputeCombinedPreferenceScore` và `PreferencesController`), normalization implicit/explicit lặp ở `RecommendationEngineService` | `InteractionsController.cs:647-654`, `PreferencesController.cs:214-243`, `RecommendationEngineService.cs:145-158` | LOW |
| AR-04 | **Seeding chạy mỗi lần khởi động và ghi dữ liệu:** `AcademicP2Seeder.EnsureSchemaAndSeedAsync` chạy unconditionally, gồm cả reset mật khẩu admin và UPDATE tên widget bằng raw SQL | `Program.cs:244-255`, `AcademicP2Seeder.cs:89,734-780` | HIGH |
| AR-05 | **Migration EF không tự động, lệch schema:** DB Docker khởi tạo bằng `backend/schema.sql`; EF migration duy nhất KHÔNG chứa bảng survey/phase/NASA/Trust — các bảng này chỉ có trong SQL thủ công phải chạy tay | `docker-compose.yml:18`; `Data/Migrations/20261123144734_InitialAdaptiveDashboardSchema.cs` (thiếu `ExperimentSurveyResponses`) vs `Data/SqlMigrations/000_Baseline_P2_P7_Security_Bootstrap.sql:81-125` | HIGH |
| AR-06 | **`PendingModelChangesWarning` bị tắt** → drift schema âm thầm | `Program.cs:64` | LOW |
| AR-07 | **DTO:** có dùng nhưng nhiều response trả anonymous object trực tiếp từ LINQ; request DTO hợp lệ (không bind UserId/RoleId) | Ví dụ `DashboardController.cs`, `ExperimentsController.cs` | INFORMATIONAL |
| AR-08 | **Frontend không truy vấn DB trực tiếp** — toàn bộ qua API; riêng CSV export dùng `fetch` thô bỏ qua xử lý 401 trung tâm | `experimentService.ts:16,82-108`, `userImportService.ts:85` | LOW |
| AR-09 | **Solution file dùng GUID giả** (`{A1111111-...}`, `{A2222222-...}`) | `backend/AdaptiveDashboard.sln` | INFORMATIONAL |
| AR-10 | **Cấu hình phụ thuộc môi trường:** connection string fallback hard-code (kèm mật khẩu) khi thiếu cấu hình | `Program.cs:54-59` | MEDIUM (an toàn: xem Security) |
| AR-11 | **History import admin lưu trong bộ nhớ** — mất khi restart | `Services/UserExcelImportService.cs:26-27`, `AdminUserImportController.cs:148-167` | LOW |
| AR-12 | **ai-service không được tích hợp:** backend không có bất kỳ HTTP call/subprocess nào đến Python; service chỉ chạy thủ công profile `tools` | grep toàn backend không có tham chiếu; `docker-compose.yml:100-121` | INFORMATIONAL |

### 2.3 Đánh giá phù hợp kiến trúc mục tiêu (ASP.NET Core Web API + PostgreSQL + React)

- **Phù hợp về công nghệ:** đúng stack, dùng EF Core + Identity core + JwtBearer đúng chuẩn.
- **Lệch về phân tầng:** controller quá nặng (AR-01); thiếu application-service layer cho experiment/layout; seeding viết vào DB khi khởi động là phản mẫu production.
- **Lệch về schema management:** 2 nguồn schema (schema.sql cho Docker, SQL thủ công, EF migration không đầy đủ) → rủi ro drift cao (AR-05).
