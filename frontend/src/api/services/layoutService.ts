import { apiClient, isMockMode } from '../client';
import {
  SaveLayoutRequestDto,
  SaveLayoutResponseDto,
  DashboardLayoutDto,
  UserRole,
  DashboardMode
} from '../types/dtos';

export const layoutService = {
  async getLayout(_role: UserRole, mode: DashboardMode): Promise<DashboardLayoutDto | null> {
    if (!isMockMode()) {
      try {
        return await apiClient.get<DashboardLayoutDto>(`/dashboard/layout?mode=${mode}`);
      } catch (err) {
        console.warn('[layoutService] Backend /dashboard/layout unavailable', err);
      }
    }
    return null;
  },

  async saveLayout(request: SaveLayoutRequestDto): Promise<SaveLayoutResponseDto> {
    if (!isMockMode()) {
      return await apiClient.put<SaveLayoutResponseDto>('/dashboard/layout', request);
    }

    return {
      success: true,
      version: Date.now(),
      savedAt: new Date().toISOString(),
      message: 'Đã lưu bố cục giao diện nghiên cứu thành công.'
    };
  },

  async undoLayout(mode?: DashboardMode): Promise<DashboardLayoutDto> {
    const q = mode ? `?mode=${mode}` : '';
    return apiClient.post<DashboardLayoutDto>(`/dashboard/layout/undo${q}`, {});
  },

  async resetLayout(mode: DashboardMode = 'D1'): Promise<DashboardLayoutDto> {
    return apiClient.post<DashboardLayoutDto>(`/dashboard/reset?mode=${mode}`, {});
  }
};
