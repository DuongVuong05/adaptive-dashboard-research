# System Architecture – Kiến trúc hệ thống Adaptive Dashboard

## 1. Tổng quan

Hệ thống được thiết kế theo kiến trúc **Modular Monolith** bằng ASP.NET Core (.NET 10) và React + TypeScript, tập trung vào mục tiêu nghiên cứu cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác của người dùng.

Hệ thống bao gồm Frontend tương tác, Backend Web API phục vụ nghiệp vụ và xếp hạng trực tiếp, cơ sở dữ liệu quan hệ PostgreSQL, và module Python phục vụ phân tích dữ liệu thực nghiệm thống kê ngoại tuyến (offline).

```mermaid
flowchart TB
    FE[React Frontend: Dashboard / Widget / Feedback / Experiment UI]
    API[ASP.NET Core Web API - .NET 10]
    AUTH[Auth & Identity Role Management]
    DB[(PostgreSQL Database)]
    EVT[Event Tracking & Ingestion]
    PREF[User Preference Modeling]
    RANK[Adaptive Ranking Engine - C#]
    LAYOUT[Layout Management & Undo]
    EXPT[Experiment Session & Task Runner]
    PY[Python Research Analysis: Pandas, Scipy, Matplotlib]
    
    FE <-->|REST API / JSON| API
    API --> AUTH
    API --> EVT
    API --> PREF
    API --> RANK
    API --> LAYOUT
    API --> EXPT
    AUTH --> DB
    EVT --> DB
    PREF --> DB
    RANK --> DB
    LAYOUT --> DB
    EXPT --> DB
    DB -.->|Export CSV / Parquet| PY
```

## 2. Các thành phần chính

### 2.1. Frontend – React + TypeScript
- Giao diện người dùng cho 3 vai trò: **Lãnh đạo**, **Giảng viên**, **Sinh viên**.
- 3 chế độ nghiên cứu: **D0 (Cố định)**, **D1 (Theo vai trò)**, **D2 (Thích ứng theo vai trò và hành vi)**.
- Quản lý bố cục kéo thả bằng **React Grid Layout** (kích hoạt ở D2).
- Thư viện trực quan hóa dữ liệu biểu đồ bằng **Recharts**.
- Bảng điều khiển tác vụ thực nghiệm (Experiment Runner) hỗ trợ đo thời gian (Task Completion Time), đếm click và nộp kết quả tác vụ T1–T4.
- Giao diện giải thích đề xuất (Explanation), cho phép Xem trước (Preview), Chấp nhận (Accept) và Hoàn tác (Undo).

### 2.2. Backend – ASP.NET Core Web API (.NET 10)
- **Identity & Roles**: Quản lý tài khoản, mã hóa bảo mật mật khẩu qua ASP.NET Core Identity.
- **Event Tracking**: Tiếp nhận sự kiện tương tác hành vi (`VIEW`, `CLICK`, `FILTER`, `PIN`, `HIDE`), gắn với SessionId, RoleId, Timestamp.
- **Preference Modeling**: Tính toán hồ sơ sở thích $P(u, w) \in [0, 1]$ từ tín hiệu ngầm định (implicit) và tường minh (explicit).
- **Adaptive Ranking Engine (C#)**:
  - Triển khai thuật toán cơ sở **Weighted Ranking**:
    $$S(u,w) = \alpha R(u,w) + \beta I(u,w) + \gamma E(u,w)$$
    với cấu hình khởi tạo $\alpha = 0.4, \beta = 0.4, \gamma = 0.2$.
  - Triển khai biến thể **Recency-aware Ranking**: Áp dụng hàm suy giảm thời gian (time-decay) cho các tương tác cũ.
  - Xử lý Cold-Start: Người dùng mới nhận $S(u,w) = R(u,w)$ tương ứng chế độ D1.
- **Layout & Version Management**: Lưu trữ các phiên bản bố cục JSON, hỗ trợ liên kết `ParentLayoutId` để thực hiện hoàn tác (Undo).
- **Experiment Management**: Quản lý phiên thực nghiệm, phân bổ điều kiện (D0, D1, D2), ghi nhận số liệu hoàn thành tác vụ.

### 2.3. Database – PostgreSQL
- Lưu trữ 27 bảng dữ liệu phân hệ:
  - Nhóm Identity & Quyền: `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`.
  - Nhóm Danh mục & Bố cục: `Widgets` (15 widgets W01–W15), `WidgetRolePermissions`, `DashboardLayouts`, `DashboardLayoutItems`.
  - Nhóm Hành vi & Sở thích: `UserInteractions`, `UserPreferences`, `WidgetFeedbacks`, `Recommendations`.
  - Nhóm Thực nghiệm: `ExperimentSessions`, `ExperimentTasks`, `ExperimentResults`, `ExperimentSubjectMappings`.
  - Nhóm Nghiệp vụ đào tạo: `Students`, `Courses`, `AcademicClasses`, `Enrollments`, `Assignments`, `Grades`.

### 2.4. Python Research Analysis Module (Ngoại tuyến)
- Độc lập với runtime Web, không tạo điểm nghẽn (no blocking dependency).
- Tiếp nhận dữ liệu xuất từ `/api/experiments/metrics` hoặc trực tiếp từ PostgreSQL.
- Xử lý thống kê kiểm định giả thuyết (Wilcoxon signed-rank test, paired t-test, khoảng tin cậy 95%).
- Đánh giá chỉ số khuyến nghị: Precision@K, NDCG@K, Hit Rate@K, MRR@K.
- Vẽ biểu đồ báo cáo khoa học bằng Matplotlib / Seaborn.
- Thuật toán khuyến nghị đã triển khai ở Backend (`RecommendationEngineService`): **Role-aware Hybrid Weighted Ranking** (`A0–A3`, với `A3 = 0.4R + 0.4I + 0.2E`) và **Recency-aware Decay** (half-life 7 ngày).
- Hướng nghiên cứu mở rộng tương lai *(chưa triển khai trong mã nguồn hiện tại)*: mô hình chuỗi hành vi học sâu (`SASRec` / Transformer / Deep Learning).

## 3. Quy tắc vận hành & An toàn tương tác (Interaction Safety Rules)

1. **Kiểm soát quyền truy cập tại Backend**: UserId và RoleId được trích xuất từ Token xác thực; không cá nhân hóa hoặc đề xuất widget vượt ngoài danh mục được phép theo vai trò.
2. **Không dịch chuyển giao diện đột ngột**: Hệ thống tuyệt đối không tự ý hoán đổi vị trí widget khi người dùng đang thao tác; chỉ đưa ra khuyến nghị hoặc cập nhật giữa các phiên hoặc khi người dùng chủ động chấp nhận.
3. **Bảo toàn Widget bắt buộc**: Các widget quan trọng theo quy định của vai trò hoặc widget được người dùng ghim (PIN) không bị loại bỏ khỏi màn hình.
4. **Quyền kiểm soát của người dùng**: Người dùng luôn có quyền xem trước (Preview) bố cục đề xuất, đọc lý do đề xuất (Explanation) và hoàn tác (Undo) trở về bố cục trước đó nếu không hài lòng.
