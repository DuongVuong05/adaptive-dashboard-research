# PHASE 3.8A – MA TRẬN PHỤ THUỘC GAP (GAP DEPENDENCY MATRIX)

**Dự án:** AdaptiveDashboardResearch  
**Mục đích:** Xác định rõ thứ tự phụ thuộc giữa **6 quyết định học thuật (`DEC-01` → `DEC-06`)** và **11 GAP kỹ thuật (`GAP-01` → `GAP-11`)** để lập lịch triển khai an toàn ở Phase 3.8B và các pha tiếp theo.

---

## 1. SƠ ĐỒ PHỤ THUỘC TỔNG THỂ

```mermaid
flowchart TD
    subgraph INDEPENDENT["Nhóm 0: Độc lập với GVHD (Test DB cô lập)"]
        G02["GAP-02: Pointer Drag PT-05"]
        G03["GAP-03: Đồng bộ metadata W12/W13/W15"]
    end

    subgraph GVHD["Cổng phê duyệt GVHD (DEC-01..DEC-06)"]
        D01["DEC-01: Trust vs Satisfaction"]
        D02["DEC-02: Tasks 4/4/4 & CorrectAnswer"]
        D03["DEC-03: ConditionOrder & Latin Square"]
        D04["DEC-04: Pilot/Main & Explainability ON/OFF"]
        D05["DEC-05: Exit Criteria & Ablation A0-A3"]
        D06["DEC-06: RQ1-RQ4/H1-H4 & D2 2-Phase"]
    end

    subgraph PREPILOT["Nhóm 1: Pre-Pilot (Sau khi GVHD chốt)"]
        G07["GAP-07: Tách TrustScore/SatisfactionScore"]
        G04["GAP-04: Bổ sung ExperimentTasks 4/4/4"]
        G05["GAP-05: Business Data & Research Accounts"]
        G06["GAP-06: Server-side CorrectAnswer"]
        G08["GAP-08: D2 Learning + Evaluation Freeze"]
        G01["GAP-01: Backup + Live DB Migration"]
    end

    subgraph PREMAIN["Nhóm 2: Pre-Main Study"]
        G09["GAP-09: Python Offline Eval A0-A3"]
        G10["GAP-10: CSV ConditionSequenceIndex + Auto Latin Square"]
        G11["GAP-11: Dọn tài liệu SASRec lỗi thời"]
    end

    G03 --> G04
    D01 --> G07
    D02 --> G04
    D02 --> G05
    D04 --> G05
    G04 --> G06
    G05 --> G06
    D02 --> G06
    D06 --> G08
    D04 --> G08

    G02 --> G01
    G03 --> G01
    G06 --> G01
    G07 --> G01
    G08 --> G01

    D05 --> G09
    D03 --> G10
    D05 --> G10
    D06 --> G11
```

---

## 2. BẢNG MA TRẬN PHỤ THUỘC CHI TIẾT (`GAP-01` → `GAP-11`)

| Mã GAP | Giai đoạn | Phụ thuộc Quyết định GVHD | Phụ thuộc GAP khác | Cần Migration DB? | Cần GVHD duyệt? | Cần User duyệt thực thi? | Thứ tự triển khai đề xuất |
|---|---|---|---|---|---|---|---|
| **GAP-02** | Pre-Pilot | Không | Không | Không | Không | Có (Phase 3.8B) | **Sóng 1** (Làm trước trên Test DB cô lập) |
| **GAP-03** | Pre-Pilot | Không | Không | Không (chỉ `UPDATE` 3 dòng text) | Không | Có (Phase 3.8B) | **Sóng 1** (Làm trước trên Test DB cô lập) |
| **GAP-07** | Pre-Pilot | **`DEC-01`** | Không | Tùy `DEC-01` (nếu thêm câu hỏi riêng) | **CÓ** | **CÓ** | **Sóng 2** (Ngay sau khi có `DEC-01`) |
| **GAP-04** | Pre-Pilot | **`DEC-02`** | `GAP-03` | Không (seed thêm 4 dòng) | **CÓ** | **CÓ** | **Sóng 2** (Ngay sau khi có `DEC-02`) |
| **GAP-05** | Pre-Pilot | **`DEC-02`**, **`DEC-04`** | `GAP-03` | Không (dữ liệu & tài khoản) | **CÓ** | **BẮT BUỘC CÓ** | **Sóng 2** (Song song `GAP-04`) |
| **GAP-06** | Pre-Pilot | **`DEC-02`** | `GAP-04`, `GAP-05` | **CÓ** (cột `CorrectAnswer`, `SubmittedAnswer`) | **CÓ** | **BẮT BUỘC CÓ** | **Sóng 3** (Sau khi chốt 12 câu hỏi & dữ liệu) |
| **GAP-08** | Pre-Pilot | **`DEC-06`**, **`DEC-04`** | Không | Có thể (cột `D2Stage`/`IsProfileLocked`) | **CÓ** | **BẮT BUỘC CÓ** | **Sóng 3** (Song song `GAP-06`) |
| **GAP-01** | Pre-Pilot (Cuối cùng trước Pilot) | **`DEC-01`..`DEC-06`** | `GAP-02`, `GAP-03`, `GAP-06`, `GAP-07`, `GAP-08` | **CÓ** (áp dụng toàn bộ UP lên Live DB) | **CÓ** | **BẮT BUỘC CÓ (Phê duyệt riêng)** | **Sóng 4** (Bước cuối trước Smoke Test Live & mở Pilot) |
| **GAP-10** | Pre-Main | **`DEC-03`**, **`DEC-05`** | `GAP-01` (sau Pilot) | Không | **CÓ** | **CÓ** | **Sóng 5** (Giữa Pilot và Main Study) |
| **GAP-09** | Pre-Main | **`DEC-05`** | `GAP-01` (cần dữ liệu tương tác sạch) | Không | **CÓ** | **CÓ** | **Sóng 5** (Giữa Pilot và Main Study) |
| **GAP-11** | Pre-Main | **`DEC-06`** | Không | Không | **CÓ** | **CÓ** | **Sóng 5** (Trước khi khóa tài liệu Main Study) |
