import { apiClient, isMockMode } from '../client';
import { WidgetDto, UserRole } from '../types/dtos';

export const widgetService = {
  async getWidgetsForRole(_role?: UserRole): Promise<WidgetDto[]> {
    if (!isMockMode()) {
      try {
        return await apiClient.get<WidgetDto[]>('/dashboard/widgets');
      } catch (err) {
        console.warn('[widgetService] Backend /dashboard/widgets endpoint unavailable', err);
      }
    }
    return [];
  },

  async getWidgetCatalog(): Promise<WidgetDto[]> {
    return apiClient.get<WidgetDto[]>('/dashboard/widgets/catalog');
  }
};
