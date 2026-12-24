import React, { useState, useRef, useEffect } from 'react';
import { Search, Bell, FlaskConical, Menu, Sun, Moon, ShieldCheck, LogOut } from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';
import { useAuth } from '../../context/AuthContext';
import { DashboardMode } from '../../types';
import { ExperimentModal } from '../modals/ExperimentModal';

export const Header: React.FC = () => {
  const {
    currentRole,
    currentUser,
    dashboardMode,
    requestDashboardMode,
    experimentModeControlled,
    experimentSessionLayoutMode,
    searchQuery,
    setSearchQuery,
    logInteraction,
    setIsLoggerOpen,
    isLoggerOpen,
    interactionLogs,
    isSidebarCollapsed,
    toggleSidebar,
    theme,
    toggleTheme
  } = useDashboard();

  const { logout } = useAuth();
  const [isExperimentOpen, setIsExperimentOpen] = useState(false);
  const searchDebounceTimerRef = useRef<number | null>(null);

  useEffect(() => {
    return () => {
      if (searchDebounceTimerRef.current !== null) {
        window.clearTimeout(searchDebounceTimerRef.current);
      }
    };
  }, []);

  const getSearchPlaceholder = () => {
    switch (currentRole) {
      case 'LEADERSHIP':
        return 'Tìm kiếm thông tin (khóa học, khoa, lớp...)';
      case 'LECTURER':
        return 'Tìm kiếm khóa học, sinh viên, bài giảng...';
      case 'STUDENT':
        return 'Tìm kiếm bài học, tài liệu, thời khóa biểu...';
    }
  };

  const modes: { key: DashboardMode; label: string; tooltip: string }[] = [
    { key: 'D0', label: 'D0: Cố định', tooltip: 'Bố cục tham chiếu tĩnh, không đổi theo tương tác' },
    { key: 'D1', label: 'D1: Vai trò', tooltip: 'Bố cục chuẩn mặc định theo vai trò' },
    { key: 'D2', label: 'D2: Thích ứng', tooltip: 'Cá nhân hóa theo vai trò và hành vi tương tác' }
  ];

  return (
    <>
      <header className="app-header">
        {/* Left: Hamburger Menu Button (☰) & Search Input */}
        <div style={{ display: 'flex', alignItems: 'center', gap: '14px', flex: 1, maxWidth: '440px' }}>
          <button
            onClick={() => {
              toggleSidebar();
              logInteraction('CLICK', 'TOGGLE_SIDEBAR', { isCollapsed: !isSidebarCollapsed, isMetaAction: true });
            }}
            style={{
              width: '38px',
              height: '38px',
              borderRadius: '10px',
              border: '1px solid var(--border-card)',
              backgroundColor: 'var(--bg-card)',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              color: 'var(--text-heading)',
              cursor: 'pointer',
              transition: 'all 0.15s ease',
              boxShadow: '0 1px 3px rgba(0, 0, 0, 0.04)',
              flexShrink: 0
            }}
            title={isSidebarCollapsed ? 'Mở rộng menu thanh bên' : 'Thu gọn menu thanh bên'}
            onMouseEnter={e => {
              e.currentTarget.style.opacity = '0.85';
            }}
            onMouseLeave={e => {
              e.currentTarget.style.opacity = '1';
            }}
          >
            <Menu size={20} strokeWidth={2.4} />
          </button>

          {/* Pill-shaped Search Input */}
          <div style={{ position: 'relative', width: '100%', maxWidth: '380px' }}>
            <Search
              size={18}
              style={{
                position: 'absolute',
                left: '16px',
                top: '50%',
                transform: 'translateY(-50%)',
                color: '#94a3b8'
              }}
            />
            <input
              type="text"
              value={searchQuery}
              onChange={e => {
                const nextQuery = e.target.value;
                setSearchQuery(nextQuery);
                if (searchDebounceTimerRef.current !== null) {
                  window.clearTimeout(searchDebounceTimerRef.current);
                }
                if (nextQuery.trim().length > 2) {
                  searchDebounceTimerRef.current = window.setTimeout(() => {
                    logInteraction('SEARCH', undefined, { query: nextQuery.trim(), isMetaAction: true });
                  }, 450);
                }
              }}
              placeholder={getSearchPlaceholder()}
              style={{
                width: '100%',
                padding: '9px 16px 9px 44px',
                backgroundColor: '#f1f5f9',
                border: '1px solid transparent',
                borderRadius: '9999px',
                fontSize: '13px',
                color: '#0f172a',
                outline: 'none',
                transition: 'all 0.2s ease'
              }}
              onFocus={e => {
                e.currentTarget.style.backgroundColor = '#ffffff';
                e.currentTarget.style.borderColor = '#2563eb';
                e.currentTarget.style.boxShadow = '0 0 0 3px rgba(37, 99, 235, 0.1)';
              }}
              onBlur={e => {
                e.currentTarget.style.backgroundColor = '#f1f5f9';
                e.currentTarget.style.borderColor = 'transparent';
                e.currentTarget.style.boxShadow = 'none';
              }}
            />
          </div>
        </div>

        {/* Right Section: Verified Role Badge + Condition Switcher (D0/D1/D2) + Experiment Runner + Logout */}
        <div style={{ display: 'flex', alignItems: 'center', gap: '10px', flexWrap: 'wrap' }}>
          {/* 1. Read-Only Verified Role Badge (Role switching from Header is locked per P0 security) */}
          <div
            style={{
              display: 'flex',
              alignItems: 'center',
              gap: '6px',
              backgroundColor: '#eff6ff',
              borderRadius: '9999px',
              padding: '5px 12px',
              border: '1px solid #bfdbfe',
              fontSize: '12px',
              fontWeight: 700,
              color: '#1d4ed8'
            }}
            title="Vai trò được xác thực bởi Backend JWT (Không thể tự ý thay đổi trên Client)"
          >
            <ShieldCheck size={14} color="#2563eb" />
            <span>Vai trò: {currentUser.roleLabel}</span>
          </div>

          {/* 2. Research Conditions Switcher (D0 / D1 / D2) */}
          <div
            style={{
              display: 'flex',
              alignItems: 'center',
              backgroundColor: '#f8fafc',
              borderRadius: '9999px',
              padding: '2px',
              border: '1px solid #cbd5e1'
            }}
          >
            {modes.map(m => {
              const isSelected = dashboardMode === m.key;
              // Phase 4.3B (Batch B1, ESC-01): during a controlled session, only the server-assigned
              // condition's mode can be selected — the experiment owns the mode switcher.
              const isLockedByExperiment = experimentModeControlled && m.key !== experimentSessionLayoutMode;
              const modeColor = m.key === 'D2' ? '#10b981' : m.key === 'D1' ? '#2563eb' : '#64748b';
              return (
                <button
                  key={m.key}
                  onClick={() => {
                    const applied = requestDashboardMode(m.key);
                    if (applied) {
                      logInteraction('CLICK', `MODE_SWITCH_${m.key}`, { isMetaAction: true });
                    }
                  }}
                  title={
                    isLockedByExperiment
                      ? 'Chế độ do thực nghiệm kiểm soát — chỉ cho phép điều kiện hiện hành của phiên.'
                      : m.tooltip
                  }
                  style={{
                    padding: '4px 10px',
                    borderRadius: '9999px',
                    fontSize: '11px',
                    fontWeight: isSelected ? 800 : 600,
                    backgroundColor: isSelected ? modeColor : 'transparent',
                    color: isSelected ? '#ffffff' : '#475569',
                    boxShadow: isSelected ? '0 1px 3px rgba(0,0,0,0.12)' : 'none',
                    transition: 'all 0.15s ease',
                    border: 'none',
                    cursor: isLockedByExperiment ? 'not-allowed' : 'pointer',
                    opacity: isLockedByExperiment ? 0.45 : 1
                  }}
                >
                  {m.label}
                </button>
              );
            })}
          </div>

          {/* Phase 4.3B (Batch B1, ESC-01): notice shown while the experiment controls the mode */}
          {experimentModeControlled && (
            <span
              style={{
                fontSize: '10.5px',
                fontWeight: 700,
                color: '#b45309',
                backgroundColor: '#fef3c7',
                padding: '3px 8px',
                borderRadius: '9999px',
                border: '1px solid #fcd34d',
                whiteSpace: 'nowrap'
              }}
              title="Chế độ do thực nghiệm kiểm soát — chỉ cho phép điều kiện hiện hành của phiên."
            >
              🔒 Chế độ do thực nghiệm kiểm soát
            </span>
          )}

          {/* 3. Experiment Runner Button */}
          <button
            onClick={() => {
              setIsExperimentOpen(true);
              logInteraction('CLICK', 'OPEN_EXPERIMENT_MODAL', { isMetaAction: true });
            }}
            style={{
              display: 'flex',
              alignItems: 'center',
              gap: '6px',
              padding: '5px 12px',
              borderRadius: '9999px',
              backgroundColor: '#fdf2f8',
              border: '1px solid #f472b6',
              fontSize: '12px',
              fontWeight: 700,
              color: '#db2777',
              cursor: 'pointer',
              transition: 'all 0.15s ease'
            }}
            title="Mở bảng điều khiển tác vụ đo lường T1-T4 cho nghiên cứu"
          >
            <FlaskConical size={14} />
            <span>Thực nghiệm (T1–T4)</span>
          </button>

          {/* 4. Research Stream Events Trigger */}
          <button
            onClick={() => setIsLoggerOpen(!isLoggerOpen)}
            style={{
              display: 'flex',
              alignItems: 'center',
              gap: '6px',
              padding: '5px 10px',
              borderRadius: '9999px',
              backgroundColor: isLoggerOpen ? '#eff6ff' : '#f8fafc',
              border: '1px solid #e2e8f0',
              fontSize: '11px',
              fontWeight: 600,
              color: isLoggerOpen ? '#2563eb' : '#64748b',
              cursor: 'pointer'
            }}
            title="Xem luồng sự kiện hành vi tương tác người dùng"
          >
            <span style={{ width: '7px', height: '7px', borderRadius: '50%', backgroundColor: '#10b981' }} />
            <span>Log ({interactionLogs.length})</span>
          </button>

          {/* 5. Notification Bell */}
          <button
            onClick={() => logInteraction('CLICK', 'HEADER_NOTIFICATION', { isMetaAction: true })}
            style={{
              position: 'relative',
              width: '34px',
              height: '34px',
              borderRadius: '50%',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              color: '#475569',
              backgroundColor: '#ffffff',
              border: '1px solid #e2e8f0',
              cursor: 'pointer'
            }}
            title="Thông báo"
          >
            <Bell size={18} />
          </button>

          {/* 6. Theme Switcher (Dark / Light Mode Toggle) */}
          <button
            onClick={() => {
              toggleTheme();
              logInteraction('CLICK', 'THEME_TOGGLE', { targetTheme: theme === 'light' ? 'dark' : 'light', isMetaAction: true });
            }}
            style={{
              width: '34px',
              height: '34px',
              borderRadius: '50%',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              color: theme === 'dark' ? '#fbbf24' : '#475569',
              backgroundColor: theme === 'dark' ? '#1e293b' : '#ffffff',
              border: `1px solid ${theme === 'dark' ? '#334155' : '#e2e8f0'}`,
              cursor: 'pointer',
              transition: 'all 0.2s ease',
              boxShadow: '0 1px 3px rgba(0,0,0,0.05)'
            }}
            title={theme === 'dark' ? 'Chuyển sang Chế độ Sáng' : 'Chuyển sang Chế độ Tối'}
          >
            {theme === 'dark' ? <Sun size={18} /> : <Moon size={18} />}
          </button>

          {/* 7. Logout Button */}
          <button
            onClick={() => logout()}
            style={{
              display: 'flex',
              alignItems: 'center',
              gap: '6px',
              padding: '6px 12px',
              borderRadius: '9999px',
              backgroundColor: '#fef2f2',
              border: '1px solid #fecaca',
              fontSize: '12px',
              fontWeight: 700,
              color: '#dc2626',
              cursor: 'pointer',
              transition: 'all 0.15s ease'
            }}
            title="Đăng xuất khỏi phiên làm việc"
          >
            <LogOut size={14} />
            <span>Đăng xuất</span>
          </button>
        </div>
      </header>

      {/* Experiment Runner Modal */}
      <ExperimentModal isOpen={isExperimentOpen} onClose={() => setIsExperimentOpen(false)} />
    </>
  );
};
