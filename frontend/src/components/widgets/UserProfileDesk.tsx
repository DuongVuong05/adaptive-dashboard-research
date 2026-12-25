import React from 'react';
import { Calendar, User, Hash, GraduationCap, Building2, School, Plus, ShieldCheck } from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';

export const UserProfileDesk: React.FC = () => {
  const { currentRole, currentUser } = useDashboard();

  const getProfileData = () => {
    switch (currentRole) {
      case 'STUDENT':
        return {
          deskTitle: 'STUDENT PROFILE DESK • HỒ SƠ SINH VIÊN',
          subLabel: 'Thông tin học viên chính quy trường Đại học CNTT & Truyền thông',
          greeting: 'Xin chào, Mai Anh!',
          avatarUrl: 'https://images.unsplash.com/photo-1494790108377-be9c29b29330?auto=format&fit=crop&w=400&q=80',
          roleBadge: 'Sinh viên',
          fields: [
            { icon: User, label: 'Họ và tên', value: 'Trần Thị Mai Anh', isHighlight: true },
            { icon: Hash, label: 'Mã sinh viên', value: 'SV2024001', isCode: true },
            { icon: GraduationCap, label: 'Lớp', value: 'K23 - Công nghệ thông tin 01 (K23-CNTT01)' },
            { icon: Building2, label: 'Khoa', value: 'Khoa Công nghệ thông tin' },
            { icon: School, label: 'Trường', value: 'Trường Đại học Công nghệ Thông tin & Truyền thông (ICTU)' }
          ]
        };
      case 'LECTURER':
        return {
          deskTitle: 'FACULTY PROFILE DESK • HỒ SƠ GIẢNG VIÊN',
          subLabel: 'Cán bộ giảng dạy & Nghiên cứu khoa học',
          greeting: 'Xin chào, Thầy Nguyễn Văn Minh!',
          avatarUrl: 'https://images.unsplash.com/photo-1507003211169-0a1dd7228f2d?auto=format&fit=crop&w=400&q=80',
          roleBadge: 'Giảng viên',
          fields: [
            { icon: User, label: 'Họ và tên', value: 'Thầy Nguyễn Văn Minh', isHighlight: true },
            { icon: Hash, label: 'Mã giảng viên', value: 'CB2018045', isCode: true },
            { icon: GraduationCap, label: 'Bộ môn', value: 'Kỹ thuật phần mềm & Trí tuệ nhân tạo' },
            { icon: Building2, label: 'Khoa', value: 'Khoa Công nghệ thông tin' },
            { icon: School, label: 'Trường', value: 'Trường Đại học Công nghệ Thông tin & Truyền thông (ICTU)' }
          ]
        };
      case 'LEADERSHIP':
        return {
          deskTitle: 'LEADERSHIP PROFILE DESK • HỒ SƠ QUẢN LÝ',
          subLabel: 'Ban Giám hiệu & Lãnh đạo Đào tạo toàn trường',
          greeting: 'Xin chào, TS. Nguyễn Văn Minh!',
          avatarUrl: 'https://images.unsplash.com/photo-1534528741775-53994a69daeb?auto=format&fit=crop&w=400&q=80',
          roleBadge: 'Lãnh đạo',
          fields: [
            { icon: User, label: 'Họ và tên', value: 'TS. Nguyễn Văn Minh', isHighlight: true },
            { icon: Hash, label: 'Mã cán bộ', value: 'BGH2015001', isCode: true },
            { icon: GraduationCap, label: 'Chức vụ', value: 'Trưởng khoa / Lãnh đạo Đào tạo' },
            { icon: Building2, label: 'Khoa', value: 'Khoa Công nghệ thông tin' },
            { icon: School, label: 'Trường', value: 'Trường Đại học Công nghệ Thông tin & Truyền thông (ICTU)' }
          ]
        };
    }
  };

  const data = getProfileData();

  return (
    <div
      className="ui-card"
      style={{
        padding: '24px 28px',
        backgroundColor: '#ffffff',
        border: '1px solid #e2e8f0',
        borderRadius: '16px',
        boxShadow: '0 2px 10px rgba(15, 23, 42, 0.04)',
        display: 'flex',
        flexDirection: 'column',
        gap: '20px'
      }}
    >
      {/* 1. Header Bar: Tiêu đề danh mục + Lời chào & Ngày tháng */}
      <div
        style={{
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          flexWrap: 'wrap',
          gap: '12px',
          paddingBottom: '14px',
          borderBottom: '1px solid #f1f5f9'
        }}
      >
        <div>
          <div
            style={{
              fontSize: '13px',
              fontWeight: 800,
              letterSpacing: '0.06em',
              color: '#475569',
              textTransform: 'uppercase',
              display: 'flex',
              alignItems: 'center',
              gap: '8px'
            }}
          >
            <span>{data.deskTitle}</span>
            <span
              style={{
                fontSize: '11px',
                fontWeight: 700,
                color: '#2563eb',
                backgroundColor: '#eff6ff',
                padding: '2px 8px',
                borderRadius: '9999px',
                textTransform: 'none'
              }}
            >
              {data.roleBadge}
            </span>
          </div>
          <div style={{ fontSize: '12px', color: '#94a3b8', marginTop: '2px' }}>
            {data.subLabel}
          </div>
        </div>

        {/* Lời chào & Ngày tháng */}
        <div style={{ display: 'flex', alignItems: 'center', gap: '16px' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
            <span style={{ fontSize: '20px' }}>👋</span>
            <span style={{ fontSize: '18px', fontWeight: 800, color: '#0f172a' }}>
              {data.greeting}
            </span>
          </div>

          <div
            style={{
              backgroundColor: '#f8fafc',
              border: '1px solid #e2e8f0',
              borderRadius: '12px',
              padding: '6px 14px',
              display: 'flex',
              alignItems: 'center',
              gap: '8px',
              fontSize: '12px',
              color: '#475569'
            }}
          >
            <Calendar size={15} color="#2563eb" />
            <span style={{ fontWeight: 700, color: '#0f172a' }}>Thứ Hai, 28/04/2025</span>
            <span style={{ color: '#cbd5e1' }}>•</span>
            <span style={{ color: '#64748b' }}>Học kỳ 2 (2024 - 2025)</span>
          </div>
        </div>
      </div>

      {/* 2. Body: Chia làm đôi rõ ràng (Trái: Ảnh to nổi bật - Phải: 5 thông tin cốt lõi Họ tên, Mã SV, Lớp, Khoa, Trường) */}
      <div
        style={{
          display: 'grid',
          gridTemplateColumns: 'auto 1fr',
          gap: '32px',
          alignItems: 'center'
        }}
      >
        {/* Bên Trái: Ảnh đại diện TO, NỔI BẬT, sắc nét theo đúng yêu cầu ("đừng để nhỏ quá") */}
        <div
          style={{
            position: 'relative',
            flexShrink: 0
          }}
        >
          <div
            style={{
              width: '210px',
              height: '210px',
              borderRadius: '18px',
              overflow: 'hidden',
              border: '3px solid #e2e8f0',
              boxShadow: '0 8px 24px rgba(15, 23, 42, 0.1)',
              backgroundColor: '#f1f5f9'
            }}
          >
            <div
              aria-label={currentUser.name}
              style={{
                width: '100%',
                height: '100%',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                background: 'linear-gradient(135deg, #eff6ff 0%, #dbeafe 100%)',
                color: '#1d4ed8',
                fontSize: '64px',
                fontWeight: 800,
                letterSpacing: '0.04em',
                userSelect: 'none'
              }}
            >
              {(() => {
                const parts = (currentUser.name || 'U').trim().split(/\s+/).filter(Boolean);
                if (parts.length === 0) return 'U';
                if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
                return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
              })()}
            </div>
          </div>

          {/* Huy hiệu đỏ dấu + trên góc trái chuẩn theo ảnh mẫu */}
          <div
            style={{
              position: 'absolute',
              top: '-8px',
              left: '-8px',
              width: '30px',
              height: '30px',
              borderRadius: '50%',
              backgroundColor: '#ffffff',
              border: '2.5px solid #ef4444',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              color: '#ef4444',
              boxShadow: '0 2px 6px rgba(0,0,0,0.12)'
            }}
          >
            <Plus size={16} strokeWidth={3} />
          </div>

          {/* Huy hiệu xác thực phía góc dưới */}
          <div
            style={{
              position: 'absolute',
              bottom: '10px',
              right: '10px',
              backgroundColor: 'rgba(15, 23, 42, 0.75)',
              backdropFilter: 'blur(6px)',
              color: '#ffffff',
              borderRadius: '9999px',
              padding: '4px 10px',
              fontSize: '11px',
              fontWeight: 700,
              display: 'flex',
              alignItems: 'center',
              gap: '4px',
              border: '1px solid rgba(255,255,255,0.2)'
            }}
          >
            <ShieldCheck size={13} color="#10b981" />
            <span>Chính quy</span>
          </div>
        </div>

        {/* Bên Phải: Danh sách thông tin cốt lõi (Họ tên, Mã sinh viên, Lớp, Khoa, Trường) rộng rãi, thoáng đãng */}
        <div
          style={{
            display: 'flex',
            flexDirection: 'column',
            gap: '10px',
            justifyContent: 'center'
          }}
        >
          {data.fields.map((f, idx) => {
            const IconComponent = f.icon;
            return (
              <div
                key={idx}
                style={{
                  backgroundColor: f.isHighlight ? '#f0fdf4' : '#f8fafc',
                  border: f.isHighlight ? '1px solid #bbf7d0' : '1px solid #e2e8f0',
                  borderRadius: '12px',
                  padding: '11px 18px',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'space-between',
                  gap: '16px',
                  boxShadow: '0 1px 3px rgba(0,0,0,0.02)',
                  transition: 'background-color 0.15s ease'
                }}
              >
                {/* Nhãn + Icon */}
                <div style={{ display: 'flex', alignItems: 'center', gap: '10px', minWidth: '130px' }}>
                  <div
                    style={{
                      width: '28px',
                      height: '28px',
                      borderRadius: '8px',
                      backgroundColor: f.isHighlight ? '#dcfce7' : '#eff6ff',
                      color: f.isHighlight ? '#16a34a' : '#2563eb',
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'center',
                      flexShrink: 0
                    }}
                  >
                    <IconComponent size={15} />
                  </div>
                  <span style={{ fontSize: '13px', color: '#64748b', fontWeight: 600 }}>
                    {f.label}:
                  </span>
                </div>

                {/* Giá trị hiển thị đậm, to, nổi bật */}
                <span
                  style={{
                    fontSize: f.isHighlight ? '16px' : '14px',
                    fontWeight: 700,
                    color: f.isHighlight ? '#0f172a' : '#1e293b',
                    textAlign: 'right',
                    letterSpacing: f.isCode ? '0.04em' : 'normal',
                    backgroundColor: f.isCode ? '#ffffff' : 'transparent',
                    padding: f.isCode ? '2px 8px' : '0',
                    borderRadius: f.isCode ? '6px' : '0',
                    border: f.isCode ? '1px solid #e2e8f0' : 'none'
                  }}
                >
                  {f.value}
                </span>
              </div>
            );
          })}
        </div>
      </div>
    </div>
  );
};
