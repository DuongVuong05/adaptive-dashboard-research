/**
 * Standardized API Data Transfer Objects (DTOs)
 * Strict typing reflecting backend entities and API design specification.
 */

export type UserRole = 'LEADERSHIP' | 'LECTURER' | 'STUDENT' | 'ADMIN';
export type DashboardMode = 'D0' | 'D1' | 'D2';
export type ActionType =
  | 'VIEW'
  | 'CLICK'
  | 'FILTER'
  | 'SEARCH'
  | 'PIN'
  | 'HIDE'
  | 'MOVE'
  | 'RESIZE'
  | 'LIKE'
  | 'DISLIKE';

// ==========================================
// 1. Authentication DTOs
// ==========================================
export interface LoginRequestDto {
  usernameOrEmail: string;
  password: string;
  requestedRole?: UserRole;
}

export interface UserProfileDto {
  id: string;
  userName?: string;
  email: string;
  fullName: string;
  department?: string;
  activeRole: UserRole;
  roles: UserRole[];
  researchConsent: boolean;
  participantCode?: string;
}

export interface LoginResponseDto {
  requiresOtp?: boolean;
  challengeToken?: string;
  maskedEmail?: string;
  expiresInSeconds?: number;
  message?: string;
  token?: string;
  expiresAt?: string;
  user?: UserProfileDto;
}

export interface VerifyOtpRequestDto {
  challengeToken: string;
  otp: string;
}

export interface InvitationDetailsDto {
  valid: boolean;
  email: string;
  fullName: string;
  department?: string;
  role: string;
  expiresAt: string;
}

export interface AcceptInvitationRequestDto {
  token: string;
  password: string;
  confirmPassword: string;
}

export interface AccountDto {
  id: string;
  userName: string;
  email: string;
  fullName: string;
  department?: string;
  roles: string[];
  primaryRole: string;
  status: string;
  isActive: boolean;
  emailConfirmed: boolean;
  isDemoAccount: boolean;
  participantCode?: string;
  createdAt: string;
  invitedAt?: string;
  activatedAt?: string;
  hasPendingInvitation?: boolean;
}

export interface CreateMemberRequestDto {
  fullName: string;
  email: string;
  role: string;
  department?: string;
  userCode?: string;
  studentCode?: string;
}

