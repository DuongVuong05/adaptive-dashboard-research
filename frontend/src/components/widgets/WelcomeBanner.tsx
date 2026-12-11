import React from 'react';
import { Calendar } from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';

export const WelcomeBanner: React.FC = () => {
  const { currentRole } = useDashboard();

  const getGreeting = () => {
    switch (currentRole) {
      case 'LEADERSHIP':
        return 'Xin chào, TS. Nguyễn Văn Minh!';
      case 'LECTURER':
        return 'Xin chào, Thầy Nguyễn Văn Minh!';
      case 'STUDENT':
        return 'Xin chào, Mai Anh!';
    }
  };

  return (
    <div
      className="ui-card"
      style={{
        padding: '16px 28px',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'space-between',
        background: '#ffffff',
        gap: '24px'
      }}
    >
      {/* 1. Left: Greeting text only (đã bỏ phụ đề chữ bên dưới theo yêu cầu) */}
      <div style={{ display: 'flex', alignItems: 'center', gap: '10px', flexShrink: 0 }}>
        <h1
          style={{
            fontSize: '22px',
            fontWeight: 800,
            color: '#0f172a',
            display: 'flex',
            alignItems: 'center',
            gap: '10px',
            margin: 0,
            whiteSpace: 'nowrap'
          }}
        >
          <span>👋</span>
          <span>{getGreeting()}</span>
        </h1>
      </div>

      {/* 2. Center: Ảnh bìa khuôn viên ICTU thực tế, hiển thị sạch và rõ nét, không đè chữ */}
      <div
        style={{
          flex: 1,
          maxWidth: '520px',
          height: '82px',
          borderRadius: '12px',
          overflow: 'hidden',
          boxShadow: '0 2px 8px rgba(0, 0, 0, 0.06)',
          border: '1px solid #e2e8f0'
        }}
      >
        <img
          src="/images/campus-ictu.jpg"
          alt="Trường Đại học Công nghệ Thông tin & Truyền thông - ICTU"
          style={{
            width: '100%',
            height: '100%',
            objectFit: 'cover',
            objectPosition: 'center 45%',
            display: 'block'
          }}
        />
      </div>

      {/* 3. Right: Date Badge Card */}
      <div
        style={{
          backgroundColor: '#ffffff',
          border: '1px solid #e2e8f0',
          borderRadius: '14px',
          padding: '10px 18px',
          display: 'flex',
          alignItems: 'center',
          gap: '12px',
          boxShadow: '0 2px 6px rgba(0, 0, 0, 0.03)',
          flexShrink: 0
        }}
      >
        <div
          style={{
            width: '36px',
            height: '36px',
            borderRadius: '10px',
            backgroundColor: '#eff6ff',
            color: '#2563eb',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center'
          }}
        >
          <Calendar size={18} />
        </div>
        <div>
          <div style={{ fontSize: '13px', fontWeight: 700, color: '#0f172a', lineHeight: 1.2 }}>
            Thứ Hai, 28/04/2025
          </div>
          <div style={{ fontSize: '12px', color: '#64748b', marginTop: '2px', lineHeight: 1.2 }}>
            Học kỳ: 2024 - 2025 HK2
          </div>
        </div>
      </div>
    </div>
  );
};
