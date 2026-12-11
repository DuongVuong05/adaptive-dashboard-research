import React, { useState, useEffect, useRef, FormEvent } from 'react';
import {
  GraduationCap,
  Lock,
  User,
  Eye,
  EyeOff,
  AlertCircle,
  ShieldCheck,
  ArrowRight,
  ArrowLeft,
  Loader2,
  KeyRound,
  Mail,
  RefreshCw,
  CheckCircle2
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { authService, ApiError } from '../api';

export const LoginPage: React.FC = () => {
  const { login, verifyOtp, resendOtp, isLoading, error, sessionExpiredMessage, clearError } = useAuth();

  // Step 1: Credential States
  const [usernameOrEmail, setUsernameOrEmail] = useState('');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [validationError, setValidationError] = useState<string | null>(null);

  // Step 2: 2FA OTP Challenge States
  const [isOtpStep, setIsOtpStep] = useState(false);
  const [challengeToken, setChallengeToken] = useState('');
  const [maskedEmail, setMaskedEmail] = useState('');
  const [otpCode, setOtpCode] = useState('');
  const [otpExpirySeconds, setOtpExpirySeconds] = useState(300);
  const [resendCooldownSeconds, setResendCooldownSeconds] = useState(60);
  const [isResendingOtp, setIsResendingOtp] = useState(false);
  const [resendSuccessMessage, setResendSuccessMessage] = useState<string | null>(null);

  // Forgot Password Modal State
  const [showForgotPassword, setShowForgotPassword] = useState(false);
  const [forgotEmail, setForgotEmail] = useState('');
  const [isSubmittingForgot, setIsSubmittingForgot] = useState(false);
  const [forgotResult, setForgotResult] = useState<{ success: boolean; message: string } | null>(null);

  // Resend Email Verification Modal State
  const [showResendVerificationModal, setShowResendVerificationModal] = useState(false);
  const [resendVerificationEmail, setResendVerificationEmail] = useState('');
  const [isSubmittingResendVerification, setIsSubmittingResendVerification] = useState(false);
  const [resendVerificationResult, setResendVerificationResult] = useState<{ success: boolean; message: string } | null>(null);

  // Timers
  const expiryTimerRef = useRef<number | null>(null);
  const cooldownTimerRef = useRef<number | null>(null);

  // Clean up timers on unmount
  useEffect(() => {
    return () => {
      if (expiryTimerRef.current !== null) clearInterval(expiryTimerRef.current);
      if (cooldownTimerRef.current !== null) clearInterval(cooldownTimerRef.current);
    };
  }, []);

  // OTP Countdown effect
  useEffect(() => {
    if (isOtpStep && otpExpirySeconds > 0) {
      expiryTimerRef.current = window.setInterval(() => {
        setOtpExpirySeconds(prev => {
          if (prev <= 1) {
            if (expiryTimerRef.current !== null) clearInterval(expiryTimerRef.current);
            return 0;
          }
          return prev - 1;
        });
      }, 1000);

      return () => {
        if (expiryTimerRef.current !== null) clearInterval(expiryTimerRef.current);
      };
    }
  }, [isOtpStep, otpExpirySeconds]);

  // Resend cooldown timer effect
  useEffect(() => {
    if (isOtpStep && resendCooldownSeconds > 0) {
      cooldownTimerRef.current = window.setInterval(() => {
        setResendCooldownSeconds(prev => {
          if (prev <= 1) {
            if (cooldownTimerRef.current !== null) clearInterval(cooldownTimerRef.current);
            return 0;
          }
          return prev - 1;
        });
      }, 1000);

      return () => {
        if (cooldownTimerRef.current !== null) clearInterval(cooldownTimerRef.current);
      };
    }
  }, [isOtpStep, resendCooldownSeconds]);

  const formatTimer = (seconds: number): string => {
    const mins = Math.floor(seconds / 60);
    const secs = seconds % 60;
    return `${mins.toString().padStart(2, '0')}:${secs.toString().padStart(2, '0')}`;
  };

  const validateLoginForm = (): boolean => {
    const trimmedUser = usernameOrEmail.trim();
    if (!trimmedUser) {
      setValidationError('Vui lòng nhập Email hoặc Tên đăng nhập.');
      return false;
    }
    if (trimmedUser.length < 3 || trimmedUser.length > 256) {
      setValidationError('Tên đăng nhập hoặc Email phải từ 3 đến 256 ký tự.');
      return false;
    }
    if (!password) {
      setValidationError('Vui lòng nhập mật khẩu.');
      return false;
    }
    if (password.length < 6) {
      setValidationError('Mật khẩu phải có tối thiểu 6 ký tự.');
      return false;
    }
    setValidationError(null);
    return true;
  };

  const handleLoginSubmit = async (e: FormEvent) => {
    e.preventDefault();
    clearError();
    setResendSuccessMessage(null);

    if (!validateLoginForm()) return;

    try {
      const response = await login(usernameOrEmail.trim(), password);
      if (response.requiresOtp && response.challengeToken) {
        setChallengeToken(response.challengeToken);
        setMaskedEmail(response.maskedEmail || 'email quản trị bảo mật');
        setOtpExpirySeconds(response.expiresInSeconds || 300);
        setResendCooldownSeconds(60);
        setIsOtpStep(true);
        setOtpCode('');
      }
    } catch {
      // Handled in AuthContext
    }
  };

  const handleOtpSubmit = async (e: FormEvent) => {
    e.preventDefault();
    clearError();
    setValidationError(null);

    const cleanOtp = otpCode.trim();
    if (!cleanOtp || cleanOtp.length !== 6 || !/^\d{6}$/.test(cleanOtp)) {
      setValidationError('Vui lòng nhập đầy đủ 6 chữ số mã xác thực OTP.');
      return;
    }

    if (otpExpirySeconds <= 0) {
      setValidationError('Mã OTP đã hết hiệu lực. Vui lòng bấm "Gửi lại mã OTP" để nhận mã mới.');
      return;
    }

    try {
      await verifyOtp(challengeToken, cleanOtp);
    } catch {
      // Handled in AuthContext
    }
  };

  const handleResendOtp = async () => {
    if (resendCooldownSeconds > 0 || isResendingOtp) return;
    clearError();
    setValidationError(null);
    setResendSuccessMessage(null);
    setIsResendingOtp(true);

    try {
      const res = await resendOtp(challengeToken);
      setOtpExpirySeconds(res.expiresInSeconds || 300);
      setResendCooldownSeconds(60);
      setResendSuccessMessage(res.message || 'Đã gửi lại mã OTP mới qua email.');
    } catch {
      // Handled in AuthContext
    } finally {
      setIsResendingOtp(false);
    }
  };

  const handleBackToLogin = () => {
    setIsOtpStep(false);
    setChallengeToken('');
    setOtpCode('');
    clearError();
    setValidationError(null);
    setResendSuccessMessage(null);
  };

  const handleForgotPasswordSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (!forgotEmail.trim() || !forgotEmail.includes('@')) {
      setForgotResult({ success: false, message: 'Vui lòng nhập địa chỉ email hợp lệ.' });
      return;
    }

    setIsSubmittingForgot(true);
    setForgotResult(null);

    try {
      const res = await authService.forgotPassword(forgotEmail.trim());
      setForgotResult(res);
    } catch (err: unknown) {
      const msg = err instanceof ApiError ? err.message : 'Có lỗi xảy ra khi xử lý yêu cầu đặt lại mật khẩu.';
      setForgotResult({ success: false, message: msg });
    } finally {
      setIsSubmittingForgot(false);
    }
  };

  const handleResendVerificationSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (!resendVerificationEmail.trim() || !resendVerificationEmail.includes('@')) {
      setResendVerificationResult({ success: false, message: 'Vui lòng nhập địa chỉ email hợp lệ.' });
      return;
    }

    setIsSubmittingResendVerification(true);
    setResendVerificationResult(null);

    try {
      const res = await authService.resendVerification(resendVerificationEmail.trim());
      setResendVerificationResult(res);
    } catch (err: unknown) {
      const msg = err instanceof ApiError ? err.message : 'Có lỗi xảy ra khi yêu cầu gửi lại email xác thực.';
      setResendVerificationResult({ success: false, message: msg });
    } finally {
      setIsSubmittingResendVerification(false);
    }
  };

  const activeErrorMessage = validationError || error || sessionExpiredMessage;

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
          maxWidth: '460px',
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
            background: isOtpStep
              ? 'linear-gradient(135deg, #4f46e5 0%, #3730a3 100%)'
              : 'linear-gradient(135deg, #0284c7 0%, #0369a1 100%)',
            padding: '28px 32px',
            color: '#ffffff',
            textAlign: 'center',
            transition: 'background 0.3s ease'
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
            {isOtpStep ? (
              <KeyRound size={30} color="#4f46e5" />
            ) : (
              <GraduationCap size={32} color="#0284c7" />
            )}
          </div>
          <h1 style={{ fontSize: '20px', fontWeight: 800, margin: 0, letterSpacing: '-0.01em', color: '#ffffff' }}>
            {isOtpStep ? 'Xác thực bảo mật 2 lớp (Admin OTP)' : 'Adaptive Dashboard Research'}
          </h1>
          <p style={{ fontSize: '13px', color: '#e0f2fe', marginTop: '6px', fontWeight: 500 }}>
            {isOtpStep
              ? 'Mã bảo mật dùng 1 lần đã được gửi qua email quản trị'
              : 'Hệ thống Dashboard Thích ứng theo Vai trò & Hành vi'}
          </p>
        </div>

        {/* STEP 2: ADMIN OTP VERIFICATION SCREEN */}
        {isOtpStep ? (
          <form onSubmit={handleOtpSubmit} noValidate style={{ padding: '28px 32px 32px' }}>
            {/* Masked Email Info Box */}
            <div
              style={{
                backgroundColor: '#eff6ff',
                border: '1px solid #bfdbfe',
                borderRadius: '12px',
                padding: '12px 16px',
                marginBottom: '20px',
                display: 'flex',
                alignItems: 'center',
                gap: '10px'
              }}
            >
              <Mail size={20} color="#2563eb" style={{ flexShrink: 0 }} />
              <div style={{ fontSize: '12.5px', color: '#1e40af', lineHeight: 1.4 }}>
                Mã xác thực gồm 6 chữ số đã được gửi tới email: <strong>{maskedEmail}</strong>
              </div>
            </div>

            {/* Error Alert */}
            {activeErrorMessage && (
              <div
                role="alert"
                style={{
                  display: 'flex',
                  alignItems: 'flex-start',
                  gap: '10px',
                  padding: '12px 14px',
                  borderRadius: '12px',
                  backgroundColor: '#fef2f2',
                  border: '1px solid #fecaca',
                  color: '#b91c1c',
                  fontSize: '13px',
                  fontWeight: 600,
                  marginBottom: '20px',
                  lineHeight: 1.45
                }}
              >
                <AlertCircle size={18} color="#dc2626" style={{ flexShrink: 0, marginTop: '1px' }} />
                <span>{activeErrorMessage}</span>
              </div>
            )}

            {/* Resend Success Notice */}
            {resendSuccessMessage && (
              <div
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  gap: '8px',
                  padding: '10px 14px',
                  borderRadius: '10px',
                  backgroundColor: '#ecfdf5',
                  border: '1px solid #a7f3d0',
                  color: '#065f46',
                  fontSize: '12.5px',
                  fontWeight: 600,
                  marginBottom: '18px'
                }}
              >
                <CheckCircle2 size={16} color="#10b981" />
                <span>{resendSuccessMessage}</span>
              </div>
            )}

            {/* 6-digit OTP Input */}
            <div style={{ marginBottom: '20px' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '8px' }}>
                <label
                  htmlFor="admin-otp-code"
                  style={{ fontSize: '13px', fontWeight: 700, color: '#1e293b' }}
                >
                  Nhập mã OTP 6 chữ số
                </label>
                <span
                  style={{
                    fontSize: '12px',
                    fontWeight: 700,
                    color: otpExpirySeconds > 60 ? '#2563eb' : '#dc2626',
                    fontFamily: 'monospace'
                  }}
                >
                  Hiệu lực: {formatTimer(otpExpirySeconds)}
                </span>
              </div>

              <input
                id="admin-otp-code"
                type="text"
                inputMode="numeric"
                autoComplete="one-time-code"
                maxLength={6}
                value={otpCode}
                onChange={e => {
                  const val = e.target.value.replace(/\D/g, '').slice(0, 6);
                  setOtpCode(val);
                  if (validationError) setValidationError(null);
                }}
                placeholder="• • • • • •"
                disabled={isLoading}
                autoFocus
                style={{
                  width: '100%',
                  padding: '14px',
                  fontSize: '24px',
                  fontWeight: 800,
                  letterSpacing: '12px',
                  textAlign: 'center',
                  color: '#1e293b',
                  backgroundColor: '#f8fafc',
                  border: '2px solid #cbd5e1',
                  borderRadius: '14px',
                  outline: 'none',
                  transition: 'all 0.15s ease',
                  fontFamily: 'monospace'
                }}
                onFocus={e => {
                  e.currentTarget.style.borderColor = '#4f46e5';
                  e.currentTarget.style.backgroundColor = '#ffffff';
                  e.currentTarget.style.boxShadow = '0 0 0 3px rgba(79, 70, 229, 0.15)';
                }}
                onBlur={e => {
                  e.currentTarget.style.borderColor = '#cbd5e1';
                  e.currentTarget.style.backgroundColor = '#f8fafc';
                  e.currentTarget.style.boxShadow = 'none';
                }}
              />
            </div>

            {/* Submit OTP Button */}
            <button
              type="submit"
              disabled={isLoading || otpCode.length !== 6 || otpExpirySeconds <= 0}
              style={{
                width: '100%',
                padding: '12px 20px',
                borderRadius: '12px',
                backgroundColor:
                  isLoading || otpCode.length !== 6 || otpExpirySeconds <= 0 ? '#94a3b8' : '#4f46e5',
                color: '#ffffff',
                fontSize: '14px',
                fontWeight: 700,
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                gap: '8px',
                boxShadow: '0 4px 14px rgba(79, 70, 229, 0.3)',
                transition: 'all 0.2s ease',
                cursor:
                  isLoading || otpCode.length !== 6 || otpExpirySeconds <= 0 ? 'not-allowed' : 'pointer',
                marginBottom: '16px'
              }}
            >
              {isLoading ? (
                <>
                  <Loader2 size={18} className="spin-icon" />
                  <span>Đang kiểm tra mã OTP...</span>
                </>
              ) : (
                <>
                  <span>Xác nhận OTP & Đăng nhập</span>
                  <ArrowRight size={18} />
                </>
              )}
            </button>

            {/* Resend OTP and Back to Login Controls */}
            <div
              style={{
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'space-between',
                paddingTop: '12px',
                borderTop: '1px solid #f1f5f9',
                fontSize: '12.5px'
              }}
            >
              <button
                type="button"
                onClick={handleBackToLogin}
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '4px',
                  color: '#64748b',
                  fontWeight: 600,
                  backgroundColor: 'transparent',
                  cursor: 'pointer'
                }}
              >
                <ArrowLeft size={15} />
                <span>Quay lại</span>
              </button>

              <button
                type="button"
                onClick={handleResendOtp}
                disabled={resendCooldownSeconds > 0 || isResendingOtp}
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '6px',
                  color: resendCooldownSeconds > 0 ? '#94a3b8' : '#4f46e5',
                  fontWeight: 700,
                  backgroundColor: 'transparent',
                  cursor: resendCooldownSeconds > 0 ? 'not-allowed' : 'pointer'
                }}
              >
                <RefreshCw size={14} className={isResendingOtp ? 'spin-icon' : ''} />
                <span>
                  {resendCooldownSeconds > 0
                    ? `Gửi lại sau (${resendCooldownSeconds}s)`
                    : 'Gửi lại mã OTP'}
                </span>
              </button>
            </div>
          </form>
        ) : (
          /* STEP 1: CREDENTIALS LOGIN SCREEN */
          <form onSubmit={handleLoginSubmit} noValidate style={{ padding: '28px 32px 32px' }}>
            {/* Error / Session Expired Alert */}
            {activeErrorMessage && (
              <div
                role="alert"
                style={{
                  display: 'flex',
                  alignItems: 'flex-start',
                  gap: '10px',
                  padding: '12px 14px',
                  borderRadius: '12px',
                  backgroundColor: '#fef2f2',
                  border: '1px solid #fecaca',
                  color: '#b91c1c',
                  fontSize: '13px',
                  fontWeight: 600,
                  marginBottom: '20px',
                  lineHeight: 1.45
                }}
              >
                <AlertCircle size={18} color="#dc2626" style={{ flexShrink: 0, marginTop: '1px' }} />
                <span>{activeErrorMessage}</span>
              </div>
            )}

            {/* Username or Email Input */}
            <div style={{ marginBottom: '18px' }}>
              <label
                htmlFor="login-username"
                style={{
                  display: 'block',
                  fontSize: '13px',
                  fontWeight: 700,
                  color: '#1e293b',
                  marginBottom: '6px'
                }}
              >
                Tên đăng nhập hoặc Email
              </label>
              <div style={{ position: 'relative' }}>
                <User
                  size={18}
                  color="#64748b"
                  style={{
                    position: 'absolute',
                    left: '14px',
                    top: '50%',
                    transform: 'translateY(-50%)',
                    pointerEvents: 'none'
                  }}
                />
                <input
                  id="login-username"
                  name="usernameOrEmail"
                  type="text"
                  autoComplete="username"
                  disabled={isLoading}
                  value={usernameOrEmail}
                  onChange={e => {
                    setUsernameOrEmail(e.target.value);
                    if (validationError) setValidationError(null);
                  }}
                  placeholder="Nhập email hoặc tên tài khoản"
                  style={{
                    width: '100%',
                    padding: '11px 14px 11px 42px',
                    fontSize: '14px',
                    color: '#0f172a',
                    backgroundColor: '#f8fafc',
                    border: '1.5px solid #cbd5e1',
                    borderRadius: '12px',
                    outline: 'none',
                    transition: 'all 0.15s ease'
                  }}
                  onFocus={e => {
                    e.currentTarget.style.borderColor = '#0284c7';
                    e.currentTarget.style.backgroundColor = '#ffffff';
                    e.currentTarget.style.boxShadow = '0 0 0 3px rgba(2, 132, 199, 0.12)';
                  }}
                  onBlur={e => {
                    e.currentTarget.style.borderColor = '#cbd5e1';
                    e.currentTarget.style.backgroundColor = '#f8fafc';
                    e.currentTarget.style.boxShadow = 'none';
                  }}
                />
              </div>
            </div>

            {/* Password Input */}
            <div style={{ marginBottom: '14px' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '6px' }}>
                <label
                  htmlFor="login-password"
                  style={{
                    fontSize: '13px',
                    fontWeight: 700,
                    color: '#1e293b'
                  }}
                >
                  Mật khẩu xác thực
                </label>
                <button
                  type="button"
                  onClick={() => {
                    setShowForgotPassword(true);
                    setForgotResult(null);
                    setForgotEmail(usernameOrEmail.includes('@') ? usernameOrEmail : '');
                  }}
                  style={{
                    fontSize: '12px',
                    fontWeight: 600,
                    color: '#0284c7',
                    backgroundColor: 'transparent',
                    cursor: 'pointer'
                  }}
                >
                  Quên mật khẩu?
                </button>
              </div>
              <div style={{ position: 'relative' }}>
                <Lock
                  size={18}
                  color="#64748b"
                  style={{
                    position: 'absolute',
                    left: '14px',
                    top: '50%',
                    transform: 'translateY(-50%)',
                    pointerEvents: 'none'
                  }}
                />
                <input
                  id="login-password"
                  name="password"
                  type={showPassword ? 'text' : 'password'}
                  autoComplete="current-password"
                  disabled={isLoading}
                  value={password}
                  onChange={e => {
                    setPassword(e.target.value);
                    if (validationError) setValidationError(null);
                  }}
                  placeholder="Nhập mật khẩu"
                  style={{
                    width: '100%',
                    padding: '11px 42px 11px 42px',
                    fontSize: '14px',
                    color: '#0f172a',
                    backgroundColor: '#f8fafc',
                    border: '1.5px solid #cbd5e1',
                    borderRadius: '12px',
                    outline: 'none',
                    transition: 'all 0.15s ease'
                  }}
                  onFocus={e => {
                    e.currentTarget.style.borderColor = '#0284c7';
                    e.currentTarget.style.backgroundColor = '#ffffff';
                    e.currentTarget.style.boxShadow = '0 0 0 3px rgba(2, 132, 199, 0.12)';
                  }}
                  onBlur={e => {
                    e.currentTarget.style.borderColor = '#cbd5e1';
                    e.currentTarget.style.backgroundColor = '#f8fafc';
                    e.currentTarget.style.boxShadow = 'none';
                  }}
                />
                <button
                  type="button"
                  onClick={() => setShowPassword(prev => !prev)}
                  title={showPassword ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
                  style={{
                    position: 'absolute',
                    right: '12px',
                    top: '50%',
                    transform: 'translateY(-50%)',
                    color: '#64748b',
                    padding: '4px',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'center'
                  }}
                >
                  {showPassword ? <EyeOff size={18} /> : <Eye size={18} />}
                </button>
              </div>
            </div>

            {/* Submit Button */}
            <button
              type="submit"
              disabled={isLoading}
              style={{
                marginTop: '10px',
                width: '100%',
                padding: '12px 20px',
                borderRadius: '12px',
                backgroundColor: isLoading ? '#64748b' : '#0284c7',
                color: '#ffffff',
                fontSize: '14px',
                fontWeight: 700,
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                gap: '8px',
                boxShadow: '0 4px 14px rgba(2, 132, 199, 0.3)',
                transition: 'all 0.2s ease',
                cursor: isLoading ? 'not-allowed' : 'pointer'
              }}
            >
              {isLoading ? (
                <>
                  <Loader2 size={18} className="spin-icon" />
                  <span>Đang xác thực thông tin...</span>
                </>
              ) : (
                <>
                  <span>Đăng nhập hệ thống</span>
                  <ArrowRight size={18} />
                </>
              )}
            </button>

            {/* Resend Verification Action Link */}
            <div style={{ marginTop: '14px', textAlign: 'center' }}>
              <button
                type="button"
                onClick={() => {
                  setShowResendVerificationModal(true);
                  setResendVerificationResult(null);
                  setResendVerificationEmail(usernameOrEmail.includes('@') ? usernameOrEmail : '');
                }}
                style={{
                  fontSize: '12.5px',
                  fontWeight: 600,
                  color: '#475569',
                  backgroundColor: 'transparent',
                  cursor: 'pointer',
                  textDecoration: 'underline'
                }}
              >
                Chưa nhận được thư mời hoặc email xác thực?
              </button>
            </div>

            {/* Security Footer Notice */}
            <div
              style={{
                marginTop: '16px',
                paddingTop: '16px',
                borderTop: '1px solid #f1f5f9',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                gap: '6px',
                fontSize: '12px',
                color: '#64748b',
                textAlign: 'center'
              }}
            >
              <ShieldCheck size={15} color="#10b981" style={{ flexShrink: 0 }} />
              <span>Xác thực an toàn • Bắt buộc OTP Email đối với Quản trị viên</span>
            </div>
          </form>
        )}
      </div>

      {/* Forgot Password Modal */}
      {showForgotPassword && (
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
              maxWidth: '420px',
              width: '100%',
              padding: '24px',
              boxShadow: '0 20px 40px rgba(0,0,0,0.25)'
            }}
          >
            <h3 style={{ fontSize: '17px', fontWeight: 800, color: '#0f172a', marginBottom: '8px' }}>
              Quên mật khẩu đăng nhập
            </h3>
            <p style={{ fontSize: '13px', color: '#64748b', marginBottom: '16px', lineHeight: 1.45 }}>
              Nhập địa chỉ email tài khoản của bạn để nhận liên kết khôi phục mật khẩu.
            </p>

            {forgotResult && (
              <div
                style={{
                  padding: '12px',
                  borderRadius: '10px',
                  backgroundColor: forgotResult.success ? '#ecfdf5' : '#fef2f2',
                  border: `1px solid ${forgotResult.success ? '#a7f3d0' : '#fecaca'}`,
                  color: forgotResult.success ? '#065f46' : '#b91c1c',
                  fontSize: '12.5px',
                  fontWeight: 600,
                  marginBottom: '16px'
                }}
              >
                {forgotResult.message}
              </div>
            )}

            <form onSubmit={handleForgotPasswordSubmit}>
              <div style={{ marginBottom: '18px' }}>
                <label style={{ display: 'block', fontSize: '12.5px', fontWeight: 700, color: '#334155', marginBottom: '6px' }}>
                  Email đã đăng ký
                </label>
                <input
                  type="email"
                  value={forgotEmail}
                  onChange={e => setForgotEmail(e.target.value)}
                  placeholder="name@ictu.edu.vn"
                  required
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
                  onClick={() => setShowForgotPassword(false)}
                  style={{
                    padding: '8px 16px',
                    borderRadius: '8px',
                    backgroundColor: '#f1f5f9',
                    color: '#475569',
                    fontWeight: 600,
                    fontSize: '13px'
                  }}
                >
                  Đóng
                </button>
                <button
                  type="submit"
                  disabled={isSubmittingForgot}
                  style={{
                    padding: '8px 18px',
                    borderRadius: '8px',
                    backgroundColor: '#0284c7',
                    color: '#ffffff',
                    fontWeight: 700,
                    fontSize: '13px',
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: '6px'
                  }}
                >
                  {isSubmittingForgot ? <Loader2 size={15} className="spin-icon" /> : null}
                  <span>Gửi liên kết</span>
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
      {/* Resend Email Verification Modal */}
      {showResendVerificationModal && (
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
              maxWidth: '420px',
              width: '100%',
              padding: '24px',
              boxShadow: '0 20px 40px rgba(0,0,0,0.25)'
            }}
          >
            <h3 style={{ fontSize: '17px', fontWeight: 800, color: '#0f172a', marginBottom: '8px' }}>
              Gửi lại Email xác thực tài khoản
            </h3>
            <p style={{ fontSize: '13px', color: '#64748b', marginBottom: '16px', lineHeight: 1.45 }}>
              Nếu bạn chưa nhận được email kích hoạt hoặc liên kết đã hết hạn, vui lòng nhập email để nhận liên kết mới.
            </p>

            {resendVerificationResult && (
              <div
                style={{
                  padding: '12px',
                  borderRadius: '10px',
                  backgroundColor: resendVerificationResult.success ? '#ecfdf5' : '#fef2f2',
                  border: `1px solid ${resendVerificationResult.success ? '#a7f3d0' : '#fecaca'}`,
                  color: resendVerificationResult.success ? '#065f46' : '#b91c1c',
                  fontSize: '12.5px',
                  fontWeight: 600,
                  marginBottom: '16px'
                }}
              >
                {resendVerificationResult.message}
              </div>
            )}

            <form onSubmit={handleResendVerificationSubmit}>
              <div style={{ marginBottom: '18px' }}>
                <label style={{ display: 'block', fontSize: '12.5px', fontWeight: 700, color: '#334155', marginBottom: '6px' }}>
                  Email tài khoản
                </label>
                <input
                  type="email"
                  value={resendVerificationEmail}
                  onChange={e => setResendVerificationEmail(e.target.value)}
                  placeholder="name@ictu.edu.vn"
                  required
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
                  onClick={() => setShowResendVerificationModal(false)}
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
                  disabled={isSubmittingResendVerification}
                  style={{
                    padding: '8px 18px',
                    borderRadius: '8px',
                    backgroundColor: '#0284c7',
                    color: '#ffffff',
                    fontWeight: 700,
                    fontSize: '13px',
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: '6px',
                    cursor: isSubmittingResendVerification ? 'not-allowed' : 'pointer'
                  }}
                >
                  {isSubmittingResendVerification ? <Loader2 size={15} className="spin-icon" /> : null}
                  <span>Gửi thư xác thực</span>
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
};
