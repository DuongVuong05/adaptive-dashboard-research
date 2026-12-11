import { apiClient, isMockMode } from '../client';
import { UserPreferenceDto, SubmitWidgetFeedbackRequestDto } from '../types/dtos';

export const preferenceService = {
  async getPreferences(): Promise<UserPreferenceDto[]> {
    if (!isMockMode()) {
      try {
        return await apiClient.get<UserPreferenceDto[]>('/preferences/me');
      } catch (err) {
        console.warn('[preferenceService] Backend /preferences/me unavailable', err);
      }
    }

    return [];
  },

  async submitFeedback(dto: SubmitWidgetFeedbackRequestDto): Promise<void> {
    if (!isMockMode()) {
      try {
        await apiClient.post(`/widgets/${encodeURIComponent(dto.widgetCode)}/feedback`, dto);
        return;
      } catch (err) {
        console.warn('[preferenceService] Backend /widgets/{code}/feedback unavailable', err);
      }
    }
  },

  async resetPreferences(): Promise<void> {
    if (!isMockMode()) {
      await apiClient.post('/preferences/reset', {});
    }
  }
};