export interface AccountsResponseDto {
  items: AccountDto[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
}

// ==========================================
// 2. Widget DTOs
// ==========================================
export interface WidgetDto {
  id: string;
  widgetId?: string;
  code: string;
  widgetCode?: string;
  title: string;
  widgetName?: string;
  description: string;
  category: string;
  defaultWidth: number;
  defaultHeight: number;
  minWidth: number;
  minHeight: number;
  componentName: string;
  isActive?: boolean;
  supportedRoles?: string[];
  isMandatoryForRole: boolean;
  isDefaultForRole?: boolean;
  rolePriorityOrder?: number;
}

// ==========================================
// 3. Layout DTOs
// ==========================================
export interface LayoutItemDto {
  widgetId: string;
  widgetCode: string;
  title?: string;
  description?: string;
  category?: string;
  posX: number;
  posY: number;
  width: number;
  height: number;
  minWidth?: number;
  minHeight?: number;
  isPinned: boolean;
  isVisible: boolean;
  displayOrder: number;
  isMandatory: boolean;
}

export interface DashboardLayoutDto {
  layoutId: string;
  role: UserRole;
  mode: DashboardMode;
  version: number;
  isLocked?: boolean;
  isDraggable?: boolean;
  isResizable?: boolean;
  canUndo?: boolean;
  undoneTriggerSource?: string;
  undoneRecommendationId?: string | null;
  previousDecisionAction?: string | null;
  profileFrozen?: boolean;
  items: LayoutItemDto[];
}

export interface SaveLayoutRequestDto {
  role?: UserRole;
  mode: DashboardMode;
  items: Array<{
    widgetId: string;
    widgetCode?: string;
    posX: number;
    posY: number;
    width: number;
    height: number;
    isPinned: boolean;
    isVisible: boolean;
    displayOrder: number;
  }>;
}

export interface SaveLayoutResponseDto {
  success: boolean;
  layoutId?: string;
  mode?: DashboardMode;
  version: number;
  canUndo?: boolean;
  savedAt: string;
  message?: string;
}

// ==========================================
// 4. Interaction Logging DTOs (Behavior Tracking)
// ==========================================
export interface LogInteractionRequestDto {
  widgetCode: string;
  actionType: ActionType;
  sessionId: string;
  clientSequence: number;
  occurredAt: string; // ISO 8601 client timestamp
  dwellTimeMs?: number;
  dashboardMode?: DashboardMode;
  experimentTaskId?: string;
  metadata?: Record<string, any>;
}

export interface LogInteractionBatchRequestDto {
  sessionId: string;
  events: LogInteractionRequestDto[];
}

export interface LogInteractionResponseDto {
  success: boolean;
  receivedAt: string;
  recordedCount: number;
}

// ==========================================
// 5. User Preferences DTOs
// ==========================================
export interface UserPreferenceDto {
  widgetId: string;
  widgetCode: string;
  widgetName?: string;
  rolePriorityOrder?: number;
  isMandatory?: boolean;
  roleScore?: number;
  implicitScore: number;
  implicitScoreNormalized?: number;
  explicitScore: number | null;
  explicitScoreNormalized?: number;
  preferenceScore: number;
  viewCount?: number;
  meaningfulInteractionCount?: number;
  lastInteractedAt: string | null;
}

export interface MyInteractionRecordDto {
  id: string;
  sequenceNumber: number;
  clientSequence?: number | null;
  sessionId: string;
  userId: string;
  roleCode: string;
  widgetId?: string | null;
  widgetCode: string;
  widgetName: string;
  actionType: string;
  dashboardMode: string;
  dwellTimeMs?: number | null;
  occurredAt: string;
  receivedAt: string;
}

export interface MyInteractionsResponseDto {
  totalCount: number;
  page: number;
  pageSize: number;
  summary: {
    totalEvents: number;
    totalDwellTimeMs: number;
    byActionType: { actionType: string; count: number }[];
  };
  items: MyInteractionRecordDto[];
}

export interface SubmitWidgetFeedbackRequestDto {
  widgetCode: string;
  feedback: 'LIKE' | 'DISLIKE';
  dashboardMode?: DashboardMode;
}

// ==========================================
// 6. Recommendation DTOs
// ==========================================
export type RecommendationAlgorithmCode =
  | 'A3'
  | 'A0'
  | 'A1'
  | 'A2'
  | 'POPULARITY'
  | 'RECENCY_AWARE'
  | 'WEIGHTED_RANKING';

export interface RecommendationItemDto {
  recommendationId: string;
  batchId?: string;
  widgetId?: string;
  widgetCode: string;
  widgetTitle: string;
  widgetCategory: string;
  rank?: number;
  score: number | null; // 0.0 to 1.0 (ranking probability; redacted to null in D2_OFF)
  roleScore?: number | null;
  implicitScore?: number | null;
  explicitScore?: number | null;
  matchPercentage: number | null; // e.g. 96% (redacted to null in D2_OFF)
  algorithm: RecommendationAlgorithmCode | string;
  modelName?: string;
  modelVersion?: string;
  status?: 'PENDING' | 'ACCEPTED' | 'REJECTED' | 'IGNORED';
  reason: string | null;
}

export interface GetRecommendationsResponseDto {
  batchId?: string;
  mode: DashboardMode;
  algorithm: string;
  modelName?: string;
  modelVersion?: string;
  showExplanations?: boolean;
  supportedAlgorithms?: string[];
  recommendations: RecommendationItemDto[];
}

export interface RecommendationFeedbackDto {
  recommendationId: string;
  action: 'ACCEPTED' | 'DISMISSED' | 'THUMBS_UP' | 'THUMBS_DOWN';
}

export interface LayoutWidgetChangeDto {
  widgetId: string;
  widgetCode: string;
  title: string;
  changeType: 'LOCKED_PINNED' | 'SHOWN' | 'PROMOTED' | 'REORDERED' | 'MANDATORY_KEPT' | 'UNCHANGED' | string;
  oldPosX: number;
  oldPosY: number;
  oldWidth: number;
  oldHeight: number;
  oldIsVisible: boolean;
  oldIsPinned: boolean;
  newPosX: number;
  newPosY: number;
  newWidth: number;
  newHeight: number;
  newIsVisible: boolean;
  newIsPinned: boolean;
  rank: number;
  score: number | null;
  summary: string;
}

export interface PreviewRecommendationRequestDto {
  algorithm?: string;
  recommendationId?: string;
}

export interface PreviewRecommendationResponseDto {
  success: boolean;
  isPreview: boolean;
  persisted: boolean;
  algorithm: string;
  modelName?: string;
  modelVersion?: string;
  showExplanations?: boolean;
  recommendationId?: string | null;
  targetWidgetCode?: string | null;
  currentVersion: number;
  proposedVersion: number;
  currentLayout: DashboardLayoutDto;
  proposedLayout: DashboardLayoutDto;
  changes: LayoutWidgetChangeDto[];
  message?: string;
}

export interface AcceptRecommendationResponseDto {
  success: boolean;
  recommendationId: string;
  batchId?: string;
  widgetId?: string;
  widgetCode?: string;
  status: 'ACCEPTED';
  algorithm?: string;
  respondedAt: string;
  layout?: DashboardLayoutDto;
  changes?: LayoutWidgetChangeDto[];
  message?: string;
}

// ==========================================
// 7. Experiment & P7 Evaluation DTOs
// ==========================================
export type ExperimentConditionCode = 'D0' | 'D1' | 'D2' | 'D2_OFF' | 'D2_ON';

export interface ExperimentSessionDto {
  sessionId: string;
  participantCode: string;
  assignedMode: ExperimentConditionCode;
  layoutMode?: DashboardMode;
  conditionOrder?: string;
  experimentPhase?: 'PILOT' | 'MAIN' | string;
  showExplanations?: boolean;
  algorithmVersion?: string;
  d2Stage?: 'LEARNING' | 'EVALUATION' | string;
  isProfileFrozen?: boolean;
  d2ExplanationOrder?: 'OFF_FIRST' | 'ON_FIRST' | string | null;
  controlledProtocolActive?: boolean;
  status?: string;
  startedAt: string;
  taskCode?: string;
  isCompleted: boolean;
}

export interface ExperimentConditionMetricDto {
  condition: string;
  taskResultCount: number;
  completedCount: number;
  successRatePercent: number | null;
  avgDurationMs: number | null;
  avgClickCount: number | null;
  surveyCount: number;
  avgSusScore: number | null;
  avgNasaTlxScore: number | null;
  avgTrustScore: number | null;
}

export interface ExperimentMetricsResponseDto {
  appliedPhaseFilter: string;
  totalRecords: number;
  totalSurveys: number;
  totalExplanationFeedbacks: number;
  results: {
    resultId: string;
    sessionId: string;
    participantCode: string;
    experimentPhase: string;
    showExplanations: boolean;
    condition: string;
    taskCode: string;
    taskTitle: string;
    durationMs: number;
    durationSeconds: number;
    clickCount: number;
    isCompleted: boolean;
    isSuccessful: boolean;
    susScore: number | null;
    nasaTlxScore: number | null;
    trustScore: number | null;
    recordedAt: string;
  }[];
  surveys: {
    surveyId: string;
    sessionId: string;
    participantCode: string;
    experimentPhase: string;
    showExplanations: boolean;
    evaluatedCondition: string;
    susScore: number;
    nasaTlxScore: number;
    trustScore: number;
    generalComment?: string | null;
    submittedAt: string;
  }[];
  explanationFeedbacks: {
    feedbackId: string;
    recommendationId: string;
    sessionId?: string | null;
    widgetCode: string;
    modelName: string;
    modelVersion: string;
    usefulnessScore: number;
    trustScore: number;
    comment?: string | null;
    evaluatedAt: string;
  }[];
  summary: {
    totalParticipants: number;
    totalSessions: number;
    completedSessions: number;
    completionRatePercent: number;
    pilotSessions: number;
    mainSessions: number;
    explanationEnabledSessions: number;
    explanationDisabledSessions: number;
    byCondition: ExperimentConditionMetricDto[];
    recommendationStats: {
      totalRecommendations: number;
      acceptedCount: number;
      rejectedCount: number;
      decisionAcceptanceRatePercent: number | null;
      byAlgorithm: {
        algorithmVersion: string;
        modelName: string;
        totalCount: number;
        acceptedCount: number;
        rejectedCount: number;
        decisionAcceptanceRatePercent: number | null;
        avgScore: number;
      }[];
    };
    interactionStats: {
      totalEvents: number;
      byActionType: { actionType: string; count: number }[];
      topWidgets: { widgetCode: string; widgetName: string; count: number }[];
    };
  };
}

export interface ExperimentTaskOptionDto {
  value: string;
  label: string;
}

export interface ExperimentTaskDto {
  id: string;
  taskCode: string;
  title: string;
  instruction: string;
  targetWidgetCode: string;
  targetWidgetName: string;
  expectedDurationSeconds: number;
  difficultyLevel: string;
  answerValidationType?: 'NONE' | 'MULTIPLE_CHOICE' | 'NUMERIC_EXACT' | 'NUMERIC_TOLERANCE' | 'TEXT_NORMALIZED' | string;
  answerOptions?: ExperimentTaskOptionDto[];
}

export interface CompleteExperimentTaskRequestDto {
  sessionId: string;
  taskCode: string;
  dashboardCondition?: ExperimentConditionCode;
  durationMs?: number;
  clickCount?: number;
  isCompleted?: boolean;
  isSuccessful?: boolean;
  submittedAnswer?: string;
  startedAt?: string;
  completionTimeSeconds?: number;
  errorCount?: number;
  susScore?: number;
}

// P7.1 Explanation Evaluation DTOs
export interface SubmitExplanationFeedbackRequestDto {
  recommendationId: string;
  sessionId?: string | null;
  usefulnessScore: number; // 1..5
  trustScore: number; // 1..5
  comment?: string;
  interactionLatencyMs?: number;
}

export interface ExplanationFeedbackItemDto {
  feedbackId: string;
  recommendationId: string;
  sessionId?: string | null;
  widgetId?: string;
  widgetCode: string;
  widgetTitle?: string;
  modelName?: string;
  modelVersion?: string;
  explanationText: string;
  feedbackAction: string;
  usefulnessScore: number;
  trustScore: number;
  comment?: string | null;
  createdAt: string;
  evaluatedAt: string;
}

export interface MyExplanationFeedbacksResponseDto {
  totalCount: number;
  averageUsefulnessScore: number;
  averageTrustScore: number;
  items: ExplanationFeedbackItemDto[];
}

// P7.2 Post-Experiment Survey DTOs (SUS + NASA-TLX + Trust Score)
export interface SusAnswersDto {
  q1: number | null;
  q2: number | null;
  q3: number | null;
  q4: number | null;
  q5: number | null;
  q6: number | null;
  q7: number | null;
  q8: number | null;
  q9: number | null;
  q10: number | null;
}

export interface NasaTlxAnswersDto {
  mentalDemand: number | null;
  physicalDemand: number | null;
  temporalDemand: number | null;
  performance: number | null;
  effort: number | null;
  frustration: number | null;
}

export interface TrustAnswersDto {
  q1: number | null;
  q2: number | null;
  q3: number | null;
  q4: number | null;
  q5: number | null;
}

export interface SubmitExperimentSurveyRequestDto {
  evaluatedCondition?: ExperimentConditionCode;
  sus: SusAnswersDto;
  nasaTlx: NasaTlxAnswersDto;
  trust: TrustAnswersDto;
  generalComment?: string;
}

export interface SubmitExperimentSurveyResponseDto {
  success: boolean;
  surveyId: string;
  sessionId: string;
  participantCode: string;
  evaluatedCondition: ExperimentConditionCode;
  susScore: number;
  nasaTlxScore: number;
  nasaScoringMethod: string;
  trustScore: number;
  satisfactionScore?: number | null;
  sessionStatus: string;
  submittedConditions?: ExperimentConditionCode[];
  remainingConditions?: ExperimentConditionCode[];
  submittedSurveyCount?: number;
  allConditionsSubmitted?: boolean;
  allTasksCompleted?: boolean;
  missingTasks?: string[];
  submittedAt: string;
  message?: string;
}

export interface ExperimentSurveyDetailDto {
  surveyId: string;
  sessionId: string;
  participantCode: string;
  evaluatedCondition: ExperimentConditionCode;
  sus: SusAnswersDto & { susScore: number };
  nasaTlx: NasaTlxAnswersDto & { scoringMethod: string; nasaTlxScore: number };
  trust: TrustAnswersDto & { trustScore: number };
  generalComment?: string | null;
  submittedAt: string;
  submittedConditions?: ExperimentConditionCode[];
  surveys?: ExperimentSurveyDetailDto[];
}

export interface CompletedTaskResultDto {
  taskCode: string;
  dashboardCondition: ExperimentConditionCode;
  isCompleted: boolean;
  isSuccessful: boolean;
  durationMs: number;
  recordedAt?: string;
}

export interface MySurveyStatusDto {
  hasSession: boolean;
  sessionId: string | null;
  participantCode: string;
  conditionOrder?: string | null;
  currentCondition: ExperimentConditionCode;
  layoutMode?: DashboardMode;
  requiredConditions?: ExperimentConditionCode[];
  experimentPhase?: 'PILOT' | 'MAIN' | string;
  showExplanations?: boolean;
  algorithmVersion?: string;
  d2Stage?: 'LEARNING' | 'EVALUATION' | string;
  isProfileFrozen?: boolean;
  profileFrozenAt?: string | null;
  // Phase 4.3B (Batch B2, ESC-04/M-5): D2 LEARNING phase clock (server-side)
  d2LearningStartedAt?: string | null;
  minLearningSeconds?: number;
  d2ExplanationOrder?: 'OFF_FIRST' | 'ON_FIRST' | string | null;
  controlledProtocolActive?: boolean;
  canAdvanceCondition?: boolean;
  nextCondition?: ExperimentConditionCode | null;
  sessionStatus: string;
  completedTaskCount: number;
  completedTaskResults?: CompletedTaskResultDto[];
  allTasksCompleted?: boolean;
  missingTasks?: string[];
  explanationFeedbackCount: number;
  hasSubmittedSurvey: boolean;
  submittedConditions?: ExperimentConditionCode[];
  remainingConditions?: ExperimentConditionCode[];
  submittedSurveyCount?: number;
  allConditionsSubmitted?: boolean;
  susScore?: number | null;
  nasaTlxScore?: number | null;
  trustScore?: number | null;
  submittedAt?: string | null;
}

export interface CompleteExperimentSessionResponseDto {
  success: boolean;
  sessionId: string;
  participantCode: string;
  status: string;
  completedAt?: string | null;
  completedTaskCount: number;
  submittedConditions: DashboardMode[];
  submittedSurveyCount: number;
  allConditionsSubmitted: boolean;
  allTasksCompleted: boolean;
  message?: string;
}

export interface ExperimentConflictDetailsDto {
  message?: string;
  sessionId?: string;
  sessionStatus?: string;
  hasRequiredTasks?: boolean;
  allTasksCompleted?: boolean;
  allConditionsSubmitted?: boolean;
  missingTasks?: string[];
  missingSurveyConditions?: DashboardMode[];
  submittedConditions?: DashboardMode[];
}
