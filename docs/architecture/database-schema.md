# Database Schema – Thiết kế cơ sở dữ liệu Adaptive Dashboard

## 1. Tổng quan

Cơ sở dữ liệu hệ thống được xây dựng trên PostgreSQL, hỗ trợ đầy đủ 12 module chức năng theo kế hoạch nghiên cứu khoa học, đáp ứng yêu cầu phân quyền đa vai trò, ghi nhận chuỗi hành vi, đề xuất thích ứng và quản lý thực nghiệm khoa học.

---

## 2. Danh mục 15 Widget nghiên cứu (Table II.2)

Hệ thống định nghĩa chính xác **15 Widgets (W01 – W15)** với các ràng buộc về danh mục, vai trò được phép và quyền truy cập:

| Mã | Tên Widget | Nhóm (Category) | Vai trò được xem | Kích thước mặc định (W x H) | Ưu tiên mặc định ($R$) |
|---|---|---|---|:---:|:---:|
| **W01** | Tổng số sinh viên | Analytics | Lãnh đạo | 4 x 3 | 0.90 |
| **W02** | Tỷ lệ hoàn thành học phần | Academic | Lãnh đạo | 4 x 3 | 0.85 |
| **W03** | Xu hướng kết quả học tập | Analytics | Lãnh đạo | 6 x 4 | 0.80 |
| **W04** | Thống kê theo khoa/lớp | Analytics | Lãnh đạo | 6 x 4 | 0.75 |
| **W05** | Tiến độ bài tập | Academic | Giảng viên | 6 x 4 | 0.90 |
| **W06** | Tỷ lệ nộp bài | Analytics | Giảng viên | 6 x 4 | 0.85 |
| **W07** | Phân bố điểm lớp | Analytics | Giảng viên | 6 x 4 | 0.80 |
| **W08** | Sinh viên có nguy cơ | Academic | Giảng viên | 6 x 4 | 0.90 |
| **W09** | Lịch giảng dạy | Schedule | Giảng viên | 6 x 4 | 0.75 |
| **W10** | Điểm học tập cá nhân | Academic | Sinh viên | 6 x 4 | 0.90 |
| **W11** | Bài tập sắp đến hạn | Schedule | Sinh viên | 6 x 4 | 0.85 |
| **W12** | Tiến độ học tập cá nhân | Academic | Sinh viên | 6 x 4 | 0.80 |
| **W13** | Lịch học | Schedule | Sinh viên | 6 x 4 | 0.75 |
| **W14** | Thông báo học vụ chung | Notification | Cả ba vai trò | 6 x 3 | 0.70 |
| **W15** | Công việc ưu tiên | Academic | Cả ba vai trò | 6 x 3 | 0.70 |

---

## 3. Các bảng cốt lõi trong Cơ sở dữ liệu

### 3.1. Bảng Widgets
- `Id` (UUID, PK)
- `Code` (VARCHAR(50), UNIQUE): Mã W01..W15 hoặc W_LEAD_...
- `Name` (VARCHAR(150)): Tên hiển thị của widget.
- `Description` (TEXT): Diễn giải chức năng widget.
- `Category` (VARCHAR(50)): `Analytics`, `Academic`, `Schedule`, `Notification`.
- `DefaultPriority` (INT): Mức ưu tiên khởi tạo (1..100).
- `DefaultWidth`, `DefaultHeight` (INT): Kích thước lưới chuẩn trên React Grid Layout.
- `Status` (VARCHAR(20)): `ACTIVE`, `INACTIVE`.

### 3.2. Bảng WidgetRolePermissions
- `Id` (UUID, PK)
- `WidgetId` (UUID, FK $\rightarrow$ Widgets.Id)
- `RoleId` (UUID, FK $\rightarrow$ AspNetRoles.Id)
- `IsMandatory` (BOOLEAN): Widget bắt buộc không được ẩn.
- `CanHide` (BOOLEAN): Cho phép người dùng ẩn.

### 3.3. Bảng UserInteractions (Chuỗi sự kiện hành vi)
- `Id` (UUID, PK)
- `UserId` (UUID, FK $\rightarrow$ AspNetUsers.Id)
- `RoleId` (UUID, FK $\rightarrow$ AspNetRoles.Id)
- `WidgetId` (UUID, FK $\rightarrow$ Widgets.Id, Nullable)
- `ActionType` (VARCHAR(30)): `VIEW`, `CLICK`, `FILTER`, `PIN`, `HIDE`, `REORDER`.
- `SessionId` (UUID): Mã phiên truy cập.
- `DashboardMode` (VARCHAR(10)): `D0`, `D1`, `D2`.
- `ClientSequence` (BIGINT): Thứ tự sự kiện từ client.
- `DwellTimeMs` (INT): Thời lượng tương tác trên widget (ms).
- `Metadata` (JSONB): Tham số lọc dữ liệu hoặc vị trí kéo thả.
- `CreatedAt` (TIMESTAMPTZ): Thời điểm ghi nhận.

### 3.4. Bảng UserPreferences (Hồ sơ sở thích)
- `Id` (UUID, PK)
- `UserId` (UUID, FK $\rightarrow$ AspNetUsers.Id)
- `WidgetId` (UUID, FK $\rightarrow$ Widgets.Id)
- `InteractionScore` (DOUBLE): Điểm tương tác ngầm định $I(u,w)$.
- `ExplicitScore` (DOUBLE): Điểm phản hồi trực tiếp $E(u,w)$.
- `CompositeScore` (DOUBLE): Điểm kết hợp sở thích $P(u,w)$.
- `LastInteractedAt` (TIMESTAMPTZ)
- `UpdatedAt` (TIMESTAMPTZ)

