import React from 'react';
import {
  ArrowLeft,
  BookOpen,
  Users,
  BarChart2,
  FileText,
  Settings,
  HelpCircle,
  CheckCircle2,
  AlertTriangle,
  Download,
  Mail
} from 'lucide-react';
import { useDashboard } from '../context/DashboardContext';

export const RoleSubView: React.FC = () => {
  const { currentRole, activeMenu, setActiveMenu, currentUser, hasActiveExperimentSession } = useDashboard();

  // ĐỢT A (A6): trong phiên thực nghiệm, các trang phụ chứa dữ liệu mock bị khóa —
  // hiển thị thông báo quay về Tổng quan nếu vẫn bị điều hướng tới.
  if (hasActiveExperimentSession) {
    return (
      <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
        <div
          className="ui-card"
          style={{
            padding: '28px 24px',
            display: 'flex',
            flexDirection: 'column',
            alignItems: 'center',
            gap: '12px',
            textAlign: 'center'
          }}
        >
          <AlertTriangle size={28} color="#f59e0b" />
          <h2 style={{ fontSize: '16px', fontWeight: 800, color: '#0f172a', margin: 0 }}>
            Đang trong phiên thực nghiệm
          </h2>
          <p style={{ fontSize: '13px', color: '#64748b', margin: 0, maxWidth: 460, lineHeight: 1.5 }}>
            Trang này tạm khóa trong lúc tham gia thực nghiệm để đảm bảo tính nhất quán của dữ liệu đo lường.
            Vui lòng quay lại màn hình <strong>Tổng quan</strong> và tiếp tục theo hướng dẫn tác vụ.
          </p>
          <button
            onClick={() => setActiveMenu('Tổng quan')}
            style={{
              marginTop: '6px',
              padding: '10px 20px',
              borderRadius: '10px',
              backgroundColor: '#0369a1',
              color: '#ffffff',
              border: 'none',
              fontSize: '13px',
              fontWeight: 800,
              cursor: 'pointer',
              display: 'inline-flex',
              alignItems: 'center',
              gap: '8px'
            }}
          >
            <ArrowLeft size={15} />
            Quay về Tổng quan
          </button>
        </div>
      </div>
    );
  }

  const renderContent = () => {
    // 1. GIẢNG VIÊN SUB-VIEWS
    if (currentRole === 'LECTURER') {
      if (activeMenu === 'Khóa học') {
        const courses = [
          { code: 'IT3100', name: 'Lập trình Web nâng cao', classCode: 'K23-CNTT01', students: 48, schedule: 'Thứ 2 (08:00 - 10:00)', room: 'P.A301', status: 'Đang diễn ra' },
          { code: 'IT3150', name: 'Trí tuệ nhân tạo', classCode: 'K23-CNTT02', students: 45, schedule: 'Thứ 4 (14:00 - 16:00)', room: 'P.C102', status: 'Đang diễn ra' },
          { code: 'IT2020', name: 'Cơ sở dữ liệu nâng cao', classCode: 'K23-CNTT01', students: 50, schedule: 'Thứ 3 (10:00 - 12:00)', room: 'P.B203', status: 'Đang diễn ra' },
          { code: 'IT4200', name: 'Kiến trúc máy tính & HĐH', classCode: 'K23-CNTT03', students: 42, schedule: 'Thứ 6 (08:00 - 10:00)', room: 'P.A205', status: 'Đang diễn ra' }
        ];

        return (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
            <div className="ui-card" style={{ padding: '24px' }}>
              <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginBottom: '20px' }}>
                <div>
                  <h2 style={{ fontSize: '18px', fontWeight: 800, color: '#0f172a', margin: 0 }}>
                    Danh sách Khóa học & Lớp học phần phụ trách
                  </h2>
                  <p style={{ fontSize: '13px', color: '#64748b', marginTop: '4px' }}>
                    Học kỳ 2 (2024 - 2025) • Giảng viên: {currentUser.name}
                  </p>
                </div>
                <button
                  style={{
                    backgroundColor: '#2563eb',
                    color: '#ffffff',
                    padding: '8px 16px',
                    borderRadius: '8px',
                    fontWeight: 600,
                    fontSize: '13px',
                    display: 'flex',
                    alignItems: 'center',
                    gap: '6px'
                  }}
                >
                  <BookOpen size={16} />
                  <span>+ Tạo bài tập mới</span>
                </button>
              </div>

              <div style={{ overflowX: 'auto' }}>
                <table style={{ width: '100%', borderCollapse: 'collapse', textAlign: 'left', fontSize: '13px' }}>
                  <thead>
                    <tr style={{ backgroundColor: '#f8fafc', borderBottom: '2px solid #e2e8f0', color: '#475569' }}>
                      <th style={{ padding: '12px 16px' }}>Mã HP</th>
                      <th style={{ padding: '12px 16px' }}>Tên học phần</th>
                      <th style={{ padding: '12px 16px' }}>Lớp</th>
                      <th style={{ padding: '12px 16px' }}>Sĩ số</th>
                      <th style={{ padding: '12px 16px' }}>Lịch học</th>
                      <th style={{ padding: '12px 16px' }}>Phòng</th>
                      <th style={{ padding: '12px 16px' }}>Trạng thái</th>
                      <th style={{ padding: '12px 16px' }}>Thao tác</th>
                    </tr>
                  </thead>
                  <tbody>
                    {courses.map((c, i) => (
                      <tr key={i} style={{ borderBottom: '1px solid #f1f5f9' }}>
                        <td style={{ padding: '12px 16px', fontWeight: 700, color: '#2563eb', fontFamily: 'monospace' }}>{c.code}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 600, color: '#0f172a' }}>{c.name}</td>
                        <td style={{ padding: '12px 16px', color: '#64748b' }}>{c.classCode}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 600 }}>{c.students} SV</td>
                        <td style={{ padding: '12px 16px', color: '#64748b' }}>{c.schedule}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 600, color: '#0f172a' }}>{c.room}</td>
                        <td style={{ padding: '12px 16px' }}>
                          <span style={{ backgroundColor: '#ecfdf5', color: '#059669', padding: '3px 8px', borderRadius: '9999px', fontSize: '11px', fontWeight: 700 }}>
                            {c.status}
                          </span>
                        </td>
                        <td style={{ padding: '12px 16px' }}>
                          <button style={{ color: '#2563eb', fontWeight: 600, fontSize: '12px' }}>
                            Xem lớp →
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        );
      }

      if (activeMenu === 'Sinh viên') {
        const students = [
          { code: 'SV2024001', name: 'Trần Thị Mai Anh', classCode: 'K23-CNTT01', gpa: '8.7', attendance: '98%', status: 'Tốt', risk: false },
          { code: 'SV2024015', name: 'Lê Hoàng Nam', classCode: 'K23-CNTT01', gpa: '4.8', attendance: '72%', status: 'Cảnh báo vắng >20%', risk: true },
          { code: 'SV2024022', name: 'Phạm Thu Trang', classCode: 'K23-CNTT02', gpa: '5.1', attendance: '75%', status: 'Chưa nộp Lab 3 & 4', risk: true },
          { code: 'SV2024039', name: 'Nguyễn Quốc Cường', classCode: 'K23-CNTT02', gpa: '8.2', attendance: '95%', status: 'Tốt', risk: false },
          { code: 'SV2024041', name: 'Vũ Đức Thịnh', classCode: 'K23-CNTT03', gpa: '4.5', attendance: '68%', status: 'Điểm QT < 4.0', risk: true }
        ];

        return (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
            <div className="ui-card" style={{ padding: '24px' }}>
              <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginBottom: '20px' }}>
                <div>
                  <h2 style={{ fontSize: '18px', fontWeight: 800, color: '#0f172a', margin: 0 }}>
                    Quản lý Sinh viên & Theo dõi Chuyên cần (W08)
                  </h2>
                  <p style={{ fontSize: '13px', color: '#64748b', marginTop: '4px' }}>
                    Phát hiện sinh viên có nguy cơ học tập để giảng viên can thiệp kịp thời
                  </p>
                </div>
                <button
                  style={{
                    backgroundColor: '#ef4444',
                    color: '#ffffff',
                    padding: '8px 16px',
                    borderRadius: '8px',
                    fontWeight: 600,
                    fontSize: '13px',
                    display: 'flex',
                    alignItems: 'center',
                    gap: '6px'
                  }}
                >
                  <Mail size={16} />
                  <span>Gửi email nhắc nhở SV có nguy cơ</span>
                </button>
              </div>

              <div style={{ overflowX: 'auto' }}>
                <table style={{ width: '100%', borderCollapse: 'collapse', textAlign: 'left', fontSize: '13px' }}>
                  <thead>
                    <tr style={{ backgroundColor: '#f8fafc', borderBottom: '2px solid #e2e8f0', color: '#475569' }}>
                      <th style={{ padding: '12px 16px' }}>Mã SV</th>
                      <th style={{ padding: '12px 16px' }}>Họ và tên</th>
                      <th style={{ padding: '12px 16px' }}>Lớp</th>
                      <th style={{ padding: '12px 16px' }}>Điểm QT</th>
                      <th style={{ padding: '12px 16px' }}>Chuyên cần</th>
                      <th style={{ padding: '12px 16px' }}>Tình trạng</th>
                      <th style={{ padding: '12px 16px' }}>Hành động</th>
                    </tr>
                  </thead>
                  <tbody>
                    {students.map((s, i) => (
                      <tr key={i} style={{ borderBottom: '1px solid #f1f5f9', backgroundColor: s.risk ? '#fffbeb' : '#ffffff' }}>
                        <td style={{ padding: '12px 16px', fontWeight: 700, color: '#2563eb', fontFamily: 'monospace' }}>{s.code}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 600, color: '#0f172a' }}>{s.name}</td>
                        <td style={{ padding: '12px 16px', color: '#64748b' }}>{s.classCode}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 800, color: s.risk ? '#ef4444' : '#059669' }}>{s.gpa}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 600 }}>{s.attendance}</td>
                        <td style={{ padding: '12px 16px' }}>
                          <span
                            style={{
                              backgroundColor: s.risk ? '#fef2f2' : '#ecfdf5',
                              color: s.risk ? '#dc2626' : '#059669',
                              border: `1px solid ${s.risk ? '#fecaca' : '#a7f3d0'}`,
                              padding: '3px 8px',
                              borderRadius: '9999px',
                              fontSize: '11px',
                              fontWeight: 700,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: '4px'
                            }}
                          >
                            {s.risk && <AlertTriangle size={12} />}
                            {s.status}
                          </span>
                        </td>
                        <td style={{ padding: '12px 16px' }}>
                          <button style={{ color: '#2563eb', fontWeight: 600, fontSize: '12px', display: 'flex', alignItems: 'center', gap: '4px' }}>
                            <Mail size={13} />
                            <span>Nhắn tin</span>
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        );
      }
    }

    // 2. SINH VIÊN SUB-VIEWS
    if (currentRole === 'STUDENT') {
      if (activeMenu === 'Lớp học') {
        const studentClasses = [
          { code: 'IT3100', name: 'Lập trình Web nâng cao', credits: 3, lecturer: 'ThS. Lê Hoàng', room: 'P.A301', time: 'Thứ 2 (08:00 - 10:00)' },
          { code: 'IT2020', name: 'Cơ sở dữ liệu nâng cao', credits: 3, lecturer: 'TS. Vũ Minh', room: 'P.B203', time: 'Thứ 3 (10:00 - 12:00)' },
          { code: 'IT3150', name: 'Trí tuệ nhân tạo', credits: 3, lecturer: 'TS. Nguyễn Văn Minh', room: 'P.C102', time: 'Thứ 4 (14:00 - 16:00)' },
          { code: 'EN2100', name: 'Tiếng Anh chuyên ngành IT', credits: 2, lecturer: 'ThS. Trần Thu', room: 'P.A105', time: 'Thứ 5 (08:00 - 10:00)' },
          { code: 'IT4200', name: 'Kiến trúc máy tính & HĐH', credits: 3, lecturer: 'TS. Phạm Hùng', room: 'P.A205', time: 'Thứ 6 (08:00 - 10:00)' }
        ];

        return (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
            <div className="ui-card" style={{ padding: '24px' }}>
              <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginBottom: '20px' }}>
                <div>
                  <h2 style={{ fontSize: '18px', fontWeight: 800, color: '#0f172a', margin: 0 }}>
                    Lớp học phần đang theo học (Học kỳ 2, 2024 - 2025)
                  </h2>
                  <p style={{ fontSize: '13px', color: '#64748b', marginTop: '4px' }}>
                    Sinh viên: Trần Thị Mai Anh • MSSV: SV2024001 • Lớp: K23-CNTT01
                  </p>
                </div>
                <div style={{ backgroundColor: '#eff6ff', color: '#2563eb', padding: '6px 14px', borderRadius: '8px', fontSize: '12px', fontWeight: 700 }}>
                  Tổng số: 14 Tín chỉ
                </div>
              </div>

              <div style={{ overflowX: 'auto' }}>
                <table style={{ width: '100%', borderCollapse: 'collapse', textAlign: 'left', fontSize: '13px' }}>
                  <thead>
                    <tr style={{ backgroundColor: '#f8fafc', borderBottom: '2px solid #e2e8f0', color: '#475569' }}>
                      <th style={{ padding: '12px 16px' }}>Mã môn</th>
                      <th style={{ padding: '12px 16px' }}>Tên học phần</th>
                      <th style={{ padding: '12px 16px' }}>Số TC</th>
                      <th style={{ padding: '12px 16px' }}>Giảng viên</th>
                      <th style={{ padding: '12px 16px' }}>Phòng</th>
                      <th style={{ padding: '12px 16px' }}>Lịch học tuần</th>
                      <th style={{ padding: '12px 16px' }}>Tài liệu</th>
                    </tr>
                  </thead>
                  <tbody>
                    {studentClasses.map((c, i) => (
                      <tr key={i} style={{ borderBottom: '1px solid #f1f5f9' }}>
                        <td style={{ padding: '12px 16px', fontWeight: 700, color: '#2563eb', fontFamily: 'monospace' }}>{c.code}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 600, color: '#0f172a' }}>{c.name}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 700 }}>{c.credits} TC</td>
                        <td style={{ padding: '12px 16px', color: '#475569' }}>{c.lecturer}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 600 }}>{c.room}</td>
                        <td style={{ padding: '12px 16px', color: '#64748b' }}>{c.time}</td>
                        <td style={{ padding: '12px 16px' }}>
                          <button style={{ color: '#2563eb', fontWeight: 600, fontSize: '12px', display: 'flex', alignItems: 'center', gap: '4px' }}>
                            <Download size={13} />
                            <span>Tải Slide</span>
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        );
      }

      if (activeMenu === 'Điểm số') {
        const grades = [
          { code: 'IT3100', name: 'Lập trình Web nâng cao', credits: 3, midterm: '9.0', exam: '8.6', final: '8.8', letter: 'A', status: 'Đạt' },
          { code: 'IT2020', name: 'Cơ sở dữ liệu nâng cao', credits: 3, midterm: '8.5', exam: '8.0', final: '8.2', letter: 'B+', status: 'Đạt' },
          { code: 'IT3150', name: 'Trí tuệ nhân tạo', credits: 3, midterm: '8.8', exam: '8.3', final: '8.5', letter: 'A', status: 'Đạt' },
          { code: 'EN2100', name: 'Tiếng Anh chuyên ngành IT', credits: 2, midterm: '8.0', exam: '8.0', final: '8.0', letter: 'B+', status: 'Đạt' },
          { code: 'IT4200', name: 'Kiến trúc máy tính & HĐH', credits: 3, midterm: '8.0', exam: '7.6', final: '7.8', letter: 'B', status: 'Đạt' }
        ];

        return (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
            <div className="ui-card" style={{ padding: '24px' }}>
              <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginBottom: '20px' }}>
                <div>
                  <h2 style={{ fontSize: '18px', fontWeight: 800, color: '#0f172a', margin: 0 }}>
                    Bảng điểm học tập chi tiết (W10)
                  </h2>
                  <p style={{ fontSize: '13px', color: '#64748b', marginTop: '4px' }}>
                    Điểm trung bình tích lũy: <strong style={{ color: '#10b981', fontSize: '15px' }}>8.70 / 10</strong> (Xếp loại: Giỏi)
                  </p>
                </div>
                <button
                  style={{
                    backgroundColor: '#10b981',
                    color: '#ffffff',
                    padding: '8px 16px',
                    borderRadius: '8px',
                    fontWeight: 600,
                    fontSize: '13px',
                    display: 'flex',
                    alignItems: 'center',
                    gap: '6px'
                  }}
                >
                  <Download size={16} />
                  <span>Xuất bảng điểm PDF</span>
                </button>
              </div>

              <div style={{ overflowX: 'auto' }}>
                <table style={{ width: '100%', borderCollapse: 'collapse', textAlign: 'left', fontSize: '13px' }}>
                  <thead>
                    <tr style={{ backgroundColor: '#f8fafc', borderBottom: '2px solid #e2e8f0', color: '#475569' }}>
                      <th style={{ padding: '12px 16px' }}>Mã HP</th>
                      <th style={{ padding: '12px 16px' }}>Tên học phần</th>
                      <th style={{ padding: '12px 16px' }}>Số TC</th>
                      <th style={{ padding: '12px 16px' }}>Giữa kỳ</th>
                      <th style={{ padding: '12px 16px' }}>Cuối kỳ</th>
                      <th style={{ padding: '12px 16px' }}>Tổng kết</th>
                      <th style={{ padding: '12px 16px' }}>Điểm chữ</th>
                      <th style={{ padding: '12px 16px' }}>Kết quả</th>
                    </tr>
                  </thead>
                  <tbody>
                    {grades.map((g, i) => (
                      <tr key={i} style={{ borderBottom: '1px solid #f1f5f9' }}>
                        <td style={{ padding: '12px 16px', fontWeight: 700, color: '#2563eb', fontFamily: 'monospace' }}>{g.code}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 600, color: '#0f172a' }}>{g.name}</td>
                        <td style={{ padding: '12px 16px' }}>{g.credits} TC</td>
                        <td style={{ padding: '12px 16px', fontWeight: 600 }}>{g.midterm}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 600 }}>{g.exam}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 800, color: '#2563eb', fontSize: '14px' }}>{g.final}</td>
                        <td style={{ padding: '12px 16px', fontWeight: 800, color: '#059669' }}>{g.letter}</td>
                        <td style={{ padding: '12px 16px' }}>
                          <span style={{ backgroundColor: '#ecfdf5', color: '#059669', padding: '3px 8px', borderRadius: '9999px', fontSize: '11px', fontWeight: 700, display: 'inline-flex', alignItems: 'center', gap: '4px' }}>
                            <CheckCircle2 size={12} />
                            {g.status}
                          </span>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        );
      }
    }

    // 3. GENERIC FALLBACK FOR OTHER MENUS (Báo cáo, Thống kê, Cài đặt, Tài liệu, Hỗ trợ)
    return (
      <div className="ui-card" style={{ padding: '36px', textAlign: 'center' }}>
        <div
          style={{
            width: '64px',
            height: '64px',
            borderRadius: '16px',
            backgroundColor: '#eff6ff',
            color: '#2563eb',
            display: 'inline-flex',
            alignItems: 'center',
            justifyContent: 'center',
            marginBottom: '16px'
          }}
        >
          {activeMenu === 'Báo cáo' && <FileText size={32} />}
          {activeMenu === 'Cài đặt' && <Settings size={32} />}
          {activeMenu === 'Hỗ trợ' && <HelpCircle size={32} />}
          {activeMenu === 'Tài liệu' && <BookOpen size={32} />}
          {activeMenu === 'Thống kê' && <BarChart2 size={32} />}
          {activeMenu === 'Thống kê đào tạo' && <BarChart2 size={32} />}
          {activeMenu === 'Quản lý khoa/lớp' && <Users size={32} />}
        </div>
        <h2 style={{ fontSize: '20px', fontWeight: 800, color: '#0f172a', marginBottom: '8px' }}>
          Mục {activeMenu} ({currentUser.roleLabel})
        </h2>
        <p style={{ fontSize: '14px', color: '#64748b', maxWidth: '520px', margin: '0 auto 24px' }}>
          Chức năng <strong>{activeMenu}</strong> chuyên biệt cho vai trò {currentUser.roleLabel}. Đã tích hợp cấu trúc dữ liệu theo đúng chuẩn đào tạo ICTU.
        </p>
        <button
          onClick={() => setActiveMenu('Tổng quan')}
          style={{
            backgroundColor: '#2563eb',
            color: '#ffffff',
            padding: '10px 20px',
            borderRadius: '10px',
            fontWeight: 700,
            fontSize: '13px',
            display: 'inline-flex',
            alignItems: 'center',
            gap: '8px'
          }}
        >
          <ArrowLeft size={16} />
          <span>Quay lại Dashboard Tổng quan</span>
        </button>
      </div>
    );
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
      {/* SubView Navigation Breadcrumb */}
      <div
        style={{
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          padding: '12px 20px',
          backgroundColor: '#ffffff',
          borderRadius: '12px',
          border: '1px solid #e2e8f0',
          boxShadow: '0 1px 3px rgba(0,0,0,0.03)'
        }}
      >
        <div style={{ display: 'flex', alignItems: 'center', gap: '8px', fontSize: '13px' }}>
          <button
            onClick={() => setActiveMenu('Tổng quan')}
            style={{
              color: '#2563eb',
              fontWeight: 600,
              display: 'flex',
              alignItems: 'center',
              gap: '4px',
              padding: 0
            }}
          >
            <ArrowLeft size={16} />
            <span>Tổng quan</span>
          </button>
          <span style={{ color: '#cbd5e1' }}>/</span>
          <span style={{ color: '#0f172a', fontWeight: 700 }}>{activeMenu}</span>
          <span style={{ color: '#cbd5e1' }}>•</span>
          <span style={{ color: '#64748b' }}>Vai trò: <strong>{currentUser.roleLabel}</strong></span>
        </div>

        <button
          onClick={() => setActiveMenu('Tổng quan')}
          style={{
            fontSize: '12px',
            fontWeight: 600,
            color: '#64748b',
            backgroundColor: '#f1f5f9',
            padding: '4px 10px',
            borderRadius: '6px'
          }}
        >
          Về Trang chủ
        </button>
      </div>

      {/* Main SubView Content */}
      {renderContent()}
    </div>
  );
};
