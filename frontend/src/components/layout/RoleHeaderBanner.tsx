import React, { useState } from 'react';
import { Download, ChevronDown } from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';

export const RoleHeaderBanner: React.FC = () => {
  const { currentRole, currentUser, logInteraction } = useDashboard();
  const [selectedSemester, setSelectedSemester] = useState('Học kỳ 2 (2024 - 2025)');

  const getRoleConfig = () => {
    switch (currentRole) {
      case 'LEADERSHIP':
        return {
          actionText: 'Xuất báo cáo điều hành',
          actionKey: 'EXPORT_LEADERSHIP_REPORT'
        };
      case 'LECTURER':
        return {
          actionText: 'Xuất báo cáo giảng dạy',
          actionKey: 'EXPORT_LECTURER_REPORT'
        };
      case 'STUDENT':
        return {
          actionText: 'In bảng điểm học vụ',
          actionKey: 'PRINT_STUDENT_TRANSCRIPT'
        };
    }
  };

  const config = getRoleConfig();

  const handleActionClick = () => {
    logInteraction('CLICK', config.actionKey, { role: currentRole, semester: selectedSemester });
    alert(`Đang xử lý: ${config.actionText} cho ${currentUser.name} (${selectedSemester})`);
  };

  return (
    <div
      style={{
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'flex-end',
        flexWrap: 'wrap',
        gap: '12px',
        marginBottom: '4px'
      }}
    >
      {/* Semester Selector Dropdown */}
      <div style={{ position: 'relative' }}>
        <select
          value={selectedSemester}
          onChange={e => {
            setSelectedSemester(e.target.value);
            logInteraction('FILTER', 'SEMESTER_SELECT', { semester: e.target.value });
          }}
          style={{
            appearance: 'none',
            WebkitAppearance: 'none',
            padding: '8px 34px 8px 14px',
            backgroundColor: 'var(--bg-card)',
            border: '1px solid var(--border-card)',
            borderRadius: '10px',
            fontSize: '13px',
            fontWeight: 600,
            color: 'var(--text-heading)',
            cursor: 'pointer',
            outline: 'none',
            boxShadow: '0 1px 2px rgba(0, 0, 0, 0.04)',
            transition: 'all 0.15s ease'
          }}
        >
          <option value="Học kỳ 2 (2024 - 2025)">Học kỳ 2 (2024 - 2025)</option>
          <option value="Học kỳ 1 (2024 - 2025)">Học kỳ 1 (2024 - 2025)</option>
          <option value="Học kỳ Hè (2023 - 2024)">Học kỳ Hè (2023 - 2024)</option>
        </select>
        <ChevronDown
          size={14}
          color="var(--text-muted)"
          style={{
            position: 'absolute',
            right: '12px',
            top: '50%',
            transform: 'translateY(-50%)',
            pointerEvents: 'none'
          }}
        />
      </div>

      {/* Export Report Action Button */}
      <button
        onClick={handleActionClick}
        style={{
          display: 'flex',
          alignItems: 'center',
          gap: '8px',
          backgroundColor: '#2563eb',
          color: '#ffffff',
          padding: '9px 18px',
          borderRadius: '10px',
          fontSize: '13px',
          fontWeight: 700,
          cursor: 'pointer',
          transition: 'all 0.2s ease',
          boxShadow: '0 2px 8px rgba(37, 99, 235, 0.25)',
          border: 'none',
          whiteSpace: 'nowrap'
        }}
        onMouseEnter={e => {
          e.currentTarget.style.backgroundColor = '#1d4ed8';
          e.currentTarget.style.transform = 'translateY(-1px)';
        }}
        onMouseLeave={e => {
          e.currentTarget.style.backgroundColor = '#2563eb';
          e.currentTarget.style.transform = 'translateY(0)';
        }}
      >
        <Download size={15} strokeWidth={2.4} />
        <span>{config.actionText}</span>
      </button>
    </div>
  );
};
