import React, { useState, useEffect, FormEvent } from 'react';
import {
  Lock,
  Eye,
  EyeOff,
  CheckCircle2,
  AlertCircle,
  Loader2,
  ArrowRight,
  ShieldCheck,
  UserCheck
} from 'lucide-react';
import { authService, ApiError, InvitationDetailsDto } from '../api';

export const AcceptInvitationPage: React.FC = () => {
  const isResetMode = window.location.pathname.includes('reset-password');
  const [token, setToken] = useState<string>('');
  const [invitation, setInvitation] = useState<InvitationDetailsDto | null>(null);
  const [isLoadingDetails, setIsLoadingDetails] = useState<boolean>(!isResetMode);
  const [detailsError, setDetailsError] = useState<string | null>(null);

  // Form states
  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [validationError, setValidationError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [isSuccess, setIsSuccess] = useState(false);

  useEffect(() => {
    // Extract token from query params: ?token=XYZ or #token=XYZ
    const searchParams = new URLSearchParams(window.location.search);
    const tokenFromQuery = searchParams.get('token') || '';
    setToken(tokenFromQuery);

    if (!tokenFromQuery) {
      setIsLoadingDetails(false);
      setDetailsError('Không tìm thấy mã xác thực bảo mật trong đường dẫn (thiếu tham số token).');
      return;
    }

    if (isResetMode) {
      setIsLoadingDetails(false);
      return;
    }

    const fetchDetails = async () => {
      setIsLoadingDetails(true);
      setDetailsError(null);
      try {
        const details = await authService.getInvitationDetails(tokenFromQuery);
        setInvitation(details);
      } catch (err: unknown) {
        const msg = err instanceof ApiError ? err.message : 'Thư mời kích hoạt không hợp lệ hoặc đã hết hạn.';
        setDetailsError(msg);
      } finally {
        setIsLoadingDetails(false);
      }
    };

    fetchDetails();
  }, [isResetMode]);

  const validatePasswordForm = (): boolean => {
    if (!password) {
      setValidationError('Vui lòng nhập mật khẩu khởi tạo.');
      return false;
    }
    if (password.length < 8) {
      setValidationError('Mật khẩu phải có tối thiểu 8 ký tự để đảm bảo an toàn.');
      return false;
    }
    if (!confirmPassword) {
      setValidationError('Vui lòng xác nhận lại mật khẩu.');
      return false;
    }
    if (password !== confirmPassword) {
      setValidationError('Mật khẩu xác nhận không khớp.');
      return false;
    }
    setValidationError(null);
    return true;
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (!validatePasswordForm()) return;

    setIsSubmitting(true);
    setValidationError(null);

    try {
      if (isResetMode) {
        await authService.resetPassword({
          token,
          newPassword: password,
          confirmPassword
        });
      } else {
        await authService.acceptInvitation({
          token,
          password,
          confirmPassword
        });
      }
      setIsSuccess(true);
    } catch (err: unknown) {
      const msg = err instanceof ApiError 
        ? err.message 
        : (isResetMode ? 'Đặt lại mật khẩu thất bại. Token có thể đã hết hạn.' : 'Kích hoạt tài khoản thất bại. Vui lòng thử lại hoặc liên hệ quản trị viên.');
      setValidationError(msg);
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleGoToLogin = () => {
    // Clear URL parameters and return to login root
    window.location.href = window.location.origin + window.location.pathname;
  };

  return (
    <div
      style={{
        minHeight: '100vh',
        width: '100%',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        background: 'linear-gradient(135deg, #0284c7 0%, #0369a1 50%, #0f172a 100%)',
        padding: '24px',
        fontFamily: 'var(--font-family)'
      }}
    >
      <div
        style={{
          width: '100%',
          maxWidth: '480px',
          backgroundColor: '#ffffff',
          borderRadius: '20px',
          boxShadow: '0 24px 60px rgba(15, 23, 42, 0.35)',
          overflow: 'hidden',
          border: '1px solid rgba(255, 255, 255, 0.2)'
        }}
      >
        {/* Top Header Banner */}
        <div
          style={{
            background: 'linear-gradient(135deg, #0284c7 0%, #0369a1 100%)',
            padding: '28px 32px',
            color: '#ffffff',
            textAlign: 'center'
          }}
        >
          <div
            style={{
              width: '56px',
              height: '56px',
              borderRadius: '16px',
              backgroundColor: '#ffffff',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              margin: '0 auto 14px',
              boxShadow: '0 8px 20px rgba(0, 0, 0, 0.15)'
            }}
          >
            <UserCheck size={32} color="#0284c7" />
          </div>
          <h1 style={{ fontSize: '20px', fontWeight: 800, margin: 0, letterSpacing: '-0.01em', color: '#ffffff' }}>
            {isResetMode ? 'Thiết lập Lại Mật khẩu' : 'Kích hoạt Tài khoản Thành viên'}
          </h1>
          <p style={{ fontSize: '13px', color: '#e0f2fe', marginTop: '6px', fontWeight: 500 }}>
            {isResetMode ? 'Nhập mật khẩu mới an toàn cho tài khoản của bạn' : 'Hệ thống Dashboard Thích ứng - Trường ĐH CNTT & TT (ICTU)'}
          </p>
        </div>

        {/* Content Body */}
        <div style={{ padding: '28px 32px 32px' }}>
          {isLoadingDetails ? (
            <div style={{ textAlign: 'center', padding: '36px 0', color: '#64748b' }}>
              <Loader2 size={32} className="spin-icon" style={{ margin: '0 auto 12px', color: '#0284c7' }} />
              <div style={{ fontSize: '14px', fontWeight: 600 }}>Đang xác thực thông tin thư mời...</div>
            </div>
          ) : detailsError ? (
            <div style={{ textAlign: 'center', padding: '16px 0' }}>
              <div
                style={{
                  width: '52px',
                  height: '52px',
                  borderRadius: '14px',
                  backgroundColor: '#fef2f2',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  margin: '0 auto 14px'
                }}
              >
                <AlertCircle size={30} color="#dc2626" />
              </div>
              <h3 style={{ fontSize: '16px', fontWeight: 800, color: '#991b1b', marginBottom: '8px' }}>
                Thư mời không còn hiệu lực
              </h3>
              <p style={{ fontSize: '13px', color: '#64748b', marginBottom: '24px', lineHeight: 1.5 }}>
                {detailsError}
              </p>
              <button
                type="button"
                onClick={handleGoToLogin}
                style={{
                  width: '100%',
                  padding: '11px 20px',
                  borderRadius: '10px',
                  backgroundColor: '#0284c7',
                  color: '#ffffff',
                  fontWeight: 700,
                  fontSize: '13.5px',
                  cursor: 'pointer'
                }}
              >
                Quay về trang đăng nhập
              </button>
            </div>
          ) : isSuccess ? (
            <div style={{ textAlign: 'center', padding: '16px 0' }}>
              <div
                style={{
                  width: '56px',
                  height: '56px',
                  borderRadius: '16px',
                  backgroundColor: '#ecfdf5',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  margin: '0 auto 14px'
                }}
              >
                <CheckCircle2 size={34} color="#10b981" />
              </div>
              <h3 style={{ fontSize: '18px', fontWeight: 800, color: '#065f46', marginBottom: '8px' }}>
                Kích hoạt tài khoản thành công!
              </h3>
              <p style={{ fontSize: '13.5px', color: '#475569', marginBottom: '24px', lineHeight: 1.5 }}>
                Chào mừng <strong>{invitation?.fullName}</strong>. Mật khẩu cá nhân đã được thiết lập an toàn. Bạn có thể đăng nhập ngay bằng email này.
              </p>
              <button
                type="button"
                onClick={handleGoToLogin}
                style={{
                  width: '100%',
                  padding: '12px 20px',
                  borderRadius: '12px',
                  backgroundColor: '#10b981',
                  color: '#ffffff',
                  fontWeight: 700,
                  fontSize: '14px',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  gap: '8px',
                  boxShadow: '0 4px 14px rgba(16, 185, 129, 0.3)',
                  cursor: 'pointer'
                }}
              >
                <span>Đăng nhập ngay</span>
                <ArrowRight size={18} />
              </button>
            </div>
          ) : (
            <form onSubmit={handleSubmit} noValidate>
              {/* Member Profile Card */}
              <div
                style={{
                  backgroundColor: '#f8fafc',
                  border: '1px solid #e2e8f0',
                  borderRadius: '14px',
                  padding: '14px 16px',
                  marginBottom: '20px'
                }}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', marginBottom: '8px' }}>
                  <div>
                    <div style={{ fontSize: '15px', fontWeight: 800, color: '#0f172a' }}>
                      {invitation?.fullName}
                    </div>
                    <div style={{ fontSize: '12.5px', color: '#64748b' }}>
                      {invitation?.email}
                    </div>
                  </div>
                  <span
                    style={{
                      padding: '3px 10px',
                      borderRadius: '9999px',
                      backgroundColor: '#eff6ff',
                      color: '#2563eb',
                      fontSize: '11.5px',
                      fontWeight: 700
                    }}
                  >
                    {invitation?.role}
                  </span>
                </div>
                {invitation?.department && (
                  <div style={{ fontSize: '12px', color: '#475569', borderTop: '1px solid #edf2f7', paddingTop: '6px' }}>
                    Đơn vị: <strong>{invitation.department}</strong>
                  </div>
                )}
              </div>

              {/* Validation Error */}
              {validationError && (
                <div
                  style={{
                    display: 'flex',
                    alignItems: 'center',
                    gap: '8px',
                    padding: '11px 14px',
                    borderRadius: '10px',
                    backgroundColor: '#fef2f2',
                    border: '1px solid #fecaca',
                    color: '#b91c1c',
                    fontSize: '13px',
                    fontWeight: 600,
                    marginBottom: '18px'
                  }}
                >
                  <AlertCircle size={17} color="#dc2626" style={{ flexShrink: 0 }} />
                  <span>{validationError}</span>
                </div>
              )}

              {/* Password Input */}
              <div style={{ marginBottom: '16px' }}>
                <label style={{ display: 'block', fontSize: '13px', fontWeight: 700, color: '#1e293b', marginBottom: '6px' }}>
                  Thiết lập mật khẩu mới (Tối thiểu 8 ký tự)
                </label>
                <div style={{ position: 'relative' }}>
                  <Lock size={18} color="#64748b" style={{ position: 'absolute', left: '14px', top: '50%', transform: 'translateY(-50%)', pointerEvents: 'none' }} />
                  <input
                    type={showPassword ? 'text' : 'password'}
                    value={password}
                    onChange={e => {
                      setPassword(e.target.value);
                      if (validationError) setValidationError(null);
                    }}
                    placeholder="Nhập mật khẩu an toàn"
                    disabled={isSubmitting}
                    style={{
                      width: '100%',
                      padding: '11px 42px 11px 42px',
                      fontSize: '14px',
                      color: '#0f172a',
                      backgroundColor: '#f8fafc',
                      border: '1.5px solid #cbd5e1',
                      borderRadius: '12px',
                      outline: 'none'
                    }}
                  />
                  <button
                    type="button"
                    onClick={() => setShowPassword(p => !p)}
                    style={{ position: 'absolute', right: '12px', top: '50%', transform: 'translateY(-50%)', color: '#64748b', background: 'none' }}
                  >
                    {showPassword ? <EyeOff size={18} /> : <Eye size={18} />}
                  </button>
                </div>
              </div>

              {/* Confirm Password Input */}
              <div style={{ marginBottom: '22px' }}>
                <label style={{ display: 'block', fontSize: '13px', fontWeight: 700, color: '#1e293b', marginBottom: '6px' }}>
                  Xác nhận lại mật khẩu
                </label>
                <div style={{ position: 'relative' }}>
                  <Lock size={18} color="#64748b" style={{ position: 'absolute', left: '14px', top: '50%', transform: 'translateY(-50%)', pointerEvents: 'none' }} />
                  <input
                    type={showPassword ? 'text' : 'password'}
                    value={confirmPassword}
                    onChange={e => {
                      setConfirmPassword(e.target.value);
                      if (validationError) setValidationError(null);
                    }}
                    placeholder="Nhập lại mật khẩu để xác nhận"
                    disabled={isSubmitting}
                    style={{
                      width: '100%',
                      padding: '11px 42px 11px 42px',
                      fontSize: '14px',
                      color: '#0f172a',
                      backgroundColor: '#f8fafc',
                      border: '1.5px solid #cbd5e1',
                      borderRadius: '12px',
                      outline: 'none'
                    }}
                  />
                </div>
              </div>

              {/* Submit Button */}
              <button
                type="submit"
                disabled={isSubmitting}
                style={{
                  width: '100%',
                  padding: '12px 20px',
                  borderRadius: '12px',
                  backgroundColor: isSubmitting ? '#64748b' : '#0284c7',
                  color: '#ffffff',
                  fontSize: '14px',
                  fontWeight: 700,
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  gap: '8px',
                  boxShadow: '0 4px 14px rgba(2, 132, 199, 0.3)',
                  cursor: isSubmitting ? 'not-allowed' : 'pointer'
                }}
              >
                {isSubmitting ? (
                  <>
                    <Loader2 size={18} className="spin-icon" />
                    <span>Đang kích hoạt tài khoản...</span>
                  </>
                ) : (
                  <>
                    <span>Hoàn tất kích hoạt & Đăng nhập</span>
                    <ArrowRight size={18} />
                  </>
                )}
              </button>

              <div
                style={{
                  marginTop: '18px',
                  paddingTop: '14px',
                  borderTop: '1px solid #f1f5f9',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  gap: '6px',
                  fontSize: '12px',
                  color: '#64748b'
                }}
              >
                <ShieldCheck size={15} color="#10b981" />
                <span>Mật khẩu được mã hóa an toàn theo chuẩn PBKDF2</span>
              </div>
            </form>
          )}
        </div>
      </div>
    </div>
  );
};
