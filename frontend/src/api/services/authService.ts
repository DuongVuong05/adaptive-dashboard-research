import { apiClient, setInMemoryAuthToken } from '../client';
import {
  LoginRequestDto,
  LoginResponseDto,
  UserProfileDto,
  InvitationDetailsDto,
  AcceptInvitationRequestDto
} from '../types/dtos';

export interface VerifyOtpResultDto {
  success: boolean;
  token: string;
  expiresAt: string;
  user: UserProfileDto;
}

export const authService = {
  /**
   * Authenticates user against POST /api/auth/login.
   * If user is Admin, returns requiresOtp=true + challengeToken without JWT.
   */
  async login(request: LoginRequestDto): Promise<LoginResponseDto> {
    const response = await apiClient.post<LoginResponseDto>('/auth/login', {
      usernameOrEmail: request.usernameOrEmail.trim(),
      password: request.password,
      requestedRole: request.requestedRole
    });

    if (!response.requiresOtp && response.token && response.expiresAt) {
      setInMemoryAuthToken(response.token, response.expiresAt);
    }

    return response;
  },

  /**
   * Verifies 6-digit OTP code for Admin login.
   */
  async verifyOtp(challengeToken: string, otp: string): Promise<VerifyOtpResultDto> {
    const response = await apiClient.post<VerifyOtpResultDto>('/auth/verify-otp', {
      challengeToken: challengeToken.trim(),
      otp: otp.trim()
    });

    if (response.token && response.expiresAt) {
      setInMemoryAuthToken(response.token, response.expiresAt);
    }

    return response;
  },

  /**
   * Requests resending new OTP code to Admin email.
   */
  async resendOtp(challengeToken: string): Promise<{ success: boolean; expiresInSeconds: number; message: string }> {
    return await apiClient.post<{ success: boolean; expiresInSeconds: number; message: string }>('/auth/resend-otp', {
      challengeToken: challengeToken.trim()
    });
  },

  /**
   * Tra cứu thông tin thư mời trước khi thành viên thiết lập mật khẩu.
   */
  async getInvitationDetails(token: string): Promise<InvitationDetailsDto> {
    return await apiClient.get<InvitationDetailsDto>(`/auth/invitation-details?token=${encodeURIComponent(token.trim())}`);
  },

  /**
   * Thành viên thiết lập mật khẩu cá nhân và kích hoạt tài khoản.
   */
  async acceptInvitation(request: AcceptInvitationRequestDto): Promise<{ success: boolean; message: string }> {
    return await apiClient.post<{ success: boolean; message: string }>('/auth/accept-invitation', request);
  },

  /**
   * Yêu cầu gửi email liên kết đặt lại mật khẩu.
   */
  async forgotPassword(email: string): Promise<{ success: boolean; message: string }> {
    return await apiClient.post<{ success: boolean; message: string }>('/auth/forgot-password', { email: email.trim() });
  },

  /**
   * Đặt lại mật khẩu với token khôi phục.
   */
  async resetPassword(request: { token: string; newPassword: string; confirmPassword: string }): Promise<{ success: boolean; message: string }> {
    return await apiClient.post<{ success: boolean; message: string }>('/auth/reset-password', request);
  },

  /**
   * Gửi lại email xác thực/thư mời kích hoạt cho tài khoản chưa xác minh.
   */
  async resendVerification(email: string): Promise<{ success: boolean; message: string }> {
    return await apiClient.post<{ success: boolean; message: string }>('/auth/resend-verification', { email: email.trim() });
  },

  /**
   * Kiểm tra thông tin token xác thực email.
   */
  async verifyEmail(token: string): Promise<InvitationDetailsDto> {
    return await apiClient.get<InvitationDetailsDto>(`/auth/verify-email?token=${encodeURIComponent(token.trim())}`);
  },

  /**
   * Logs out current user via POST /api/auth/logout.
   */
  async logout(): Promise<void> {
    try {
      await apiClient.post('/auth/logout');
    } catch {
      // Proceed to clear local in-memory state even if network is unreachable
    } finally {
      setInMemoryAuthToken(null);
    }
  },

  /**
   * Restores or verifies current authenticated session via GET /api/auth/me.
   */
  async getCurrentUser(): Promise<UserProfileDto> {
    return await apiClient.get<UserProfileDto>('/auth/me');
  },

  /**
   * Updates user Informed Consent (opt-in / opt-out) via PUT /api/auth/consent.
   */
  async updateConsent(consent: boolean): Promise<{
    success: boolean;
    researchConsent: boolean;
    researchConsentAt?: string;
    message: string;
  }> {
    return await apiClient.put('/auth/consent', { consent });
  }
};
