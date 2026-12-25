import React, { useState, useEffect, useCallback } from 'react';
import {
  Users,
  UserPlus,
  Search,
  RefreshCw,
  Lock,
  Unlock,
  Mail,
  CheckCircle2,
  AlertCircle,
  FileSpreadsheet,
  ShieldAlert,
  Loader2,
  ChevronLeft,
  ChevronRight,
  Edit3,
  Trash2,
  Database
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { adminAccountService, AccountDto, CreateMemberRequestDto, ApiError } from '../api';
import { AdminUserImportView } from './AdminUserImportView';

export const AdminAccountManagementView: React.FC = () => {
  const { user } = useAuth();
  const isAdmin = user?.activeRole === 'ADMIN' || user?.roles?.includes('ADMIN');

  // Active Tab: 'ACCOUNTS' or 'IMPORT_EXCEL'
  const [activeTab, setActiveTab] = useState<'ACCOUNTS' | 'IMPORT_EXCEL'>('ACCOUNTS');

  // Search & Filters
  const [searchQuery, setSearchQuery] = useState('');
  const [selectedRole, setSelectedRole] = useState('');
  const [selectedStatus, setSelectedStatus] = useState('');
  const [hideDemoAccounts, setHideDemoAccounts] = useState(true);
  const [page, setPage] = useState(1);
  const [pageSize] = useState(10);

  // Table Data State
  const [accounts, setAccounts] = useState<AccountDto[]>([]);
  const [totalItems, setTotalItems] = useState(0);
  const [totalPages, setTotalPages] = useState(1);
  const [isLoading, setIsLoading] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [successToast, setSuccessToast] = useState<string | null>(null);

  // Create Member Modal State
  const [showCreateModal, setShowCreateModal] = useState(false);
  const [createForm, setCreateForm] = useState<CreateMemberRequestDto>({
    fullName: '',
    email: '',
    role: 'LECTURER',
    department: 'Khoa Công nghệ Thông tin',
    userCode: ''
  });
  const [createModalError, setCreateModalError] = useState<string | null>(null);
  const [isSubmittingCreate, setIsSubmittingCreate] = useState(false);

  // SMTP Test Email Modal State
  const [showTestEmailModal, setShowTestEmailModal] = useState(false);
  const [testEmailAddress, setTestEmailAddress] = useState(user?.email || '');
  const [isSendingTestEmail, setIsSendingTestEmail] = useState(false);
  const [testEmailResult, setTestEmailResult] = useState<{ success: boolean; message: string } | null>(null);

  // Edit Member Modal State
  const [editingAccount, setEditingAccount] = useState<AccountDto | null>(null);
  const [editForm, setEditForm] = useState({
    fullName: '',
    department: '',
    userName: '',
    anonymizedSubjectCode: '',
    role: 'LECTURER'
  });
  const [editModalError, setEditModalError] = useState<string | null>(null);
  const [isSubmittingEdit, setIsSubmittingEdit] = useState(false);

  // Delete Account Modal State
  const [deletingAccount, setDeletingAccount] = useState<AccountDto | null>(null);
  const [deleteConfirmText, setDeleteConfirmText] = useState('');
  const [deleteModalError, setDeleteModalError] = useState<string | null>(null);
  const [isSubmittingDelete, setIsSubmittingDelete] = useState(false);

  // Provision Experiment Benchmark Academic Data State
  const [provisioningUserId, setProvisioningUserId] = useState<string | null>(null);

  // Fetch Accounts from Backend API
  const loadAccounts = useCallback(async () => {
    setIsLoading(true);
    setErrorMessage(null);
    try {
      const filteringDemoClientSide = hideDemoAccounts && !selectedStatus;
      const response = await adminAccountService.getAccounts({
        search: searchQuery.trim() || undefined,
        role: selectedRole || undefined,
        status: selectedStatus || undefined,
        page: filteringDemoClientSide ? 1 : page,
        pageSize: filteringDemoClientSide ? 100 : pageSize
      });
      const rawItems = response.items || [];
      const statusRank: Record<string, number> = {
        ACTIVE: 0,
        INVITED: 1,
        LOCKED: 2,
        DEMO_DISABLED: 3
      };
      const filtered = filteringDemoClientSide
        ? rawItems.filter(
            a => a.status !== 'DEMO_DISABLED' && !a.isDemoAccount && !(a.email || '').endsWith('@synthetic.adaptivedashboard.local')
          )
        : rawItems;
      const sorted = [...filtered].sort(
        (a, b) => (statusRank[a.status] ?? 9) - (statusRank[b.status] ?? 9)
      );
      if (filteringDemoClientSide) {
        const startIdx = (page - 1) * pageSize;
        setAccounts(sorted.slice(startIdx, startIdx + pageSize));
        setTotalItems(sorted.length);
        setTotalPages(Math.max(1, Math.ceil(sorted.length / pageSize)));
      } else {
        setAccounts(sorted);
        setTotalItems(response.totalItems || 0);
        setTotalPages(response.totalPages || 1);
      }
    } catch (err: unknown) {
      const msg = err instanceof ApiError ? err.message : 'Không thể tải danh sách tài khoản từ máy chủ.';
      setErrorMessage(msg);
    } finally {
      setIsLoading(false);
    }
  }, [searchQuery, selectedRole, selectedStatus, hideDemoAccounts, page, pageSize]);

  useEffect(() => {
    if (activeTab === 'ACCOUNTS') {
      loadAccounts();
    }
  }, [loadAccounts, activeTab]);

  // Toast Auto-dismiss
  useEffect(() => {
    if (successToast) {
      const timer = setTimeout(() => setSuccessToast(null), 4000);
      return () => clearTimeout(timer);
    }
  }, [successToast]);

  const handleCreateMemberSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!createForm.fullName.trim()) {
      setCreateModalError('Vui lòng nhập Họ và tên thành viên.');
      return;
    }
    if (!createForm.email.trim() || !createForm.email.includes('@')) {
      setCreateModalError('Vui lòng nhập địa chỉ email hợp lệ.');
      return;
    }

    setIsSubmittingCreate(true);
    setCreateModalError(null);

    try {
      await adminAccountService.createMember({
        ...createForm,
        fullName: createForm.fullName.trim(),
        email: createForm.email.trim(),
        userCode: createForm.userCode?.trim() || undefined
      });
      setShowCreateModal(false);
      setSuccessToast(`Đã tạo tài khoản cho ${createForm.fullName}. Thư mời kích hoạt đã được gửi tới ${createForm.email}.`);
      setCreateForm({
        fullName: '',
        email: '',
        role: 'LECTURER',
        department: 'Khoa Công nghệ Thông tin',
        userCode: ''
      });
      loadAccounts();
    } catch (err: unknown) {
      const msg = err instanceof ApiError ? err.message : 'Tạo tài khoản thất bại.';
      setCreateModalError(msg);
    } finally {
      setIsSubmittingCreate(false);
    }
  };

  const handleToggleLockStatus = async (account: AccountDto) => {
    const isLocked = account.status === 'LOCKED' || account.status === 'DEMO_DISABLED' || !account.isActive;
    const action = isLocked ? 'UNLOCK' : 'LOCK';
    const confirmPrompt = isLocked
      ? `Mở khóa / Kích hoạt tài khoản cho ${account.fullName}?`
      : `Khóa tài khoản ${account.fullName}? Người dùng này sẽ không thể đăng nhập.`;

    if (!window.confirm(confirmPrompt)) return;

    try {
      const res = await adminAccountService.changeStatus(account.id, action);
      setSuccessToast(res.message);
      loadAccounts();
    } catch (err: unknown) {
      const msg = err instanceof ApiError ? err.message : 'Thao tác trạng thái tài khoản thất bại.';
      alert(msg);
    }
  };

  const handleOpenEditModal = (acc: AccountDto) => {
    setEditingAccount(acc);
    setEditForm({
      fullName: acc.fullName || '',
      department: acc.department || '',
      userName: acc.userName || '',
      anonymizedSubjectCode: acc.participantCode || '',
      role: acc.primaryRole || 'STUDENT'
    });
    setEditModalError(null);
  };

  const handleEditSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editingAccount) return;
    if (!editForm.fullName.trim()) {
      setEditModalError('Vui lòng nhập Họ và tên thành viên.');
      return;
    }

    setIsSubmittingEdit(true);
    setEditModalError(null);
    try {
      const res = await adminAccountService.updateMember(editingAccount.id, {
        fullName: editForm.fullName.trim(),
        department: editForm.department.trim(),
        userName: editForm.userName.trim(),
        anonymizedSubjectCode: editForm.anonymizedSubjectCode.trim(),
        role: editForm.role
      });
      setEditingAccount(null);
      setSuccessToast(res.message || 'Cập nhật thông tin thành viên thành công.');
      loadAccounts();
    } catch (err: unknown) {
      const msg = err instanceof ApiError ? err.message : 'Cập nhật tài khoản thất bại.';
      setEditModalError(msg);
    } finally {
      setIsSubmittingEdit(false);
    }
  };

  const handleOpenDeleteModal = (acc: AccountDto) => {
    setDeletingAccount(acc);
    setDeleteConfirmText('');
    setDeleteModalError(null);
  };

  const handleDeleteSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!deletingAccount) return;

    if (deleteConfirmText.trim().toUpperCase() !== 'XOA') {
      setDeleteModalError('Vui lòng nhập chính xác chữ "XOA" để xác nhận xóa tài khoản.');
      return;
    }

    setIsSubmittingDelete(true);
    setDeleteModalError(null);
    try {
      const res = await adminAccountService.deleteAccount(deletingAccount.id);
      setDeletingAccount(null);
      setSuccessToast(res.message || 'Đã xóa tài khoản thành công.');
      loadAccounts();
    } catch (err: unknown) {
      const msg = err instanceof ApiError ? err.message : 'Xóa tài khoản thất bại.';
      setDeleteModalError(msg);
    } finally {
      setIsSubmittingDelete(false);
    }
  };

  const handleResendInvitation = async (account: AccountDto) => {
    if (!window.confirm(`Gửi lại email mời kích hoạt tài khoản tới ${account.email}?`)) return;

    try {
      const res = await adminAccountService.resendInvitation(account.id);
      setSuccessToast(res.message || 'Đã gửi lại email thư mời kích hoạt mới thành công.');
      loadAccounts();
    } catch (err: unknown) {
      const msg = err instanceof ApiError ? err.message : 'Gửi lại thư mời thất bại.';
      alert(msg);
    }
  };

  const handleProvisionParticipantData = async (account: AccountDto) => {
    setProvisioningUserId(account.id);
    try {
      const res = await adminAccountService.provisionParticipantData(account.id);
      setSuccessToast(res.message || `Đã cấp phát dữ liệu thực nghiệm chuẩn cho ${account.fullName}.`);
    } catch (err: unknown) {
      const msg = err instanceof ApiError ? err.message : 'Cấp phát dữ liệu thực nghiệm thất bại.';
      alert(msg);
    } finally {
      setProvisioningUserId(null);
    }
  };

  const handleSendTestEmail = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!testEmailAddress.trim() || !testEmailAddress.includes('@')) {
      setTestEmailResult({ success: false, message: 'Vui lòng nhập địa chỉ email hợp lệ để nhận thử nghiệm.' });
      return;
    }
    setIsSendingTestEmail(true);
    setTestEmailResult(null);
    try {
      const res = await adminAccountService.testEmail(testEmailAddress.trim());
      setTestEmailResult(res);
    } catch (err: unknown) {
      const msg = err instanceof ApiError ? err.message : 'Gửi email kiểm tra thất bại.';
      setTestEmailResult({ success: false, message: msg });
    } finally {
      setIsSendingTestEmail(false);
    }
  };

  const getRoleBadge = (roleCode: string) => {
    switch (roleCode) {
      case 'ADMIN':
        return { label: 'Quản trị viên', bg: '#f5f3ff', color: '#6d28d9', border: '#ddd6fe' };
      case 'LEADERSHIP':
        return { label: 'Lãnh đạo', bg: '#eff6ff', color: '#1d4ed8', border: '#bfdbfe' };
      case 'LECTURER':
        return { label: 'Giảng viên', bg: '#ecfdf5', color: '#047857', border: '#a7f3d0' };
      case 'STUDENT':
        return { label: 'Sinh viên', bg: '#fff7ed', color: '#c2410c', border: '#fed7aa' };
      default:
        return { label: roleCode, bg: '#f1f5f9', color: '#475569', border: '#e2e8f0' };
    }
  };

  const getStatusBadge = (status: string) => {
    switch (status) {
      case 'ACTIVE':
        return { label: 'Đang hoạt động', bg: '#ecfdf5', color: '#059669', dot: '#10b981' };
      case 'INVITED':
        return { label: 'Chờ kích hoạt', bg: '#fffbeb', color: '#b45309', dot: '#f59e0b' };
      case 'LOCKED':
        return { label: 'Đã khóa', bg: '#fef2f2', color: '#dc2626', dot: '#ef4444' };
      case 'DEMO_DISABLED':
        return { label: 'Demo vô hiệu', bg: '#f1f5f9', color: '#64748b', dot: '#94a3b8' };
      default:
        return { label: status, bg: '#f8fafc', color: '#475569', dot: '#94a3b8' };
    }
  };

  if (!isAdmin) {
    return (
      <div className="ui-card" style={{ padding: '48px 24px', textAlign: 'center' }}>
        <ShieldAlert size={40} color="#dc2626" style={{ margin: '0 auto 12px' }} />
        <h2 style={{ fontSize: '18px', fontWeight: 800, color: 'var(--text-heading)' }}>
          Khu vực Quản trị Hệ thống (403 Forbidden)
        </h2>
        <p style={{ fontSize: '13px', color: 'var(--text-muted)', marginTop: '6px' }}>
          Chức năng Quản lý Tài khoản chỉ dành riêng cho Quản trị viên (Admin).
        </p>
      </div>
    );
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
      {/* Toast Alert Notification */}
      {successToast && (
        <div
          style={{
            position: 'fixed',
            top: '20px',
            right: '20px',
            zIndex: 10000,
            display: 'flex',
            alignItems: 'center',
            gap: '10px',
            padding: '12px 18px',
            borderRadius: '12px',
            backgroundColor: '#065f46',
            color: '#ffffff',
            boxShadow: '0 10px 30px rgba(0,0,0,0.2)',
            fontSize: '13.5px',
            fontWeight: 600
          }}
        >
          <CheckCircle2 size={18} color="#34d399" />
          <span>{successToast}</span>
        </div>
      )}

      {/* Header Card with Navigation Tabs */}
      <div className="ui-card" style={{ padding: '24px' }}>
        <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: '16px', marginBottom: '20px' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: '14px' }}>
            <div
              style={{
                width: '44px',
                height: '44px',
                borderRadius: '12px',
                backgroundColor: '#eff6ff',
                color: '#2563eb',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center'
              }}
            >
              <Users size={24} />
            </div>
            <div>
              <h1 style={{ fontSize: '20px', fontWeight: 800, color: 'var(--text-heading)', margin: 0 }}>
                Quản lý Tài khoản & Thành viên
              </h1>
              <p style={{ fontSize: '13px', color: 'var(--text-muted)', marginTop: '4px' }}>
                Hệ thống xác thực thật: Admin mời thành viên, kích hoạt qua Email OTP và quản lý phân quyền RBAC
              </p>
            </div>
          </div>

          <div style={{ display: 'flex', alignItems: 'center', gap: '10px' }}>
            <button
              onClick={() => {
                setShowTestEmailModal(true);
                setTestEmailResult(null);
                setTestEmailAddress(user?.email || '');
              }}
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: '8px',
                backgroundColor: '#059669',
                color: '#ffffff',
                padding: '9px 16px',
                borderRadius: '10px',
                fontSize: '13.5px',
                fontWeight: 700,
                cursor: 'pointer',
                boxShadow: '0 2px 8px rgba(5, 150, 105, 0.25)'
              }}
            >
              <Mail size={16} />
              <span>Kiểm tra SMTP</span>
            </button>
            <button
              onClick={() => {
                setShowCreateModal(true);
                setCreateModalError(null);
              }}
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: '8px',
                backgroundColor: '#2563eb',
                color: '#ffffff',
                padding: '9px 18px',
                borderRadius: '10px',
                fontSize: '13.5px',
                fontWeight: 700,
                cursor: 'pointer',
                boxShadow: '0 2px 8px rgba(37, 99, 235, 0.25)'
              }}
            >
              <UserPlus size={16} />
              <span>Tạo tài khoản thành viên</span>
            </button>
          </div>
        </div>

        {/* Tab Switcher */}
        <div style={{ display: 'flex', gap: '8px', borderBottom: '1px solid var(--border-card)', paddingBottom: '2px' }}>
          <button
            onClick={() => setActiveTab('ACCOUNTS')}
            style={{
              padding: '8px 16px',
              fontSize: '13.5px',
              fontWeight: 700,
              backgroundColor: 'transparent',
              color: activeTab === 'ACCOUNTS' ? '#2563eb' : 'var(--text-muted)',
              borderBottom: activeTab === 'ACCOUNTS' ? '2.5px solid #2563eb' : '2.5px solid transparent',
              cursor: 'pointer',
              display: 'inline-flex',
              alignItems: 'center',
              gap: '6px'
            }}
          >
            <Users size={16} />
            <span>Danh sách Tài khoản ({totalItems})</span>
          </button>
          <button
            onClick={() => setActiveTab('IMPORT_EXCEL')}
            style={{
              padding: '8px 16px',
              fontSize: '13.5px',
              fontWeight: 700,
              backgroundColor: 'transparent',
              color: activeTab === 'IMPORT_EXCEL' ? '#2563eb' : 'var(--text-muted)',
              borderBottom: activeTab === 'IMPORT_EXCEL' ? '2.5px solid #2563eb' : '2.5px solid transparent',
              cursor: 'pointer',
              display: 'inline-flex',
              alignItems: 'center',
              gap: '6px'
            }}
          >
            <FileSpreadsheet size={16} />
            <span>Nhập danh sách từ Excel</span>
          </button>
        </div>
      </div>

      {activeTab === 'IMPORT_EXCEL' ? (
        <AdminUserImportView />
      ) : (
        /* Accounts Table View */
        <div className="ui-card" style={{ padding: '24px' }}>
          {/* Search & Filter Toolbar */}
          <div
            style={{
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'space-between',
              flexWrap: 'wrap',
              gap: '12px',
              marginBottom: '20px'
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', gap: '10px', flex: 1, minWidth: '280px', maxWidth: '420px' }}>
              <div style={{ position: 'relative', width: '100%' }}>
                <Search size={16} color="var(--text-muted)" style={{ position: 'absolute', left: '12px', top: '50%', transform: 'translateY(-50%)' }} />
                <input
                  type="text"
                  value={searchQuery}
                  onChange={e => {
                    setSearchQuery(e.target.value);
                    setPage(1);
                  }}
                  placeholder="Tìm kiếm theo tên, email, mã thành viên..."
                  style={{
                    width: '100%',
                    padding: '8px 12px 8px 36px',
                    fontSize: '13px',
                    borderRadius: '10px',
                    border: '1px solid var(--border-card)',
                    backgroundColor: 'var(--bg-body)',
                    color: 'var(--text-heading)',
                    outline: 'none'
                  }}
                />
              </div>
            </div>

            <div style={{ display: 'flex', alignItems: 'center', gap: '10px', flexWrap: 'wrap' }}>
              {/* Role Filter */}
              <select
                value={selectedRole}
                onChange={e => {
                  setSelectedRole(e.target.value);
                  setPage(1);
                }}
                style={{
                  padding: '8px 12px',
                  borderRadius: '10px',
                  fontSize: '13px',
                  fontWeight: 600,
                  border: '1px solid var(--border-card)',
                  backgroundColor: 'var(--bg-card)',
                  color: 'var(--text-heading)',
                  outline: 'none'
                }}
              >
                <option value="">Tất cả Vai trò</option>
                <option value="ADMIN">Quản trị viên (ADMIN)</option>
                <option value="LEADERSHIP">Lãnh đạo (LEADERSHIP)</option>
                <option value="LECTURER">Giảng viên (LECTURER)</option>
                <option value="STUDENT">Sinh viên (STUDENT)</option>
              </select>

              {/* Status Filter */}
              <select
                value={selectedStatus}
                onChange={e => {
                  const next = e.target.value;
                  setSelectedStatus(next);
                  if (next === 'DEMO_DISABLED') {
                    setHideDemoAccounts(false);
                  }
                  setPage(1);
                }}
                style={{
                  padding: '8px 12px',
                  borderRadius: '10px',
                  fontSize: '13px',
                  fontWeight: 600,
                  border: '1px solid var(--border-card)',
                  backgroundColor: 'var(--bg-card)',
                  color: 'var(--text-heading)',
                  outline: 'none'
                }}
              >
                <option value="">Tất cả Trạng thái</option>
                <option value="ACTIVE">Đang hoạt động</option>
                <option value="INVITED">Chờ kích hoạt</option>
                <option value="LOCKED">Đã khóa</option>
                <option value="DEMO_DISABLED">Demo vô hiệu hóa</option>
              </select>

              {/* Quick Toggle: Hide Demo / Synthetic Accounts */}
              <label
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '6px',
                  padding: '7px 11px',
                  borderRadius: '10px',
                  border: `1px solid ${hideDemoAccounts && !selectedStatus ? '#bfdbfe' : 'var(--border-card)'}`,
                  backgroundColor: hideDemoAccounts && !selectedStatus ? '#eff6ff' : 'var(--bg-card)',
                  color: hideDemoAccounts && !selectedStatus ? '#1d4ed8' : 'var(--text-muted)',
                  fontSize: '12.5px',
                  fontWeight: 600,
                  cursor: 'pointer',
                  whiteSpace: 'nowrap',
                  userSelect: 'none'
                }}
              >
                <input
                  type="checkbox"
                  checked={hideDemoAccounts}
                  onChange={e => {
                    setHideDemoAccounts(e.target.checked);
                    if (e.target.checked && selectedStatus === 'DEMO_DISABLED') {
                      setSelectedStatus('');
                    }
                    setPage(1);
                  }}
                  style={{ accentColor: '#2563eb', cursor: 'pointer' }}
                />
                <span>Ẩn tài khoản Demo/Mẫu</span>
              </label>

              <button
                onClick={loadAccounts}
                title="Làm mới danh sách"
                style={{
                  padding: '8px',
                  borderRadius: '10px',
                  border: '1px solid var(--border-card)',
                  backgroundColor: 'var(--bg-card)',
                  color: 'var(--text-muted)',
                  cursor: 'pointer',
                  display: 'flex',
                  alignItems: 'center'
                }}
              >
                <RefreshCw size={16} className={isLoading ? 'spin-icon' : ''} />
              </button>
            </div>
          </div>

          {/* Table Container */}
          {isLoading ? (
            <div style={{ textAlign: 'center', padding: '48px 0', color: 'var(--text-muted)' }}>
              <Loader2 size={28} className="spin-icon" style={{ margin: '0 auto 10px', color: '#2563eb' }} />
              <div style={{ fontSize: '13.5px', fontWeight: 600 }}>Đang tải danh sách tài khoản...</div>
            </div>
          ) : errorMessage ? (
            <div style={{ padding: '24px', backgroundColor: '#fef2f2', border: '1px solid #fecaca', borderRadius: '12px', color: '#b91c1c' }}>
              <div style={{ fontWeight: 700, marginBottom: '4px' }}>Không thể tải dữ liệu</div>
              <div style={{ fontSize: '13px' }}>{errorMessage}</div>
            </div>
          ) : accounts.length === 0 ? (
            <div style={{ textAlign: 'center', padding: '48px 0', color: 'var(--text-muted)' }}>
              <Users size={36} color="var(--text-subtle)" style={{ margin: '0 auto 10px' }} />
              <div style={{ fontSize: '14.5px', fontWeight: 700, color: 'var(--text-heading)' }}>
                Không tìm thấy tài khoản phù hợp
              </div>
              <div style={{ fontSize: '13px', marginTop: '4px' }}>
                Thử thay đổi bộ lọc tìm kiếm hoặc tạo tài khoản thành viên mới.
              </div>
            </div>
          ) : (
            <div style={{ overflowX: 'auto' }}>
              <table style={{ width: '100%', borderCollapse: 'collapse', textAlign: 'left', fontSize: '13px' }}>
                <thead>
                  <tr style={{ backgroundColor: '#f8fafc', borderBottom: '2px solid var(--border-card)', color: 'var(--text-muted)' }}>
                    <th style={{ padding: '12px 14px', whiteSpace: 'nowrap' }}>Thành viên</th>
                    <th style={{ padding: '12px 14px', whiteSpace: 'nowrap' }}>Mã định danh</th>
                    <th style={{ padding: '12px 14px', whiteSpace: 'nowrap' }}>Vai trò</th>
                    <th style={{ padding: '12px 14px', whiteSpace: 'nowrap', minWidth: '175px' }}>Đơn vị / Khoa</th>
                    <th style={{ padding: '12px 14px', whiteSpace: 'nowrap' }}>Trạng thái</th>
                    <th style={{ padding: '12px 14px', whiteSpace: 'nowrap' }}>Ngày tạo</th>
                    <th style={{ padding: '12px 14px', textAlign: 'right', whiteSpace: 'nowrap' }}>Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {accounts.map(acc => {
                    const roleBadge = getRoleBadge(acc.primaryRole);
                    const statusBadge = getStatusBadge(acc.status);
                    const alphaWords = (acc.fullName || 'U')
                      .trim()
                      .split(/\s+/)
                      .map(w => w.replace(/^[^A-Za-zÀ-ỹ]+/, ''))
                      .filter(w => /^[A-Za-zÀ-ỹ]/.test(w));
                    const initials =
                      alphaWords.length === 0
                        ? 'U'
                        : alphaWords.length === 1
                        ? alphaWords[0].slice(0, 2).toUpperCase()
                        : (alphaWords[0][0] + alphaWords[alphaWords.length - 1][0]).toUpperCase();

                    return (
                      <tr key={acc.id} style={{ borderBottom: '1px solid var(--border-light)' }}>
                        {/* Member Name & Email */}
                        <td style={{ padding: '12px 14px' }}>
                          <div style={{ display: 'flex', alignItems: 'center', gap: '10px' }}>
                            <div
                              style={{
                                width: '34px',
                                height: '34px',
                                borderRadius: '10px',
                                backgroundColor: roleBadge.bg,
                                color: roleBadge.color,
                                display: 'flex',
                                alignItems: 'center',
                                justifyContent: 'center',
                                fontWeight: 800,
                                fontSize: '12px',
                                flexShrink: 0
                              }}
                            >
                              {initials}
                            </div>
                            <div>
                              <div style={{ fontWeight: 700, color: 'var(--text-heading)' }}>
                                {acc.fullName}
                              </div>
                              <div style={{ fontSize: '12px', color: 'var(--text-muted)' }}>
                                {acc.email}
                              </div>
                            </div>
                          </div>
                        </td>

                        {/* Member / Student Code */}
                        <td style={{ padding: '12px 14px', fontFamily: 'monospace', fontWeight: 600, color: '#2563eb', whiteSpace: 'nowrap' }}>
                          {acc.participantCode || acc.userName || '—'}
                        </td>

                        {/* Role Badge */}
                        <td style={{ padding: '12px 14px', whiteSpace: 'nowrap' }}>
                          <span
                            style={{
                              display: 'inline-flex',
                              alignItems: 'center',
                              padding: '3px 10px',
                              borderRadius: '9999px',
                              fontSize: '11.5px',
                              fontWeight: 700,
                              whiteSpace: 'nowrap',
                              backgroundColor: roleBadge.bg,
                              color: roleBadge.color,
                              border: `1px solid ${roleBadge.border}`
                            }}
                          >
                            {roleBadge.label}
                          </span>
                        </td>

                        {/* Department */}
                        <td style={{ padding: '12px 14px', color: 'var(--text-body)', fontSize: '12.5px', minWidth: '175px', lineHeight: 1.4 }}>
                          {acc.department || '—'}
                        </td>

                        {/* Status Badge */}
                        <td style={{ padding: '12px 14px', whiteSpace: 'nowrap' }}>
                          <span
                            style={{
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: '6px',
                              padding: '4px 10px',
                              borderRadius: '9999px',
                              fontSize: '11.5px',
                              fontWeight: 700,
                              whiteSpace: 'nowrap',
                              backgroundColor: statusBadge.bg,
                              color: statusBadge.color
                            }}
                          >
                            <span style={{ width: '6px', height: '6px', borderRadius: '50%', backgroundColor: statusBadge.dot, flexShrink: 0 }} />
                            <span>{statusBadge.label}</span>
                          </span>
                        </td>

                        {/* Created Date */}
                        <td style={{ padding: '12px 14px', fontSize: '12px', color: 'var(--text-muted)', whiteSpace: 'nowrap' }}>
                          {acc.createdAt ? new Date(acc.createdAt).toLocaleDateString('vi-VN') : '—'}
                        </td>

                        {/* Action Buttons */}
                        <td style={{ padding: '12px 14px', textAlign: 'right', whiteSpace: 'nowrap' }}>
                          <div style={{ display: 'inline-flex', alignItems: 'center', gap: '6px' }}>
                            {/* 1. Edit Button (Always available) */}
                            <button
                              onClick={() => handleOpenEditModal(acc)}
                              title="Chỉnh sửa thông tin & vai trò"
                              style={{
                                display: 'inline-flex',
                                alignItems: 'center',
                                gap: '4px',
                                padding: '5px 8px',
                                borderRadius: '6px',
                                backgroundColor: '#eff6ff',
                                color: '#2563eb',
                                border: '1px solid #bfdbfe',
                                fontSize: '11.5px',
                                fontWeight: 700,
                                cursor: 'pointer'
                              }}
                            >
                              <Edit3 size={13} />
                              <span>Sửa</span>
                            </button>

                            {/* 2. Resend Invitation Button (If Invited / Pending) */}
                            {(acc.status === 'INVITED' || acc.status === 'PENDING_ACTIVATION') && (
                              <button
                                onClick={() => handleResendInvitation(acc)}
                                title="Gửi lại email thư mời kích hoạt"
                                style={{
                                  display: 'inline-flex',
                                  alignItems: 'center',
                                  gap: '4px',
                                  padding: '5px 8px',
                                  borderRadius: '6px',
                                  backgroundColor: '#f5f3ff',
                                  color: '#6d28d9',
                                  border: '1px solid #ddd6fe',
                                  fontSize: '11.5px',
                                  fontWeight: 700,
                                  cursor: 'pointer'
                                }}
                              >
                                <Mail size={13} />
                                <span>Gửi lại</span>
                              </button>
                            )}

                            {/* 2b. Provision Experiment Benchmark Data (For real LECTURER / STUDENT accounts) */}
                            {!acc.isDemoAccount &&
                              acc.status !== 'DEMO_DISABLED' &&
                              (acc.roles?.includes('LECTURER') || acc.roles?.includes('STUDENT')) && (
                                <button
                                  onClick={() => handleProvisionParticipantData(acc)}
                                  disabled={provisioningUserId === acc.id}
                                  title="Cấp phát idempotent dữ liệu học vụ mẫu chuẩn cho phiên thực nghiệm (5 học phần, bài tập, lịch dạy/điểm)"
                                  style={{
                                    display: 'inline-flex',
                                    alignItems: 'center',
                                    gap: '4px',
                                    padding: '5px 8px',
                                    borderRadius: '6px',
                                    backgroundColor: '#f0fdfa',
                                    color: '#0f766e',
                                    border: '1px solid #99f6e4',
                                    fontSize: '11.5px',
                                    fontWeight: 700,
                                    cursor: provisioningUserId === acc.id ? 'wait' : 'pointer',
                                    opacity: provisioningUserId === acc.id ? 0.7 : 1
                                  }}
                                >
                                  {provisioningUserId === acc.id ? (
                                    <Loader2 size={13} className="animate-spin" />
                                  ) : (
                                    <Database size={13} />
                                  )}
                                  <span>Cấp dữ liệu TN</span>
                                </button>
                              )}

                            {/* 3. Lock / Unlock Button (For non-self accounts) */}
                            {acc.id !== user?.id && (
                              acc.status === 'LOCKED' || acc.status === 'DEMO_DISABLED' || !acc.isActive ? (
                                <button
                                  onClick={() => handleToggleLockStatus(acc)}
                                  title="Mở khóa tài khoản"
                                  style={{
                                    display: 'inline-flex',
                                    alignItems: 'center',
                                    gap: '4px',
                                    padding: '5px 8px',
                                    borderRadius: '6px',
                                    backgroundColor: '#ecfdf5',
                                    color: '#059669',
                                    border: '1px solid #a7f3d0',
                                    fontSize: '11.5px',
                                    fontWeight: 700,
                                    cursor: 'pointer'
                                  }}
                                >
                                  <Unlock size={13} />
                                  <span>Mở khóa</span>
                                </button>
                              ) : (
                                <button
                                  onClick={() => handleToggleLockStatus(acc)}
                                  title="Khóa tạm thời tài khoản"
                                  style={{
                                    display: 'inline-flex',
                                    alignItems: 'center',
                                    gap: '4px',
                                    padding: '5px 8px',
                                    borderRadius: '6px',
                                    backgroundColor: '#fff7ed',
                                    color: '#ea580c',
                                    border: '1px solid #fed7aa',
                                    fontSize: '11.5px',
                                    fontWeight: 700,
                                    cursor: 'pointer'
                                  }}
                                >
                                  <Lock size={13} />
                                  <span>Khóa</span>
                                </button>
                              )
                            )}

                            {/* 4. Delete Button (For non-self accounts) */}
                            {acc.id !== user?.id && (
                              <button
                                onClick={() => handleOpenDeleteModal(acc)}
                                title="Xóa tài khoản"
                                style={{
                                  display: 'inline-flex',
                                  alignItems: 'center',
                                  gap: '4px',
                                  padding: '5px 8px',
                                  borderRadius: '6px',
                                  backgroundColor: '#fef2f2',
                                  color: '#dc2626',
                                  border: '1px solid #fecaca',
                                  fontSize: '11.5px',
                                  fontWeight: 700,
                                  cursor: 'pointer'
                                }}
                              >
                                <Trash2 size={13} />
                                <span>Xóa</span>
                              </button>
                            )}
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>

              {/* Pagination Controls */}
              <div
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'space-between',
                  paddingTop: '16px',
                  marginTop: '12px',
                  borderTop: '1px solid var(--border-light)',
                  fontSize: '12.5px',
                  color: 'var(--text-muted)'
                }}
              >
                <div>
                  Hiển thị trang <strong>{page}</strong> / <strong>{totalPages}</strong> • Tổng số <strong>{totalItems}</strong> tài khoản
                </div>

                <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
                  <button
                    onClick={() => setPage(p => Math.max(1, p - 1))}
                    disabled={page <= 1}
                    style={{
                      padding: '5px 10px',
                      borderRadius: '6px',
                      border: '1px solid var(--border-card)',
                      backgroundColor: 'var(--bg-card)',
                      color: page <= 1 ? 'var(--text-subtle)' : 'var(--text-heading)',
                      cursor: page <= 1 ? 'not-allowed' : 'pointer',
                      display: 'inline-flex',
                      alignItems: 'center',
                      gap: '4px'
                    }}
                  >
                    <ChevronLeft size={14} />
                    <span>Trước</span>
                  </button>

                  <button
                    onClick={() => setPage(p => Math.min(totalPages, p + 1))}
                    disabled={page >= totalPages}
                    style={{
                      padding: '5px 10px',
                      borderRadius: '6px',
                      border: '1px solid var(--border-card)',
                      backgroundColor: 'var(--bg-card)',
                      color: page >= totalPages ? 'var(--text-subtle)' : 'var(--text-heading)',
                      cursor: page >= totalPages ? 'not-allowed' : 'pointer',
                      display: 'inline-flex',
                      alignItems: 'center',
                      gap: '4px'
                    }}
                  >
                    <span>Sau</span>
                    <ChevronRight size={14} />
                  </button>
                </div>
              </div>
            </div>
          )}
        </div>
      )}

      {/* CREATE MEMBER MODAL */}
      {showCreateModal && (
        <div
          style={{
            position: 'fixed',
            inset: 0,
            backgroundColor: 'rgba(15, 23, 42, 0.65)',
            backdropFilter: 'blur(4px)',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            padding: '20px',
            zIndex: 9999
          }}
        >
          <div
            style={{
              backgroundColor: '#ffffff',
              borderRadius: '18px',
              maxWidth: '520px',
              width: '100%',
              padding: '28px',
              boxShadow: '0 25px 50px rgba(0, 0, 0, 0.25)'
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', gap: '10px', marginBottom: '8px' }}>
              <div
                style={{
                  width: '38px',
                  height: '38px',
                  borderRadius: '10px',
                  backgroundColor: '#eff6ff',
                  color: '#2563eb',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center'
                }}
              >
                <UserPlus size={20} />
              </div>
              <h2 style={{ fontSize: '18px', fontWeight: 800, color: '#0f172a', margin: 0 }}>
                Tạo Tài khoản Thành viên Mới
              </h2>
            </div>
            <p style={{ fontSize: '13px', color: '#64748b', marginBottom: '20px' }}>
              Tài khoản sẽ được tạo ở trạng thái Chờ kích hoạt (INVITED). Hệ thống sẽ tự động gửi email mời kèm liên kết bảo mật để người dùng tự đặt mật khẩu cá nhân.
            </p>

            {createModalError && (
              <div
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  gap: '8px',
                  padding: '10px 14px',
                  borderRadius: '10px',
                  backgroundColor: '#fef2f2',
                  border: '1px solid #fecaca',
                  color: '#b91c1c',
                  fontSize: '12.5px',
                  fontWeight: 600,
                  marginBottom: '16px'
                }}
              >
                <AlertCircle size={16} color="#dc2626" />
                <span>{createModalError}</span>
              </div>
            )}

            <form onSubmit={handleCreateMemberSubmit}>
              {/* Full Name */}
              <div style={{ marginBottom: '14px' }}>
                <label style={{ display: 'block', fontSize: '13px', fontWeight: 700, color: '#1e293b', marginBottom: '6px' }}>
                  Họ và tên thành viên <span style={{ color: '#ef4444' }}>*</span>
                </label>
                <input
                  type="text"
                  required
                  value={createForm.fullName}
                  onChange={e => setCreateForm({ ...createForm, fullName: e.target.value })}
                  placeholder="Ví dụ: TS. Trần Văn Minh"
                  style={{
                    width: '100%',
                    padding: '9px 12px',
                    fontSize: '13.5px',
                    borderRadius: '10px',
                    border: '1.5px solid #cbd5e1',
                    outline: 'none'
                  }}
                />
              </div>

              {/* Email */}
              <div style={{ marginBottom: '14px' }}>
                <label style={{ display: 'block', fontSize: '13px', fontWeight: 700, color: '#1e293b', marginBottom: '6px' }}>
                  Địa chỉ Email <span style={{ color: '#ef4444' }}>*</span>
                </label>
                <input
                  type="email"
                  required
                  value={createForm.email}
                  onChange={e => setCreateForm({ ...createForm, email: e.target.value })}
                  placeholder="name@ictu.edu.vn"
                  style={{
                    width: '100%',
                    padding: '9px 12px',
                    fontSize: '13.5px',
                    borderRadius: '10px',
                    border: '1.5px solid #cbd5e1',
                    outline: 'none'
                  }}
                />
              </div>

              {/* Role & Member Code in 2 columns */}
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '14px', marginBottom: '14px' }}>
                <div>
                  <label style={{ display: 'block', fontSize: '13px', fontWeight: 700, color: '#1e293b', marginBottom: '6px' }}>
                    Vai trò hệ thống <span style={{ color: '#ef4444' }}>*</span>
                  </label>
                  <select
                    value={createForm.role}
                    onChange={e => setCreateForm({ ...createForm, role: e.target.value })}
                    style={{
                      width: '100%',
                      padding: '9px 12px',
                      fontSize: '13.5px',
                      borderRadius: '10px',
                      border: '1.5px solid #cbd5e1',
                      outline: 'none'
                    }}
                  >
                    <option value="LECTURER">Giảng viên (LECTURER)</option>
                    <option value="LEADERSHIP">Lãnh đạo (LEADERSHIP)</option>
                    <option value="STUDENT">Sinh viên (STUDENT)</option>
                    <option value="ADMIN">Quản trị viên (ADMIN)</option>
                  </select>
                </div>

                <div>
                  <label style={{ display: 'block', fontSize: '13px', fontWeight: 700, color: '#1e293b', marginBottom: '6px' }}>
                    Mã thành viên (Mã SV / GV)
                  </label>
                  <input
                    type="text"
                    value={createForm.userCode || ''}
                    onChange={e => setCreateForm({ ...createForm, userCode: e.target.value })}
                    placeholder="Ví dụ: DTC245200..."
                    style={{
                      width: '100%',
                      padding: '9px 12px',
                      fontSize: '13.5px',
                      borderRadius: '10px',
                      border: '1.5px solid #cbd5e1',
                      outline: 'none'
                    }}
                  />
                </div>
              </div>

              {/* Department */}
              <div style={{ marginBottom: '22px' }}>
                <label style={{ display: 'block', fontSize: '13px', fontWeight: 700, color: '#1e293b', marginBottom: '6px' }}>
                  Đơn vị / Khoa
                </label>
                <input
                  type="text"
                  value={createForm.department || ''}
                  onChange={e => setCreateForm({ ...createForm, department: e.target.value })}
                  placeholder="Ví dụ: Khoa Công nghệ Thông tin"
                  style={{
                    width: '100%',
                    padding: '9px 12px',
                    fontSize: '13.5px',
                    borderRadius: '10px',
                    border: '1.5px solid #cbd5e1',
                    outline: 'none'
                  }}
                />
              </div>

              {/* Action Buttons */}
              <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'flex-end', gap: '10px' }}>
                <button
                  type="button"
                  onClick={() => setShowCreateModal(false)}
                  disabled={isSubmittingCreate}
                  style={{
                    padding: '9px 18px',
                    borderRadius: '10px',
                    backgroundColor: '#f1f5f9',
                    color: '#475569',
                    fontSize: '13px',
                    fontWeight: 600,
                    cursor: 'pointer'
                  }}
                >
                  Hủy bỏ
                </button>
                <button
                  type="submit"
                  disabled={isSubmittingCreate}
                  style={{
                    padding: '9px 20px',
                    borderRadius: '10px',
                    backgroundColor: '#2563eb',
                    color: '#ffffff',
                    fontSize: '13.5px',
                    fontWeight: 700,
                    cursor: isSubmittingCreate ? 'not-allowed' : 'pointer',
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: '6px',
                    boxShadow: '0 2px 8px rgba(37, 99, 235, 0.3)'
                  }}
                >
                  {isSubmittingCreate ? <Loader2 size={16} className="spin-icon" /> : null}
                  <span>Gửi thư mời kích hoạt</span>
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
      {/* Test Email Modal */}
      {showTestEmailModal && (
        <div
          style={{
            position: 'fixed',
            inset: 0,
            backgroundColor: 'rgba(15, 23, 42, 0.65)',
            backdropFilter: 'blur(4px)',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            padding: '20px',
            zIndex: 9999
          }}
        >
          <div
            style={{
              backgroundColor: '#ffffff',
              borderRadius: '16px',
              maxWidth: '440px',
              width: '100%',
              padding: '24px',
              boxShadow: '0 20px 40px rgba(0,0,0,0.25)'
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', gap: '10px', marginBottom: '8px' }}>
              <div style={{ width: '36px', height: '36px', borderRadius: '10px', backgroundColor: '#ecfdf5', color: '#059669', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                <Mail size={20} />
              </div>
              <h3 style={{ fontSize: '17px', fontWeight: 800, color: '#0f172a', margin: 0 }}>
                Kiểm tra Kết nối SMTP Gmail
              </h3>
            </div>
            <p style={{ fontSize: '13px', color: '#64748b', marginBottom: '16px', lineHeight: 1.45 }}>
              Hệ thống sẽ thử gửi một email kiểm tra thực tế qua máy chủ SMTP để xác nhận thông tin đăng nhập và quyền gửi thư.
            </p>

            {testEmailResult && (
              <div
                style={{
                  display: 'flex',
                  alignItems: 'flex-start',
                  gap: '8px',
                  padding: '12px',
                  borderRadius: '10px',
                  backgroundColor: testEmailResult.success ? '#ecfdf5' : '#fef2f2',
                  border: `1px solid ${testEmailResult.success ? '#a7f3d0' : '#fecaca'}`,
                  color: testEmailResult.success ? '#065f46' : '#b91c1c',
                  fontSize: '12.5px',
                  fontWeight: 600,
                  marginBottom: '16px'
                }}
              >
                {testEmailResult.success ? <CheckCircle2 size={16} color="#059669" /> : <AlertCircle size={16} color="#dc2626" />}
                <span>{testEmailResult.message}</span>
              </div>
            )}

            <form onSubmit={handleSendTestEmail}>
              <div style={{ marginBottom: '18px' }}>
                <label style={{ display: 'block', fontSize: '12.5px', fontWeight: 700, color: '#334155', marginBottom: '6px' }}>
                  Email nhận thử nghiệm
                </label>
                <input
                  type="email"
                  required
                  value={testEmailAddress}
                  onChange={e => setTestEmailAddress(e.target.value)}
                  placeholder="name@gmail.com"
                  style={{
                    width: '100%',
                    padding: '10px 14px',
                    fontSize: '13.5px',
                    borderRadius: '10px',
                    border: '1.5px solid #cbd5e1',
                    outline: 'none'
                  }}
                />
              </div>

              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '10px' }}>
                <button
                  type="button"
                  onClick={() => setShowTestEmailModal(false)}
                  disabled={isSendingTestEmail}
                  style={{
                    padding: '8px 16px',
                    borderRadius: '8px',
                    backgroundColor: '#f1f5f9',
                    color: '#475569',
                    fontWeight: 600,
                    fontSize: '13px',
                    cursor: 'pointer'
                  }}
                >
                  Đóng
                </button>
                <button
                  type="submit"
                  disabled={isSendingTestEmail}
                  style={{
                    padding: '8px 18px',
                    borderRadius: '8px',
                    backgroundColor: '#059669',
                    color: '#ffffff',
                    fontWeight: 700,
                    fontSize: '13px',
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: '6px',
                    cursor: isSendingTestEmail ? 'not-allowed' : 'pointer'
                  }}
                >
                  {isSendingTestEmail ? <Loader2 size={15} className="spin-icon" /> : null}
                  <span>Gửi thư thử nghiệm</span>
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Edit Member Modal */}
      {editingAccount && (
        <div
          style={{
            position: 'fixed',
            inset: 0,
            backgroundColor: 'rgba(15, 23, 42, 0.65)',
            backdropFilter: 'blur(4px)',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            padding: '20px',
            zIndex: 9999
          }}
        >
          <div
            style={{
              backgroundColor: '#ffffff',
              borderRadius: '18px',
              maxWidth: '500px',
              width: '100%',
              padding: '28px',
              boxShadow: '0 24px 50px rgba(0, 0, 0, 0.25)'
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', gap: '12px', marginBottom: '12px' }}>
              <div
                style={{
                  width: '40px',
                  height: '40px',
                  borderRadius: '10px',
                  backgroundColor: '#eff6ff',
                  color: '#2563eb',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center'
                }}
              >
                <Edit3 size={20} />
              </div>
              <div>
                <h2 style={{ fontSize: '18px', fontWeight: 800, color: '#0f172a', margin: 0 }}>
                  Chỉnh sửa thông tin thành viên
                </h2>
                <p style={{ fontSize: '12.5px', color: '#64748b', margin: '2px 0 0' }}>
                  Email: <strong>{editingAccount.email}</strong>
                </p>
              </div>
            </div>

            {editModalError && (
              <div
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  gap: '8px',
                  padding: '10px 14px',
                  borderRadius: '10px',
                  backgroundColor: '#fef2f2',
                  border: '1px solid #fecaca',
                  color: '#b91c1c',
                  fontSize: '12.5px',
                  fontWeight: 600,
                  marginBottom: '16px'
                }}
              >
                <AlertCircle size={16} color="#dc2626" />
                <span>{editModalError}</span>
              </div>
            )}

            <form onSubmit={handleEditSubmit}>
              {/* Full Name */}
              <div style={{ marginBottom: '14px' }}>
                <label style={{ display: 'block', fontSize: '13px', fontWeight: 700, color: '#1e293b', marginBottom: '6px' }}>
                  Họ và tên thành viên <span style={{ color: '#ef4444' }}>*</span>
                </label>
                <input
                  type="text"
                  required
                  value={editForm.fullName}
                  onChange={e => setEditForm({ ...editForm, fullName: e.target.value })}
                  style={{
                    width: '100%',
                    padding: '9px 12px',
                    fontSize: '13.5px',
                    borderRadius: '10px',
                    border: '1.5px solid #cbd5e1',
                    outline: 'none'
                  }}
                />
              </div>

              {/* Role & Username in 2 columns */}
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '14px', marginBottom: '14px' }}>
                <div>
                  <label style={{ display: 'block', fontSize: '13px', fontWeight: 700, color: '#1e293b', marginBottom: '6px' }}>
                    Vai trò hệ thống
                  </label>
                  <select
                    value={editForm.role}
                    disabled={editingAccount.id === user?.id}
                    onChange={e => setEditForm({ ...editForm, role: e.target.value })}
                    style={{
                      width: '100%',
                      padding: '9px 12px',
                      fontSize: '13.5px',
                      borderRadius: '10px',
                      border: '1.5px solid #cbd5e1',
                      outline: 'none',
                      backgroundColor: editingAccount.id === user?.id ? '#f1f5f9' : '#ffffff'
                    }}
                  >
                    <option value="LECTURER">Giảng viên (LECTURER)</option>
                    <option value="LEADERSHIP">Lãnh đạo (LEADERSHIP)</option>
                    <option value="STUDENT">Sinh viên (STUDENT)</option>
                    <option value="ADMIN">Quản trị viên (ADMIN)</option>
                  </select>
                </div>

                <div>
                  <label style={{ display: 'block', fontSize: '13px', fontWeight: 700, color: '#1e293b', marginBottom: '6px' }}>
                    Tên đăng nhập / Mã SV-GV
                  </label>
                  <input
                    type="text"
                    value={editForm.userName}
                    onChange={e => setEditForm({ ...editForm, userName: e.target.value })}
                    style={{
                      width: '100%',
                      padding: '9px 12px',
                      fontSize: '13.5px',
                      borderRadius: '10px',
                      border: '1.5px solid #cbd5e1',
                      outline: 'none'
                    }}
                  />
                </div>
              </div>

              {/* Department & Subject Code */}
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '14px', marginBottom: '22px' }}>
                <div>
                  <label style={{ display: 'block', fontSize: '13px', fontWeight: 700, color: '#1e293b', marginBottom: '6px' }}>
                    Đơn vị / Khoa
                  </label>
                  <input
                    type="text"
                    value={editForm.department}
                    onChange={e => setEditForm({ ...editForm, department: e.target.value })}
                    style={{
                      width: '100%',
                      padding: '9px 12px',
                      fontSize: '13.5px',
                      borderRadius: '10px',
                      border: '1.5px solid #cbd5e1',
                      outline: 'none'
                    }}
                  />
                </div>

                <div>
                  <label style={{ display: 'block', fontSize: '13px', fontWeight: 700, color: '#1e293b', marginBottom: '6px' }}>
                    Mã định danh nghiên cứu
                  </label>
                  <input
                    type="text"
                    value={editForm.anonymizedSubjectCode}
                    onChange={e => setEditForm({ ...editForm, anonymizedSubjectCode: e.target.value })}
                    placeholder="VD: SUBJ-CNTTK23M-01"
                    style={{
                      width: '100%',
                      padding: '9px 12px',
                      fontSize: '13.5px',
                      borderRadius: '10px',
                      border: '1.5px solid #cbd5e1',
                      outline: 'none'
                    }}
                  />
                </div>
              </div>

              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '10px' }}>
                <button
                  type="button"
                  onClick={() => setEditingAccount(null)}
                  disabled={isSubmittingEdit}
                  style={{
                    padding: '9px 18px',
                    borderRadius: '10px',
                    backgroundColor: '#f1f5f9',
                    color: '#475569',
                    fontSize: '13px',
                    fontWeight: 600,
                    cursor: 'pointer'
                  }}
                >
                  Hủy bỏ
                </button>
                <button
                  type="submit"
                  disabled={isSubmittingEdit}
                  style={{
                    padding: '9px 20px',
                    borderRadius: '10px',
                    backgroundColor: '#2563eb',
                    color: '#ffffff',
                    fontSize: '13.5px',
                    fontWeight: 700,
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: '6px',
                    cursor: isSubmittingEdit ? 'not-allowed' : 'pointer'
                  }}
                >
                  {isSubmittingEdit ? <Loader2 size={16} className="spin-icon" /> : null}
                  <span>Lưu thay đổi</span>
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Delete Account Confirmation Modal */}
      {deletingAccount && (
        <div
          style={{
            position: 'fixed',
            inset: 0,
            backgroundColor: 'rgba(15, 23, 42, 0.65)',
            backdropFilter: 'blur(4px)',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            padding: '20px',
            zIndex: 9999
          }}
        >
          <div
            style={{
              backgroundColor: '#ffffff',
              borderRadius: '18px',
              maxWidth: '460px',
              width: '100%',
              padding: '28px',
              boxShadow: '0 24px 50px rgba(0, 0, 0, 0.25)'
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', gap: '12px', marginBottom: '12px' }}>
              <div
                style={{
                  width: '42px',
                  height: '42px',
                  borderRadius: '12px',
                  backgroundColor: '#fef2f2',
                  color: '#dc2626',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  flexShrink: 0
                }}
              >
                <Trash2 size={22} />
              </div>
              <div>
                <h2 style={{ fontSize: '18px', fontWeight: 800, color: '#991b1b', margin: 0 }}>
                  Xác nhận xóa tài khoản
                </h2>
                <p style={{ fontSize: '12.5px', color: '#64748b', margin: '2px 0 0' }}>
                  Cơ chế xóa thông minh bảo vệ toàn vẹn dữ liệu
                </p>
              </div>
            </div>

            <div
              style={{
                padding: '12px 14px',
                borderRadius: '10px',
                backgroundColor: '#fff7ed',
                border: '1px solid #fed7aa',
                color: '#9a3412',
                fontSize: '12.5px',
                lineHeight: 1.5,
                marginBottom: '16px'
              }}
            >
              Bạn đang yêu cầu xóa tài khoản <strong>{deletingAccount.fullName}</strong> (<code>{deletingAccount.email}</code>).
              <br />
              • Nếu tài khoản chưa phát sinh dữ liệu học vụ/thực nghiệm: Hệ thống sẽ <strong>xóa vĩnh viễn</strong> khỏi cơ sở dữ liệu.
              <br />
              • Nếu đã có dữ liệu nghiên cứu: Hệ thống sẽ <strong>khóa và vô hiệu hóa vĩnh viễn (Soft Delete)</strong> để không làm lỗi khóa ngoại.
            </div>

            {deleteModalError && (
              <div
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  gap: '8px',
                  padding: '10px 14px',
                  borderRadius: '10px',
                  backgroundColor: '#fef2f2',
                  border: '1px solid #fecaca',
                  color: '#b91c1c',
                  fontSize: '12.5px',
                  fontWeight: 600,
                  marginBottom: '16px'
                }}
              >
                <AlertCircle size={16} color="#dc2626" />
                <span>{deleteModalError}</span>
              </div>
            )}

            <form onSubmit={handleDeleteSubmit}>
              <div style={{ marginBottom: '20px' }}>
                <label style={{ display: 'block', fontSize: '12.5px', fontWeight: 700, color: '#334155', marginBottom: '6px' }}>
                  Nhập chữ <span style={{ color: '#dc2626', fontFamily: 'monospace' }}>XOA</span> để xác nhận thực thi:
                </label>
                <input
                  type="text"
                  required
                  value={deleteConfirmText}
                  onChange={e => setDeleteConfirmText(e.target.value)}
                  placeholder="Nhập XOA"
                  style={{
                    width: '100%',
                    padding: '10px 14px',
                    fontSize: '14px',
                    fontWeight: 700,
                    borderRadius: '10px',
                    border: '1.5px solid #cbd5e1',
                    outline: 'none'
                  }}
                />
              </div>

              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '10px' }}>
                <button
                  type="button"
                  onClick={() => setDeletingAccount(null)}
                  disabled={isSubmittingDelete}
                  style={{
                    padding: '9px 18px',
                    borderRadius: '10px',
                    backgroundColor: '#f1f5f9',
                    color: '#475569',
                    fontSize: '13px',
                    fontWeight: 600,
                    cursor: 'pointer'
                  }}
                >
                  Hủy bỏ
                </button>
                <button
                  type="submit"
                  disabled={isSubmittingDelete || deleteConfirmText.trim().toUpperCase() !== 'XOA'}
                  style={{
                    padding: '9px 20px',
                    borderRadius: '10px',
                    backgroundColor:
                      isSubmittingDelete || deleteConfirmText.trim().toUpperCase() !== 'XOA' ? '#94a3b8' : '#dc2626',
                    color: '#ffffff',
                    fontSize: '13.5px',
                    fontWeight: 700,
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: '6px',
                    cursor:
                      isSubmittingDelete || deleteConfirmText.trim().toUpperCase() !== 'XOA'
                        ? 'not-allowed'
                        : 'pointer'
                  }}
                >
                  {isSubmittingDelete ? <Loader2 size={16} className="spin-icon" /> : <Trash2 size={15} />}
                  <span>Xác nhận xóa</span>
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
};
