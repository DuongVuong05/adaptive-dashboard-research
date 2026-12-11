import React, { createContext, useContext, useState, useEffect, useCallback, useRef, ReactNode } from 'react';
import { authService, ApiError, setInMemoryAuthToken, UserProfileDto, UserRole, LoginResponseDto } from '../api';
import { UserRole as DashboardUserRole } from '../types';

interface AuthContextType {
  user: UserProfileDto | null;
  isAuthenticated: boolean;
  isInitializing: boolean;
  isLoading: boolean;
  error: string | null;
  sessionExpiredMessage: string | null;
  authenticatedDashboardRole: DashboardUserRole;
  login: (usernameOrEmail: string, password: string, requestedRole?: UserRole) => Promise<LoginResponseDto>;
  verifyOtp: (challengeToken: string, otp: string) => Promise<UserProfileDto | null>;
  resendOtp: (challengeToken: string) => Promise<{ expiresInSeconds: number; message: string }>;
  updateResearchConsent: (consent: boolean) => Promise<boolean>;
  logout: () => Promise<void>;
  clearError: () => void;
}

const AuthContext = createContext<AuthContextType | undefined>(undefined);

/**
 * Maps Backend Identity RoleCode ('LEADERSHIP' | 'LECTURER' | 'STUDENT' | 'ADMIN')
 * to the 3 business dashboard roles. Never trusts client storage.
 */
export const mapIdentityRoleToDashboardRole = (role?: string): DashboardUserRole => {
  const upper = (role || '').toUpperCase();
  if (upper === 'LECTURER') return 'LECTURER';
  if (upper === 'STUDENT') return 'STUDENT';
  return 'LEADERSHIP'; // LEADERSHIP or ADMIN maps to Leadership management view
};