### 3.5. Bảng DashboardLayouts & DashboardLayoutItems
- `DashboardLayouts`:
  - `Id` (UUID, PK)
  - `UserId` (UUID, FK $\rightarrow$ AspNetUsers.Id)
  - `RoleId` (UUID, FK $\rightarrow$ AspNetRoles.Id)
  - `DashboardMode` (VARCHAR(10)): `D0`, `D1`, `D2`.
  - `VersionNumber` (INT)
  - `LayoutName` (VARCHAR(150))
  - `IsActive` (BOOLEAN)
  - `ParentLayoutId` (UUID, FK $\rightarrow$ DashboardLayouts.Id, Nullable): Phục vụ **Hoàn tác (Undo)**.
  - `GridColumns` (INT): Mặc định 12 cột.
- `DashboardLayoutItems`:
  - `Id` (UUID, PK)
  - `LayoutId` (UUID, FK $\rightarrow$ DashboardLayouts.Id, ON DELETE CASCADE)
  - `WidgetId` (UUID, FK $\rightarrow$ Widgets.Id)
  - `PositionX`, `PositionY`, `Width`, `Height` (INT)
  - `DisplayOrder` (INT)
  - `IsVisible` (BOOLEAN)
  - `IsPinned` (BOOLEAN)

### 3.6. Bảng Recommendations (Đề xuất thích ứng)
- `Id` (UUID, PK)
- `UserId` (UUID, FK $\rightarrow$ AspNetUsers.Id)
- `WidgetId` (UUID, FK $\rightarrow$ Widgets.Id)
- `Score` (DOUBLE): Điểm $S(u,w)$.
- `Rank` (INT): Thứ tự trong Top-K.
- `ModelName` (VARCHAR(100)): `HybridWeightedRanking` (`A1`/`A2`/`A3`), `RoleBased` (`A0`), `PopularityBased` (`POPULARITY`), `RecencyAwareRanking` (`RECENCY_AWARE`). *(Ghi chú: các giá trị legacy như `RoleAwareSASRec`/`SASRec` chỉ giữ trong DB check constraint để tương thích đọc lịch sử — chưa triển khai mô hình SASRec thực tế).*
- `Explanation` (TEXT): Lý do đề xuất (ví dụ: *"Bạn đã lọc dữ liệu widget này 4 lần gần đây"*).
- `Status` (VARCHAR(30)): `PENDING`, `ACCEPTED`, `REJECTED`, `IGNORED`.
- `CreatedAt`, `RespondedAt` (TIMESTAMPTZ).

### 3.7. Nhóm bảng Thực nghiệm (Experiments)
- `ExperimentSessions`:
  - `Id` (UUID, PK)
  - `ParticipantCode` (VARCHAR(50)): Mã ẩn danh (ví dụ `EXP_P001`).
  - `RoleId` (UUID, FK $\rightarrow$ AspNetRoles.Id)
  - `ConditionOrder` (VARCHAR(50)): Thứ tự điều kiện (ví dụ `D0->D1->D2` hoặc `D1->D2->D0`).
  - `CurrentCondition` (VARCHAR(20)): `D0`, `D1`, `D2`, `D2_OFF`, `D2_ON` (điều kiện 4 giai đoạn controlled).
  - `Status` (VARCHAR(30)): `IN_PROGRESS`, `COMPLETED`.
  - `SusScore` (DOUBLE): điểm SUS chuẩn hóa (0–100). `SatisfactionScore` (DOUBLE, NULL): giữ **riêng biệt, không sao chép từ TrustScore** (DEC-01/02); hài lòng chủ quan được đo bằng 3 thang độc lập SUS / Raw NASA-TLX / TrustScore.
  - `FeedbackNotes` (TEXT)
  - `StartedAt`, `CompletedAt` (TIMESTAMPTZ)
- `ExperimentTasks`:
  - `Id` (UUID, PK)
  - `TaskCode` (VARCHAR(50)): `T1`, `T2`, `T3`, `T4`...
  - `RoleId` (UUID, FK $\rightarrow$ AspNetRoles.Id)
  - `TargetWidgetId` (UUID, FK $\rightarrow$ Widgets.Id)
  - `Title` (VARCHAR(200))
  - `Instruction` (TEXT)
  - `ExpectedDurationSeconds` (INT)
- `ExperimentResults`:
  - `Id` (UUID, PK)
  - `ExperimentSessionId` (UUID, FK $\rightarrow$ ExperimentSessions.Id)
  - `ExperimentTaskId` (UUID, FK $\rightarrow$ ExperimentTasks.Id)
  - `DashboardCondition` (VARCHAR(20)): `D0`, `D1`, `D2`, `D2_OFF`, `D2_ON` (CHECK constraint của migration 002/006). Ngoài `ExperimentResults`, cột `DashboardCondition` (NULL, cùng miền 5 giá trị) còn có trên 4 bảng telemetry — `Recommendations`, `RecommendationFeedbacks`, `UserInteractions`, `WidgetFeedbacks` (migration 006).
  - `DurationMs` (INT): Thời gian hoàn thành tác vụ (ms).
  - `IsCompleted`, `IsSuccessful` (BOOLEAN): Tỷ lệ hoàn thành và chính xác.
  - `ClickCount`, `InteractionCount` (INT): Chi phí thao tác.
  - `RecommendationAcceptedCount` (INT)
  - `RecordedAt` (TIMESTAMPTZ)
