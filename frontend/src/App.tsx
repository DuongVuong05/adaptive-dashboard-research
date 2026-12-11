import React from 'react';
import { useDashboard } from './context/DashboardContext';
import { Sidebar } from './components/layout/Sidebar';
import { Header } from './components/layout/Header';
import { RoleHeaderBanner } from './components/layout/RoleHeaderBanner';
import { ProtectedRoute } from './components/auth/ProtectedRoute';
import { LeadershipDashboard } from './views/LeadershipDashboard';
import { LecturerDashboard } from './views/LecturerDashboard';
import { StudentDashboard } from './views/StudentDashboard';
import { AdminUserImportView } from './views/AdminUserImportView';
import { AdminAccountManagementView } from './views/AdminAccountManagementView';
import { ResearchDashboardView } from './views/ResearchDashboardView';
import { AcceptInvitationPage } from './views/AcceptInvitationPage';
import { RoleSubView } from './views/RoleSubView';
import { InteractionDrawer } from './components/modals/InteractionDrawer';
import { ConsentModal } from './components/modals/ConsentModal';

export const AppContent: React.FC = () => {
  const { currentRole, activeMenu } = useDashboard();

  return (
    <ProtectedRoute>
      <div className="app-container">
        {/* Universal Standardized Sidebar */}
        <Sidebar />

        {/* Main Wrapper */}
        <div className="main-wrapper">
          {/* Universal Standardized Header */}
          <Header />

          {/* Content Body: Role-guarded Dashboard views */}
          <main className="content-body smooth-fade" key={`${currentRole}-${activeMenu}`}>
            {activeMenu === 'Quản lý tài khoản' ? (
              <AdminAccountManagementView />
            ) : activeMenu === 'Quản lý người dùng (Import)' ? (
              <AdminUserImportView />
            ) : activeMenu === 'Nghiên cứu (M10)' ? (
              <ProtectedRoute allowedRoles={['LEADERSHIP']}>
                <ResearchDashboardView />
              </ProtectedRoute>
            ) : activeMenu !== 'Tổng quan' ? (
              <RoleSubView />
            ) : (
              <>
                <RoleHeaderBanner />
                {currentRole === 'LEADERSHIP' && (
                  <ProtectedRoute allowedRoles={['LEADERSHIP']}>
                    <LeadershipDashboard />
                  </ProtectedRoute>
                )}
                {currentRole === 'LECTURER' && (
                  <ProtectedRoute allowedRoles={['LECTURER']}>
                    <LecturerDashboard />
                  </ProtectedRoute>
                )}
                {currentRole === 'STUDENT' && (
                  <ProtectedRoute allowedRoles={['STUDENT']}>
                    <StudentDashboard />
                  </ProtectedRoute>
                )}
              </>
            )}
          </main>
        </div>

        {/* Research Behavior Stream Inspector Drawer */}
        <InteractionDrawer />

        {/* Phase 1.2 Informed Consent & Opt-Out Control */}
        <ConsentModal />
      </div>
    </ProtectedRoute>
  );
};

export default function App() {
  const isAuthAction =
    window.location.pathname.includes('accept-invitation') ||
    window.location.pathname.includes('reset-password') ||
    window.location.pathname.includes('verify-email') ||
    window.location.search.includes('token=');

  if (isAuthAction) {
    return <AcceptInvitationPage />;
  }

  return <AppContent />;
}
