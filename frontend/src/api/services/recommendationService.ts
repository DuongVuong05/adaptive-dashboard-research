import { apiClient, isMockMode } from '../client';
import {
  GetRecommendationsResponseDto,
  RecommendationFeedbackDto,
  PreviewRecommendationRequestDto,
  PreviewRecommendationResponseDto,
  AcceptRecommendationResponseDto,
  SubmitExplanationFeedbackRequestDto,
  MyExplanationFeedbacksResponseDto,
  UserRole,
  DashboardMode
} from '../types/dtos';

export const recommendationService = {
  async getRecommendations(
    _role?: UserRole,
    _mode?: DashboardMode,
    algorithm = 'A3',
    refresh = false
  ): Promise<GetRecommendationsResponseDto> {
    if (!isMockMode()) {
      const q = `?algorithm=${encodeURIComponent(algorithm)}${refresh ? '&refresh=true' : ''}`;
      return await apiClient.get<GetRecommendationsResponseDto>(`/recommendations${q}`);
    }

    return {
      mode: 'D2',
      algorithm,
      recommendations: []
    };
  },

  async previewRecommendationLayout(
    request: PreviewRecommendationRequestDto
  ): Promise<PreviewRecommendationResponseDto> {
    return apiClient.post<PreviewRecommendationResponseDto>('/recommendations/preview', request);
  },

  async acceptRecommendation(
    recommendationId: string,
    interactionLatencyMs?: number,
    algorithm?: string,
    eventId?: string
  ): Promise<AcceptRecommendationResponseDto> {
    return apiClient.post<AcceptRecommendationResponseDto>(`/recommendations/${recommendationId}/accept`, {
      interactionLatencyMs,
      algorithm,
      eventId
    });
  },

  async rejectRecommendation(
    recommendationId: string,
    rejectionReason?: string,
    interactionLatencyMs?: number,
    eventId?: string
  ): Promise<any> {
    return apiClient.post(`/recommendations/${recommendationId}/reject`, {
      rejectionReason,
      interactionLatencyMs,
      eventId
    });
  },

  // Phase 4.4 (QD-3 Patch 6 FIX-04/05/06/15): 10-field Impression Telemetry API
  async recordImpressionEvent(payload: {
    eventId: string;
    experimentSessionId: string;
    dashboardCondition: 'D2_OFF' | 'D2_ON';
    canonicalBatchId: string;
    recommendationId: string;
    widgetCode: string;
    rank: number;
    visibilityRatio: number;
    visibleDurationMs: number;
    isResearchEligible: boolean;
    occurredAt: string;
  }): Promise<any> {
    return apiClient.post('/recommendations/impressions', payload);
  },

  // P7.1 Explanation Evaluation APIs
  async submitExplanationFeedback(request: SubmitExplanationFeedbackRequestDto): Promise<any> {
    return apiClient.post('/recommendation-feedbacks', request);
  },

  async getMyExplanationFeedbacks(sessionId?: string): Promise<MyExplanationFeedbacksResponseDto> {
    const q = sessionId ? `?sessionId=${encodeURIComponent(sessionId)}` : '';
    return apiClient.get<MyExplanationFeedbacksResponseDto>(`/recommendation-feedbacks/me${q}`);
  },

  async submitFeedback(dto: RecommendationFeedbackDto): Promise<void> {
    if (dto.action === 'ACCEPTED' || dto.action === 'THUMBS_UP') {
      await this.acceptRecommendation(dto.recommendationId);
    } else {
      await this.rejectRecommendation(dto.recommendationId);
    }
  }
};
