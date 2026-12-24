import { apiClient, isMockMode } from '../client';
import {
  LogInteractionRequestDto,
  LogInteractionBatchRequestDto,
  LogInteractionResponseDto,
  MyInteractionsResponseDto
} from '../types/dtos';

export const interactionService = {
  async logEvent(event: LogInteractionRequestDto): Promise<LogInteractionResponseDto> {
    if (!isMockMode()) {
      try {
        return await apiClient.post<LogInteractionResponseDto>('/interactions/events', event);
      } catch (err) {
        // ĐỢT A (A3): KHÔNG trả success giả khi backend ghi nhận thất bại — trả success=false
        // để phía gọi có thể retry và cảnh báo mất đồng bộ thay vì nuốt im lặng.
        console.warn('[interactionService] Backend /interactions/events ghi nhận thất bại', err);
        return {
          success: false,
          receivedAt: new Date().toISOString(),
          recordedCount: 0
        };
      }
    }

    return {
      success: true,
      receivedAt: new Date().toISOString(),
      recordedCount: 1
    };
  },

  async logBatch(batch: LogInteractionBatchRequestDto): Promise<LogInteractionResponseDto> {
    if (!isMockMode()) {
      try {
        return await apiClient.post<LogInteractionResponseDto>('/interactions/batch', batch);
      } catch (err) {
        console.warn('[interactionService] Backend /interactions/batch ghi nhận thất bại', err);
        return {
          success: false,
          receivedAt: new Date().toISOString(),
          recordedCount: 0
        };
      }
    }

    return {
      success: true,
      receivedAt: new Date().toISOString(),
      recordedCount: batch.events.length
    };
  },

  async getHistory(limit = 20): Promise<any[]> {
    if (!isMockMode()) {
      try {
        return await apiClient.get<any[]>(`/interactions/history?limit=${limit}`);
      } catch (err) {
        console.warn('[interactionService] Backend /interactions/history unavailable', err);
      }
    }

    return [];
  },

  async getMyInteractions(params?: {
    actionType?: string;
    widgetCode?: string;
    dashboardMode?: string;
    page?: number;
    pageSize?: number;
  }): Promise<MyInteractionsResponseDto> {
    const query = new URLSearchParams();
    if (params?.actionType) query.set('actionType', params.actionType);
    if (params?.widgetCode) query.set('widgetCode', params.widgetCode);
    if (params?.dashboardMode) query.set('dashboardMode', params.dashboardMode);
    if (params?.page) query.set('page', String(params.page));
    if (params?.pageSize) query.set('pageSize', String(params.pageSize));
    const qs = query.toString();
    return await apiClient.get<MyInteractionsResponseDto>(`/interactions/me${qs ? `?${qs}` : ''}`);
  }
};