export const AuthProvider: React.FC<{ children: ReactNode }> = ({ children }) => {
  const [user, setUser] = useState<UserProfileDto | null>(null);
  const [isInitializing, setIsInitializing] = useState<boolean>(true);
  const [isLoading, setIsLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const [sessionExpiredMessage, setSessionExpiredMessage] = useState<string | null>(null);
  const expiryTimerRef = useRef<number | null>(null);

  const clearExpiryTimer = useCallback(() => {
    if (expiryTimerRef.current !== null) {
      window.clearTimeout(expiryTimerRef.current);
      expiryTimerRef.current = null;
    }
  }, []);

  const scheduleTokenExpiry = useCallback(
    (expiresAtIso: string) => {
      clearExpiryTimer();
      const expiresAtMs = Date.parse(expiresAtIso);
      if (Number.isNaN(expiresAtMs)) return;

      const delayMs = expiresAtMs - Date.now();
      if (delayMs <= 0) {
        setInMemoryAuthToken(null);
        setUser(null);
        setSessionExpiredMessage('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.');
        return;
      }

      expiryTimerRef.current = window.setTimeout(() => {
        setInMemoryAuthToken(null);
        setUser(null);
        setSessionExpiredMessage('Phiên đăng nhập của bạn đã hết hạn. Vui lòng đăng nhập lại để tiếp tục.');
      }, Math.min(delayMs, 2147483647));
    },
    [clearExpiryTimer]
  );

  // Restore session on mount via HttpOnly cookie -> GET /api/auth/me
  useEffect(() => {
    let isMounted = true;

    const verifySession = async () => {
      try {
        const currentProfile = await authService.getCurrentUser();
        if (isMounted && currentProfile && currentProfile.id) {
          setUser(currentProfile);
        }
      } catch {
        if (isMounted) {
          setInMemoryAuthToken(null);
          setUser(null);
        }
      } finally {
        if (isMounted) {
          setIsInitializing(false);
        }
      }
    };

    verifySession();

    return () => {
      isMounted = false;
      clearExpiryTimer();
    };
  }, [clearExpiryTimer]);

  // Listen for 401 unauthorized or expired token events dispatched by apiClient
  useEffect(() => {
    const handleUnauthorized = (event: Event) => {
      clearExpiryTimer();
      setInMemoryAuthToken(null);
      setUser(null);
      const customEvt = event as CustomEvent<{ reason?: string }>;
      if (customEvt.detail?.reason === 'expired') {
        setSessionExpiredMessage('Token xác thực đã hết hạn. Vui lòng đăng nhập lại.');
      } else {
        setSessionExpiredMessage('Phiên làm việc đã kết thúc hoặc không hợp lệ. Vui lòng đăng nhập lại.');
      }
    };

    window.addEventListener('auth:unauthorized', handleUnauthorized);
    return () => {
      window.removeEventListener('auth:unauthorized', handleUnauthorized);
    };
  }, [clearExpiryTimer]);

  const login = useCallback(
    async (usernameOrEmail: string, password: string, requestedRole?: UserRole): Promise<LoginResponseDto> => {
      setIsLoading(true);
      setError(null);
      setSessionExpiredMessage(null);

      try {
        const response = await authService.login({
          usernameOrEmail,
          password,
          requestedRole
        });

        if (!response.requiresOtp) {
          setUser(response.user ?? null);
          if (response.expiresAt) {
            scheduleTokenExpiry(response.expiresAt);
          }
        }
        return response;
      } catch (err: unknown) {
        setUser(null);
        if (err instanceof ApiError) {
          setError(err.message);
        } else if (err instanceof Error) {
          setError(err.message);
        } else {
          setError('Đăng nhập thất bại. Vui lòng kiểm tra lại tài khoản và mật khẩu.');
        }
        throw err;
      } finally {
        setIsLoading(false);
      }
    },
    [scheduleTokenExpiry]
  );

  const verifyOtp = useCallback(
    async (challengeToken: string, otp: string): Promise<UserProfileDto | null> => {
      setIsLoading(true);
      setError(null);
      try {
        const response = await authService.verifyOtp(challengeToken, otp);
        setUser(response.user ?? null);
        if (response.expiresAt) {
          scheduleTokenExpiry(response.expiresAt);
        }
        return response.user ?? null;
      } catch (err: unknown) {
        setUser(null);
        if (err instanceof ApiError) {
          setError(err.message);
        } else if (err instanceof Error) {
          setError(err.message);
        } else {
          setError('Xác thực mã OTP thất bại. Vui lòng thử lại.');
        }
        throw err;
      } finally {
        setIsLoading(false);
      }
    },
    [scheduleTokenExpiry]
  );

  const resendOtp = useCallback(
    async (challengeToken: string): Promise<{ expiresInSeconds: number; message: string }> => {
      setIsLoading(true);
      setError(null);
      try {
        return await authService.resendOtp(challengeToken);
      } catch (err: unknown) {
        if (err instanceof ApiError) {
          setError(err.message);
        } else if (err instanceof Error) {
          setError(err.message);
        } else {
          setError('Gửi lại mã OTP thất bại.');
        }
        throw err;
      } finally {
        setIsLoading(false);
      }
    },
    []
  );

  const updateResearchConsent = useCallback(async (consent: boolean): Promise<boolean> => {
    const res = await authService.updateConsent(consent);
    setUser(prev =>
      prev
        ? {
            ...prev,
            researchConsent: res.researchConsent
          }
        : prev
    );
    return res.researchConsent;
  }, []);

  const logout = useCallback(async () => {
    setIsLoading(true);
    clearExpiryTimer();
    try {
      await authService.logout();
    } finally {
      setUser(null);
      setError(null);
      setIsLoading(false);
    }
  }, [clearExpiryTimer]);

  const clearError = useCallback(() => {
    setError(null);
    setSessionExpiredMessage(null);
  }, []);

  const authenticatedDashboardRole = mapIdentityRoleToDashboardRole(user?.activeRole);

  return (
    <AuthContext.Provider
      value={{
        user,
        isAuthenticated: Boolean(user && user.id),
        isInitializing,
        isLoading,
        error,
        sessionExpiredMessage,
        authenticatedDashboardRole,
        login,
        verifyOtp,
        resendOtp,
        updateResearchConsent,
        logout,
        clearError
      }}
    >
      {children}
    </AuthContext.Provider>
  );
};

export const useAuth = (): AuthContextType => {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error('useAuth must be used within an AuthProvider');
  }
  return context;
};
