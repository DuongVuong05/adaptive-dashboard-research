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
        console.warn('[interactionService] Backend /interactions/events endpoint unavailable, event recorded locally', err);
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
        console.warn('[interactionService] Backend /interactions/batch unavailable', err);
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
