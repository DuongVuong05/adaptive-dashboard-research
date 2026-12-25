import React from 'react';
import {
  GraduationCap,
  Home,
  BarChart2,
  Users,
  FileText,
  Settings,
  HelpCircle,
  LogOut,
  Sparkles,
  BookOpen,
  ShieldCheck,
  UserPlus
} from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';
import { useAuth } from '../../context/AuthContext';
import { DashboardMode } from '../../types';

// Các menu phụ hiển thị dữ liệu mock (RoleSubView) bị khóa khi đang có phiên
// thực nghiệm — người tham gia chỉ thao tác trên màn hình Tổng quan.
const EXPERIMENT_LOCKED_MENUS: Record<string, string[]> = {
  LEADERSHIP: ['Thống kê đào tạo', 'Quản lý khoa/lớp', 'Báo cáo'],
  LECTURER: ['Khóa học', 'Sinh viên', 'Thống kê', 'Báo cáo'],
  STUDENT: ['Lớp học', 'Điểm số', 'Tài liệu']
};

export const Sidebar: React.FC = () => {
  const {
    currentRole,
    dashboardMode,
    requestDashboardMode,
    experimentModeControlled,
    experimentSessionLayoutMode,
    currentUser,
    logInteraction,
    isSidebarCollapsed,
    activeMenu,
    setActiveMenu,
    hasActiveExperimentSession
  } = useDashboard();

  const { user: authUser, logout } = useAuth();
  const isAdmin = authUser?.activeRole === 'ADMIN' || authUser?.roles?.includes('ADMIN');

  const getMenuItems = () => {
    switch (currentRole) {
      case 'LEADERSHIP':
        return [
          { label: 'Tổng quan', icon: Home },
          ...(isAdmin ? [{ label: 'Quản lý tài khoản', icon: Users }] : []),
          ...(isAdmin ? [{ label: 'Quản lý người dùng (Import)', icon: UserPlus }] : []),
          { label: 'Thống kê đào tạo', icon: BarChart2 },
          { label: 'Nghiên cứu (M10)', icon: Sparkles },
          { label: 'Quản lý khoa/lớp', icon: Users },
          { label: 'Báo cáo', icon: FileText },
          { label: 'Cài đặt', icon: Settings }
        ];
      case 'LECTURER':
        return [
          { label: 'Tổng quan', icon: Home },
          { label: 'Khóa học', icon: BookOpen },
          { label: 'Sinh viên', icon: Users },
          { label: 'Thống kê', icon: BarChart2 },
          { label: 'Báo cáo', icon: FileText },
          { label: 'Cài đặt', icon: Settings }
        ];
      case 'STUDENT':
        return [
          { label: 'Tổng quan', icon: Home },
          { label: 'Lớp học', icon: BookOpen },
          { label: 'Điểm số', icon: BarChart2 },
          { label: 'Tài liệu', icon: FileText },
          { label: 'Hỗ trợ', icon: HelpCircle },
          { label: 'Cài đặt', icon: Settings }
        ];
    }
  };

  const handleModeChange = (mode: DashboardMode) => {
    // Mode switch is gated by the experiment when a controlled
    // session is active — only the server-assigned current condition is allowed.
    const applied = requestDashboardMode(mode);
    if (applied) {
      logInteraction('CLICK', 'DASHBOARD_MODE_SWITCHER', { targetMode: mode, isMetaAction: true });
    }
  };

  const menuItems = getMenuItems();

  return (
    <aside className={`sidebar ${isSidebarCollapsed ? 'collapsed' : ''}`}>
      {/* 1. App Logo: Adaptive Dashboard trên nền xanh dương */}
      <div
        style={{
          padding: isSidebarCollapsed ? '24px 0 18px' : '24px 20px 18px',
          display: 'flex',
          alignItems: 'center',
          justifyContent: isSidebarCollapsed ? 'center' : 'flex-start',
          gap: '12px'
        }}
        title="Adaptive Dashboard"
      >
        <div
          style={{
            width: '40px',
            height: '40px',
            backgroundColor: '#ffffff',
            borderRadius: '12px',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            color: '#0284c7',
            flexShrink: 0,
            boxShadow: '0 2px 8px rgba(0, 0, 0, 0.12)'
          }}
        >
          <GraduationCap size={24} color="#0284c7" />
        </div>
        {!isSidebarCollapsed && (
          <div>
            <div style={{ fontWeight: 800, fontSize: '15px', color: '#ffffff', lineHeight: 1.2 }}>
              Adaptive
            </div>
            <div style={{ fontWeight: 600, fontSize: '14px', color: '#e0f2fe', lineHeight: 1.2 }}>
              Dashboard
            </div>
          </div>
        )}
      </div>

      {/* 2. User Profile Card: Read-only verified role (Role switching from Sidebar disabled per P0 security) */}
      <div
        style={{
          margin: isSidebarCollapsed ? '4px 8px 16px' : '4px 14px 16px',
          display: 'flex',
          alignItems: 'center',
          justifyContent: isSidebarCollapsed ? 'center' : 'flex-start',
          gap: '12px',
          padding: isSidebarCollapsed ? '8px 4px' : '10px 12px',
          borderRadius: '12px',
          transition: 'all 0.2s ease',
          backgroundColor: 'rgba(255, 255, 255, 0.14)',
          border: '1px solid rgba(255, 255, 255, 0.22)'
        }}
        title={`Tài khoản xác thực: ${currentUser.name} (${currentUser.roleLabel})`}
      >
        <div
          aria-label={currentUser.name}
          style={{
            width: '38px',
            height: '38px',
            borderRadius: '50%',
            flexShrink: 0,
            border: '1.5px solid rgba(255, 255, 255, 0.55)',
            backgroundColor: 'rgba(255, 255, 255, 0.22)',
            color: '#ffffff',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            fontSize: '13.5px',
            fontWeight: 800,
            letterSpacing: '0.03em',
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
        {!isSidebarCollapsed && (
          <div style={{ flex: 1, minWidth: 0 }}>
            <div
              style={{
                fontSize: '13px',
                fontWeight: 700,
                color: '#ffffff',
                whiteSpace: 'nowrap',
                overflow: 'hidden',
                textOverflow: 'ellipsis'
              }}
            >
              {currentUser.name}
            </div>
            <div style={{ marginTop: '3px', display: 'flex', alignItems: 'center', gap: '6px' }}>
              <span
                style={{
                  display: 'inline-block',
                  backgroundColor: '#f59e0b',
                  color: '#1e1b4b',
                  fontSize: '11px',
                  fontWeight: 800,
                  padding: '1px 8px',
                  borderRadius: '9999px'
                }}
              >
                {currentUser.roleLabel}
              </span>
              <ShieldCheck size={12} color="#e0f2fe" />
            </div>
          </div>
        )}
      </div>

      {/* 3. Navigation Menu Items: Nền trắng chữ xanh khi active, nhãn trắng nhạt khi chưa chọn */}
      <div
        style={{
          flex: 1,
          padding: isSidebarCollapsed ? '0 8px' : '0 14px',
          display: 'flex',
          flexDirection: 'column',
          gap: '6px'
        }}
      >
        {menuItems.map((item, idx) => {
          const Icon = item.icon;
          const isActive = activeMenu === item.label;
          // Khóa các menu phụ hiển thị dữ liệu mock (RoleSubView) khi đang có phiên
          // thực nghiệm — người tham gia chỉ thao tác trên màn hình Tổng quan.
          const isLocked =
            hasActiveExperimentSession &&
            (EXPERIMENT_LOCKED_MENUS[currentRole] ?? []).includes(item.label);
          return (
            <button
              key={idx}
              disabled={isLocked}
              onClick={() => {
                if (isLocked) return;
                setActiveMenu(item.label);
                logInteraction('CLICK', `MENU_${item.label}`, { isMetaAction: true });
              }}
              title={
                isLocked
                  ? 'Đang trong phiên thực nghiệm — vui lòng thao tác trên màn hình Tổng quan'
                  : isSidebarCollapsed
                  ? item.label
                  : undefined
              }
              style={{
                width: '100%',
                display: 'flex',
                alignItems: 'center',
                justifyContent: isSidebarCollapsed ? 'center' : 'flex-start',
                gap: '12px',
                padding: isSidebarCollapsed ? '12px 0' : '11px 16px',
                borderRadius: '12px',
                backgroundColor: isActive ? '#ffffff' : 'transparent',
                color: isActive ? '#0369a1' : '#e0f2fe',
                fontWeight: isActive ? 700 : 500,
                fontSize: '14px',
                boxShadow: isActive ? '0 4px 12px rgba(0, 0, 0, 0.12)' : 'none',
                transition: 'all 0.15s ease',
                textAlign: 'left',
                cursor: isLocked ? 'not-allowed' : 'pointer',
                opacity: isLocked ? 0.45 : 1
              }}
              onMouseEnter={e => {
                if (!isActive) {
                  e.currentTarget.style.backgroundColor = 'rgba(255, 255, 255, 0.15)';
                  e.currentTarget.style.color = '#ffffff';
                }
              }}
              onMouseLeave={e => {
                if (!isActive) {
                  e.currentTarget.style.backgroundColor = 'transparent';
                  e.currentTarget.style.color = '#e0f2fe';
                }
              }}
            >
              <Icon size={18} color={isActive ? '#0369a1' : '#e0f2fe'} />
              {!isSidebarCollapsed && <span>{item.label}</span>}
            </button>
          );
        })}

        {/* 4. Chế độ hiển thị Card: D0, D1, D2 trong hộp mờ kính thủy tinh */}
        <div
          style={{
            marginTop: '16px',
            padding: isSidebarCollapsed ? '10px 4px' : '14px 16px',
            backgroundColor: 'rgba(255, 255, 255, 0.14)',
            borderRadius: '14px',
            border: '1px solid rgba(255, 255, 255, 0.22)',
            backdropFilter: 'blur(8px)',
            display: 'flex',
            flexDirection: 'column',
            alignItems: isSidebarCollapsed ? 'center' : 'stretch'
          }}
        >
          {!isSidebarCollapsed && (
            <div
              style={{
                fontSize: '12px',
                color: '#ffffff',
                fontWeight: 700,
                marginBottom: '10px',
                letterSpacing: '0.02em'
              }}
            >
              Chế độ hiển thị
            </div>
          )}

          <div style={{ display: 'flex', flexDirection: 'column', gap: isSidebarCollapsed ? '6px' : '10px' }}>
            {(['D0', 'D1', 'D2'] as DashboardMode[]).map(m => {
              const isChecked = dashboardMode === m;
              // During a controlled session, only the
              // server-assigned condition's mode can be selected.
              const isLockedByExperiment = experimentModeControlled && m !== experimentSessionLayoutMode;
              const lockTitle =
                'Chế độ do thực nghiệm kiểm soát — chỉ cho phép điều kiện hiện hành của phiên.';
              if (isSidebarCollapsed) {
                return (
                  <button
                    key={m}
                    onClick={() => handleModeChange(m)}
                    title={isLockedByExperiment ? lockTitle : `Chế độ ${m}`}
                    style={{
                      width: '32px',
                      height: '28px',
                      borderRadius: '6px',
                      border: isChecked ? '1.5px solid #ffffff' : '1px solid rgba(255,255,255,0.2)',
                      backgroundColor: isChecked ? 'rgba(255,255,255,0.25)' : 'transparent',
                      color: isChecked ? '#fef08a' : '#e0f2fe',
                      fontSize: '11px',
                      fontWeight: 700,
                      cursor: isLockedByExperiment ? 'not-allowed' : 'pointer',
                      opacity: isLockedByExperiment ? 0.45 : 1
                    }}
                  >
                    {m}
                  </button>
                );
              }
              return (
                <label
                  key={m}
                  onClick={() => handleModeChange(m)}
                  title={isLockedByExperiment ? lockTitle : undefined}
                  style={{
                    display: 'flex',
                    alignItems: 'center',
                    gap: '10px',
                    fontSize: '13px',
                    cursor: isLockedByExperiment ? 'not-allowed' : 'pointer',
                    userSelect: 'none',
                    fontWeight: isChecked ? 700 : 400,
                    color: isChecked ? '#ffffff' : '#e0f2fe',
                    opacity: isLockedByExperiment ? 0.45 : 1
                  }}
                >
                  {/* Custom Radio Button */}
                  <div
                    style={{
                      width: '16px',
                      height: '16px',
                      borderRadius: '50%',
                      border: isChecked ? '5px solid #ffffff' : '2px solid rgba(255, 255, 255, 0.45)',
                      backgroundColor: isChecked ? '#0284c7' : 'transparent',
                      transition: 'all 0.15s ease',
                      flexShrink: 0
                    }}
                  />
                  <div
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      width: '100%'
                    }}
                  >
                    <span>
                      {m === 'D0' && 'D0 - Cố định'}
                      {m === 'D1' && 'D1 - Theo vai trò'}
                      {m === 'D2' && 'D2 - Theo vai trò & hành vi'}
                    </span>
                    {m === 'D2' && (
                      <Sparkles size={14} color="#fde047" style={{ flexShrink: 0, marginLeft: '6px' }} />
                    )}
                  </div>
                </label>
              );
            })}
          </div>
        </div>
      </div>

      {/* 5. Footer Menu */}
      <div
        style={{
          padding: isSidebarCollapsed ? '16px 0 20px' : '16px 14px 20px',
          borderTop: '1px solid rgba(255, 255, 255, 0.15)',
          display: 'flex',
          flexDirection: 'column',
          alignItems: isSidebarCollapsed ? 'center' : 'stretch',
          gap: '4px'
        }}
      >
        <button
          onClick={() => logInteraction('CLICK', 'MENU_HELP', { isMetaAction: true })}
          title={isSidebarCollapsed ? 'Trợ giúp' : undefined}
          style={{
            display: 'flex',
            alignItems: 'center',
            justifyContent: isSidebarCollapsed ? 'center' : 'flex-start',
            gap: '12px',
            padding: isSidebarCollapsed ? '10px 0' : '10px 16px',
            borderRadius: '10px',
            color: '#e0f2fe',
            fontSize: '13px',
            transition: 'all 0.15s ease'
          }}
          onMouseEnter={e => {
            e.currentTarget.style.backgroundColor = 'rgba(255, 255, 255, 0.15)';
            e.currentTarget.style.color = '#ffffff';
          }}
          onMouseLeave={e => {
            e.currentTarget.style.backgroundColor = 'transparent';
            e.currentTarget.style.color = '#e0f2fe';
          }}
        >
          <HelpCircle size={18} />
          {!isSidebarCollapsed && <span>Trợ giúp</span>}
        </button>

        <button
          onClick={() => {
            logInteraction('CLICK', 'LOGOUT', { isMetaAction: true });
            logout();
          }}
          title={isSidebarCollapsed ? 'Đăng xuất' : undefined}
          style={{
            display: 'flex',
            alignItems: 'center',
            justifyContent: isSidebarCollapsed ? 'center' : 'flex-start',
            gap: '12px',
            padding: isSidebarCollapsed ? '10px 0' : '10px 16px',
            borderRadius: '10px',
            color: '#e0f2fe',
            fontSize: '13px',
            transition: 'all 0.15s ease'
          }}
          onMouseEnter={e => {
            e.currentTarget.style.backgroundColor = 'rgba(255, 255, 255, 0.15)';
            e.currentTarget.style.color = '#ffffff';
          }}
          onMouseLeave={e => {
            e.currentTarget.style.backgroundColor = 'transparent';
            e.currentTarget.style.color = '#e0f2fe';
          }}
        >
          <LogOut size={18} />
          {!isSidebarCollapsed && <span>Đăng xuất</span>}
        </button>
      </div>
    </aside>
  );
};
