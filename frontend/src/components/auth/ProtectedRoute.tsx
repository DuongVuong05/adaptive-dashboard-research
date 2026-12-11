import React, { ReactNode } from 'react';
import { ShieldAlert, LogOut } from 'lucide-react';
import { useAuth } from '../../context/AuthContext';
import { UserRole } from '../../types';
import { LoginPage } from '../../views/LoginPage';

interface ProtectedRouteProps {
  children: ReactNode;
  allowedRoles?: UserRole[];
}

/**
 * Route & View Guard:
 * 1. Blocks unauthenticated visitors and renders LoginPage.
 * 2. Verifies the user's server-authenticated activeRole against allowedRoles.
 * 3. Blocks cross-role dashboard access attempts.
 */
export const ProtectedRoute: React.FC<ProtectedRouteProps> = ({ children, allowedRoles }) => {
  const { isAuthenticated, isInitializing, user, authenticatedDashboardRole, logout } = useAuth();

  if (isInitializing) {
    return (
      <div
        style={{
          minHeight: '100vh',
          display: 'flex',
          flexDirection: 'column',
          alignItems: 'center',
          justifyContent: 'center',
          backgroundColor: 'var(--bg-body)',
          color: 'var(--text-heading)',
          gap: '12px'
        }}
      >
        <div
          style={{
            width: '36px',
            height: '36px',
            borderRadius: '50%',
            border: '3px solid #cbd5e1',
            borderTopColor: '#0284c7',
            animation: 'spin 0.8s linear infinite'
          }}
        />
        <span style={{ fontSize: '14px', fontWeight: 600, color: 'var(--text-muted)' }}>
          Đang kiểm tra phiên xác thực bảo mật...
        </span>
      </div>
    );
  }

  if (!isAuthenticated || !user) {
    return <LoginPage />;
  }

  if (allowedRoles && allowedRoles.length > 0 && !allowedRoles.includes(authenticatedDashboardRole)) {
    return (
      <div
        style={{
          padding: '48px 24px',
          display: 'flex',
          flexDirection: 'column',
          alignItems: 'center',
          justifyContent: 'center',
          textAlign: 'center',
          gap: '14px'
        }}
      >
        <div
          style={{
            width: '56px',
            height: '56px',
            borderRadius: '16px',
            backgroundColor: '#fef2f2',
            color: '#dc2626',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center'
          }}
        >
          <ShieldAlert size={30} />
        </div>
        <h2 style={{ fontSize: '18px', fontWeight: 800, color: 'var(--text-heading)', margin: 0 }}>
          Truy cập bị từ chối (403 Forbidden)
        </h2>
        <p style={{ fontSize: '13px', color: 'var(--text-muted)', maxWidth: '420px', margin: 0 }}>
          Tài khoản <strong>{user.fullName}</strong> đang đăng nhập với vai trò{' '}
          <strong>{user.activeRole}</strong> và không được phép truy cập khu vực dành cho vai trò khác.
        </p>
        <button
          onClick={() => logout()}
          style={{
            marginTop: '8px',
            padding: '8px 16px',
            borderRadius: '10px',
            backgroundColor: '#dc2626',
            color: '#ffffff',
            fontSize: '13px',
            fontWeight: 700,
            display: 'flex',
            alignItems: 'center',
            gap: '6px',
            cursor: 'pointer'
          }}
        >
          <LogOut size={15} />
          <span>Đăng xuất tài khoản</span>
        </button>
      </div>
    );
  }

  return <>{children}</>;
};
