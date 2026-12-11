export type UserRole = 'LEADERSHIP' | 'LECTURER' | 'STUDENT';

export type DashboardMode = 'D0' | 'D1' | 'D2';

export type InteractionActionType =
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

export interface UserProfile {
  id: string;
  name: string;
  title: string;
  role: UserRole;
  roleLabel: string;
  department: string;
  avatarUrl: string;
}

export interface WidgetDefinition {
  id: string;
  code: string;
  title: string;
  subtitle?: string;
  category: 'Analytics' | 'Academic' | 'Schedule' | 'Notification' | 'Recommendation';
  allowedRoles: UserRole[];
  defaultGridSpan: {
    cols: number; // 1-12
    rows?: number;
  };
  isMandatoryForRole?: Partial<Record<UserRole, boolean>>;
  isDefaultForRole?: Partial<Record<UserRole, boolean>>;
}

export interface WidgetInstance {
  instanceId: string;
  widgetId: string;
  code: string;
  title: string;
  description?: string;
  category?: string;
  posX?: number;
  posY?: number;
  width?: number;
  height?: number;
  minWidth?: number;
  minHeight?: number;
  isMandatory?: boolean;
  isPinned: boolean;
  isVisible: boolean;
  gridSpan: number; // columns in 12-col grid
  order: number;
  lastFeedback?: 'LIKE' | 'DISLIKE';
}

export interface RecommendationItem {
  id: string;
  widgetId?: string;
  widgetCode: string;
  title: string;
  description?: string;
  explanation?: string;
  reason?: string;
  matchScore: number; // e.g. 96
  modelName?: 'HybridWeightedRanking' | 'RecencyAwareRanking' | 'RoleBased' | 'PopularityBased';
  source?: string;
  category: string;
}

export interface InteractionLogEvent {
  id: string;
  sequenceNumber: number;
  clientSequence: number;
  sessionId?: string;
  userId: string;
  role: UserRole;
  widgetCode?: string;
  actionType: InteractionActionType;
  occurredAt: string;
  dwellTimeMs?: number;
  dashboardMode: DashboardMode;
  metadata?: Record<string, unknown>;
}
