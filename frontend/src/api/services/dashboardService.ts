import { apiClient, isMockMode } from '../client';
import { DashboardLayoutDto, DashboardMode, UserRole, SaveLayoutResponseDto } from '../types/dtos';

export const dashboardService = {
  async getDashboard(role: UserRole, mode: DashboardMode): Promise<DashboardLayoutDto> {
    if (!isMockMode()) {
      try {
        return await apiClient.get<DashboardLayoutDto>(`/dashboard?role=${role}&mode=${mode}`);
      } catch (err) {
        console.warn('[dashboardService] Backend /dashboard endpoint unavailable, falling back to mock', err);
      }
    }

    return {
      layoutId: `layout-${role.toLowerCase()}-${mode.toLowerCase()}`,
      role,
      mode,
      version: 1,
      items: [
        {
          widgetId: 'w-line-chart',
          widgetCode: role === 'LEADERSHIP' ? 'W_LEAD_SEMESTER_TREND' : role === 'LECTURER' ? 'W_LEC_COURSE_LINE' : 'W_STU_GPA_PROGRESS',
          posX: 0,
          posY: 1,
          width: 5,
          height: 3,
          isPinned: true,
          isVisible: true,
          displayOrder: 1,
          isMandatory: true
        },
        {
          widgetId: 'w-donut-chart',
          widgetCode: role === 'LEADERSHIP' ? 'W_LEAD_FACULTY_DONUT' : role === 'LECTURER' ? 'W_LEC_ATTENDANCE_DONUT' : 'W_STU_KNOWLEDGE_BLOCKS',
          posX: 5,
          posY: 1,
          width: 4,
          height: 3,
          isPinned: false,
          isVisible: true,
          displayOrder: 2,
          isMandatory: false
        },
        {
          widgetId: 'w-recommendation',
          widgetCode: 'W_REC_AI',
          posX: 9,
          posY: 1,
          width: 3,
          height: 3,
          isPinned: false,
          isVisible: true,
          displayOrder: 3,
          isMandatory: false
        }
      ]
    };
  },

  async resetLayout(role: UserRole): Promise<SaveLayoutResponseDto> {
    if (!isMockMode()) {
      try {
        return await apiClient.post<SaveLayoutResponseDto>('/dashboard/reset', { role });
      } catch (err) {
        console.warn('[dashboardService] Backend /dashboard/reset endpoint unavailable', err);
      }
    }

    return {
      success: true,
      version: 1,
      savedAt: new Date().toISOString(),
      message: 'Đã khôi phục bố cục mặc định thành công.'
    };
  }
};
