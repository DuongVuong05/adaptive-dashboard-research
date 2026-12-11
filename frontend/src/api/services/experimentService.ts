import { apiClient, getInMemoryAuthToken } from '../client';
import {
  ExperimentSessionDto,
  ExperimentTaskDto,
  CompleteExperimentTaskRequestDto,
  SubmitExperimentSurveyRequestDto,
  SubmitExperimentSurveyResponseDto,
  ExperimentSurveyDetailDto,
  MySurveyStatusDto,
  CompleteExperimentSessionResponseDto,
  MyExplanationFeedbacksResponseDto,
  ExperimentMetricsResponseDto,
  ExperimentConditionCode
} from '../types/dtos';

const API_BASE = (import.meta.env.VITE_API_BASE_URL || 'http://localhost:5000/api').replace(/\/$/, '');

export const experimentService = {
  async startSession(
    participantCode?: string,
    initialCondition?: ExperimentConditionCode,
    options?: {
      experimentPhase?: 'PILOT' | 'MAIN';
      showExplanations?: boolean;
      conditionOrder?: string;
      allowCoordinatorOverride?: boolean;
    }
  ): Promise<ExperimentSessionDto> {
    return await apiClient.post<ExperimentSessionDto>('/experiments/sessions', {
      participantCode,
      initialCondition,
      conditionOrder: options?.conditionOrder,
      experimentPhase: options?.experimentPhase,
      showExplanations: options?.showExplanations,
      allowCoordinatorOverride: options?.allowCoordinatorOverride ?? false
    });
  },

  async freezeD2Profile(sessionId: string): Promise<any> {
    return await apiClient.post(
      `/experiments/sessions/${encodeURIComponent(sessionId)}/d2-stage/freeze`,
      {}
    );
  },

  async advanceCondition(sessionId: string): Promise<any> {
    return await apiClient.post(
      `/experiments/sessions/${encodeURIComponent(sessionId)}/advance-condition`,
      {}
    );
  },

  async getTasks(condition?: ExperimentConditionCode): Promise<ExperimentTaskDto[]> {
    const query = condition ? `?condition=${encodeURIComponent(condition)}` : '';
    return await apiClient.get<ExperimentTaskDto[]>(`/experiments/tasks${query}`);
  },

  async startTask(
    sessionId: string,
    taskCode: string,
    dashboardCondition?: ExperimentConditionCode
  ): Promise<any> {
    return await apiClient.post(
      `/experiments/sessions/${encodeURIComponent(sessionId)}/tasks/${encodeURIComponent(taskCode)}/start`,
      { dashboardCondition }
    );
  },

  async completeTask(dto: CompleteExperimentTaskRequestDto): Promise<any> {
    return await apiClient.post('/experiments/results', dto);
  },

  async getMySurveyStatus(condition?: ExperimentConditionCode): Promise<MySurveyStatusDto> {
    const query = condition ? `?condition=${encodeURIComponent(condition)}` : '';
    return await apiClient.get<MySurveyStatusDto>(`/experiments/sessions/me/survey-status${query}`);
  },

  async submitSurvey(
    sessionId: string,
    request: SubmitExperimentSurveyRequestDto
  ): Promise<SubmitExperimentSurveyResponseDto> {
    return await apiClient.post<SubmitExperimentSurveyResponseDto>(
      `/experiments/sessions/${encodeURIComponent(sessionId)}/survey`,
      request
    );
  },

  async getSessionSurvey(sessionId: string, condition?: ExperimentConditionCode): Promise<ExperimentSurveyDetailDto> {
    const query = condition ? `?condition=${encodeURIComponent(condition)}` : '';
    return await apiClient.get<ExperimentSurveyDetailDto>(
      `/experiments/sessions/${encodeURIComponent(sessionId)}/survey${query}`
    );
  },

  async completeSession(sessionId: string): Promise<CompleteExperimentSessionResponseDto> {
    return await apiClient.post<CompleteExperimentSessionResponseDto>(
      `/experiments/sessions/${encodeURIComponent(sessionId)}/complete`,
      {}
    );
  },

  // Phase 4.3B (Pilot readiness): abort an IN_PROGRESS session (technical failure mid-run) so
  // the participant is never left stuck by the no-double-session rule (D-13a).
  async abortSession(sessionId: string): Promise<{ success: boolean; sessionStatus: string; message: string }> {
    return await apiClient.post<{ success: boolean; sessionStatus: string; message: string }>(
      `/experiments/sessions/${encodeURIComponent(sessionId)}/abort`,
      {}
    );
  },

  async getSessionRecommendationFeedbacks(sessionId: string): Promise<MyExplanationFeedbacksResponseDto> {
    return await apiClient.get<MyExplanationFeedbacksResponseDto>(
      `/experiments/sessions/${encodeURIComponent(sessionId)}/recommendation-feedbacks`
    );
  },

  async getMetrics(phase?: 'PILOT' | 'MAIN'): Promise<ExperimentMetricsResponseDto> {
    const query = new URLSearchParams({ format: 'json' });
    if (phase) query.set('phase', phase);
    return await apiClient.get<ExperimentMetricsResponseDto>(`/experiments/metrics?${query.toString()}`);
  },

  async downloadMetricsCsv(
    dataset: 'results' | 'surveys' | 'feedbacks' = 'results',
    phase?: 'PILOT' | 'MAIN'
  ): Promise<void> {
    const query = new URLSearchParams({ format: 'csv', dataset });
    if (phase) query.set('phase', phase);
    const token = getInMemoryAuthToken();
    const response = await fetch(`${API_BASE}/experiments/metrics?${query.toString()}`, {
      method: 'GET',
      credentials: 'include',
      headers: token ? { Authorization: `Bearer ${token}` } : {}
    });

    if (!response.ok) {
      throw new Error(`Không thể xuất file CSV (HTTP ${response.status}).`);
    }

    const blob = await response.blob();
    const url = window.URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `adaptive_${dataset}_${phase ? phase.toLowerCase() + '_' : ''}${Date.now()}.csv`;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    window.URL.revokeObjectURL(url);
  }
};
