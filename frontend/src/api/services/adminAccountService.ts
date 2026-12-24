import { apiClient } from '../client';
import {
  AccountDto,
  AccountsResponseDto,
  CreateMemberRequestDto
} from '../types/dtos';

export interface GetAccountsFilterParams {
  search?: string;
  role?: string;
  status?: string;
  page?: number;
  pageSize?: number;
}

export const adminAccountService = {
  /**
   * 1. Tra cứu danh sách tài khoản toàn hệ thống.
   */
  async getAccounts(params?: GetAccountsFilterParams): Promise<AccountsResponseDto> {
    const query = new URLSearchParams();
    if (params?.search) query.append('search', params.search.trim());
    if (params?.role) query.append('role', params.role.trim());
    if (params?.status) query.append('status', params.status.trim());
    if (params?.page) query.append('page', params.page.toString());
    if (params?.pageSize) query.append('pageSize', params.pageSize.toString());

    const qs = query.toString();
    const endpoint = `/admin/accounts${qs ? `?${qs}` : ''}`;
    return await apiClient.get<AccountsResponseDto>(endpoint);
  },

  /**
   * 2. Tạo tài khoản thành viên mới và tự động gửi email thư mời kích hoạt.
   */
  async createMember(request: CreateMemberRequestDto): Promise<{ success: boolean; message: string; userId: string; email: string }> {
    return await apiClient.post('/admin/accounts', request);
  },

  /**
   * 3. Xem chi tiết thông tin một tài khoản.
   */
  async getAccountDetail(id: string): Promise<AccountDto> {
    return await apiClient.get<AccountDto>(`/admin/accounts/${id}`);
  },

  /**
   * 4. Chỉnh sửa thông tin cơ bản và vai trò của thành viên.
   */
  async updateMember(
    id: string,
    data: {
      fullName: string;
      department?: string;
      userName?: string;
      anonymizedSubjectCode?: string;
      role?: string;
    }
  ): Promise<{ success: boolean; message: string }> {
    return await apiClient.put(`/admin/accounts/${id}`, data);
  },

  /**
   * 4b. Xóa tài khoản thông minh (Hard Delete hoặc Soft Delete bảo toàn dữ liệu nghiên cứu).
   */
  async deleteAccount(id: string): Promise<{ success: boolean; deleteMode: string; message: string }> {
    return await apiClient.delete(`/admin/accounts/${id}`);
  },

  /**
   * 5. Khóa (LOCK) hoặc Mở khóa (UNLOCK) tài khoản.
   */
  async changeStatus(id: string, action: 'LOCK' | 'UNLOCK' | 'DEACTIVATE' | 'ACTIVATE'): Promise<{ success: boolean; status: string; message: string }> {
    return await apiClient.patch(`/admin/accounts/${id}/status`, { action });
  },

  /**
   * 6. Gửi lại email thư mời kích hoạt mới.
   */
  async resendInvitation(id: string): Promise<{ success: boolean; message: string; expiresAt: string }> {
    return await apiClient.post(`/admin/accounts/${id}/resend-invitation`);
  },

  /**
   * 7. Thu hồi lời mời chưa kích hoạt.
   */
  async revokeInvitation(id: string): Promise<{ success: boolean; message: string }> {
    return await apiClient.post(`/admin/accounts/${id}/revoke-invitation`);
  },

  /**
   * 8. Gửi email thử nghiệm để kiểm tra cấu hình SMTP Gmail.
   */
  async testEmail(targetEmail?: string): Promise<{ success: boolean; message: string }> {
    return await apiClient.post('/admin/accounts/test-email', { targetEmail });
  },

  /**
   * 9. Cấp phát idempotent dữ liệu học vụ thực nghiệm chuẩn cho tài khoản LECTURER / STUDENT thật.
   */
  async provisionParticipantData(userId: string): Promise<{ success: boolean; role?: string; message: string }> {
    return await apiClient.post('/experiments/admin/provision-participant-data', { userId });
  }
};
