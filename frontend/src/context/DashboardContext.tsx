import React, { createContext, useContext, useState, useEffect, ReactNode, useCallback, useRef, useMemo } from 'react';
import { UserRole, DashboardMode, UserProfile, InteractionLogEvent, InteractionActionType, WidgetInstance } from '../types';
import { USER_PROFILES, ALL_WIDGET_DEFINITIONS, CANONICAL_WIDGET_TITLES, CANONICAL_WIDGET_DESCRIPTIONS } from '../mock/data';
import {
  interactionService,
  layoutService,
  widgetService,
  preferenceService,
  recommendationService,
  experimentService,
  isMockMode,
  LogInteractionRequestDto,
  ActionType,
  LayoutItemDto,
  DashboardLayoutDto,
  PreviewRecommendationResponseDto
} from '../api';
import { useAuth } from './AuthContext';

export interface GridPositionUpdate {
  widgetCode: string;
  posX: number;
  posY: number;
  width: number;
  height: number;
}

interface DashboardContextType {
  currentRole: UserRole;
  setCurrentRole: (role: UserRole) => void;
  dashboardMode: DashboardMode;
  setDashboardMode: (mode: DashboardMode) => void;
  // Phase 4.3B (Batch B1, ESC-01): user-facing mode switch must go through this gate —
  // during a controlled session only the session's current condition is allowed.
  requestDashboardMode: (mode: DashboardMode) => boolean;
  experimentModeControlled: boolean;
  experimentSessionLayoutMode: DashboardMode | null;
  showExplanations: boolean;
  setShowExplanations: (show: boolean) => void;
  hasActiveExperimentSession: boolean;
  setHasActiveExperimentSession: (active: boolean) => void;
  activeExperimentSessionId: string | null;
  activeExperimentCondition: string | null;
  activeExperimentTaskId: string | null;
  setActiveExperimentTaskId: (taskId: string | null) => void;
  currentUser: UserProfile;
  widgets: WidgetInstance[];
  layoutVersion: number;
  canUndoLayout: boolean;
  recommendationSyncVersion: number;
  isLayoutLocked: boolean;
  isSidebarCollapsed: boolean;
  toggleSidebar: () => void;
  isMobileSidebarOpen: boolean;
  toggleMobileSidebar: () => void;
  activeMenu: string;
  setActiveMenu: (menu: string) => void;
  theme: 'light' | 'dark';
  toggleTheme: () => void;
  interactionLogs: InteractionLogEvent[];
  logInteraction: (
    actionType: InteractionActionType,
    widgetCode?: string,
    metadata?: Record<string, unknown>,
    explicitDwellTimeMs?: number
  ) => void;
  togglePinWidget: (code: string) => void;
  hideWidget: (code: string) => void;
  showWidget: (code: string) => void;
  addWidgetFromRecommendation: (code: string) => void;
  applyBackendLayoutResponse: (layout: DashboardLayoutDto) => void;
  // P6 Preview Mode state & actions
  isPreviewMode: boolean;
  previewState: PreviewRecommendationResponseDto | null;
  previewViewTab: 'PROPOSED' | 'CURRENT';
  setPreviewViewTab: (tab: 'PROPOSED' | 'CURRENT') => void;
  openRecommendationPreview: (algorithm: string, recommendationId?: string) => Promise<void>;
  acceptRecommendationAndApplyD2: (recommendationId: string, algorithm?: string) => Promise<void>;
  rejectRecommendationPreview: (recommendationId?: string, reason?: string) => Promise<void>;
  cancelRecommendationPreview: () => void;
  giveWidgetFeedback: (code: string, feedback: 'LIKE' | 'DISLIKE') => void;
  updateGridLayout: (updates: GridPositionUpdate[], autoSave?: boolean) => Promise<void>;
  saveCurrentLayout: () => Promise<void>;
  undoLayout: () => Promise<void>;
  resetLayout: () => void;
  searchQuery: string;
  setSearchQuery: (query: string) => void;
  isLoggerOpen: boolean;
  setIsLoggerOpen: (open: boolean) => void;
  isUsingMock: boolean;
  isLoading: boolean;
  errorMessage: string | null;
  telemetrySyncWarning: boolean;
}

// Phase 4.3B (Batch B1, ESC-01): map experiment condition codes to dashboard modes
// (D2_OFF / D2_ON / D2 all render as the D2 adaptive layout).
function toLayoutDashboardMode(cond: string | null | undefined): DashboardMode {
  const norm = (cond || '').trim().toUpperCase();
  if (norm === 'D0' || norm === 'D1') return norm as DashboardMode;
  return 'D2';
}

const DashboardContext = createContext<DashboardContextType | undefined>(undefined);

export const DashboardProvider: React.FC<{ children: ReactNode }> = ({ children }) => {
  const { user: authUser, isAuthenticated, authenticatedDashboardRole } = useAuth();

  // Strictly bind currentRole to the server-authenticated role
  const currentRole: UserRole = authenticatedDashboardRole;

  const setCurrentRole = useCallback((_requestedRole: UserRole) => {
    console.warn('[Security] Không cho phép tự ý thay đổi vai trò từ phía Client.');
  }, []);

  const [dashboardMode, setDashboardMode] = useState<DashboardMode>('D1');

  // Phase 4.3B (Batch B1, ESC-01): controlled-session mode lock state, synced from the server
  const [controlledProtocolActive, setControlledProtocolActive] = useState<boolean>(false);
  const [experimentSessionLayoutMode, setExperimentSessionLayoutMode] = useState<DashboardMode | null>(null);
  // Phase 4.3B (Batch B2, ESC-04/M-5): current D2 stage (server truth) for interaction labeling
  const [experimentD2Stage, setExperimentD2Stage] = useState<'LEARNING' | 'EVALUATION' | null>(null);
  const [showExplanations, setShowExplanations] = useState<boolean>(true);
  const [hasActiveExperimentSession, setHasActiveExperimentSession] = useState<boolean>(false);
  const [activeExperimentSessionId, setActiveExperimentSessionId] = useState<string | null>(null);
  const [activeExperimentCondition, setActiveExperimentCondition] = useState<string | null>(null);
  const [activeExperimentTaskId, setActiveExperimentTaskIdState] = useState<string | null>(null);
  const activeExperimentTaskIdRef = useRef<string | null>(null);
  const setActiveExperimentTaskId = useCallback((taskId: string | null) => {
    activeExperimentTaskIdRef.current = taskId;
    setActiveExperimentTaskIdState(taskId);
  }, []);
  const [isSidebarCollapsed, setIsSidebarCollapsed] = useState(false);
  const [isMobileSidebarOpen, setIsMobileSidebarOpen] = useState(false);
  const [activeMenu, setActiveMenu] = useState('Tổng quan');
  const [theme, setTheme] = useState<'light' | 'dark'>(() => {
    return (localStorage.getItem('adaptive_theme') as 'light' | 'dark') || 'light';
  });

  useEffect(() => {
    document.documentElement.setAttribute('data-theme', theme);
    localStorage.setItem('adaptive_theme', theme);
  }, [theme]);

  const toggleTheme = useCallback(() => {
    setTheme(prev => (prev === 'light' ? 'dark' : 'light'));
  }, []);

  useEffect(() => {
    setActiveMenu('Tổng quan');
  }, [currentRole]);

  // Synchronize ShowExplanations (RQ4) and active IN_PROGRESS session status from PostgreSQL.
  // Outside of an ExperimentSession, defaults to showExplanations=true and hasActiveExperimentSession=false.
  useEffect(() => {
    if (!isAuthenticated || isMockMode()) {
      setShowExplanations(true);
      setHasActiveExperimentSession(false);
      setControlledProtocolActive(false);
      setExperimentSessionLayoutMode(null);
      setExperimentD2Stage(null);
      return;
    }
    let cancelled = false;
    experimentService
      .getMySurveyStatus()
      .then(status => {
        if (cancelled) return;
        const isInProgress = Boolean(
          status.hasSession &&
          String(status.sessionStatus || '').toUpperCase() === 'IN_PROGRESS'
        );
        setHasActiveExperimentSession(isInProgress);
        setActiveExperimentSessionId(isInProgress && status.sessionId ? status.sessionId : null);
        setActiveExperimentCondition(isInProgress && status.currentCondition ? status.currentCondition : null);
        if (status.hasSession) {
          setShowExplanations(status.showExplanations !== false);
          // Phase 4.3B (Batch B1, ESC-01): mirror the server-controlled condition as the only
          // allowed dashboard mode while a controlled session is active.
          setControlledProtocolActive(Boolean(status.controlledProtocolActive));
          setExperimentSessionLayoutMode(
            isInProgress && status.controlledProtocolActive && status.currentCondition
              ? toLayoutDashboardMode(status.currentCondition)
              : null
          );
          // ĐỢT A (A5): đồng bộ dashboardMode từ điều kiện server hiện hành ngay sau khi tải lại
          // trang (F5) — tránh giao diện tạm rơi về D1 và mất nút Hoàn tác trong phiên D2_OFF/D2_ON.
          if (isInProgress && status.controlledProtocolActive && status.currentCondition) {
            setDashboardMode(toLayoutDashboardMode(status.currentCondition));
          }
          // Phase 4.3B (Batch B2, ESC-04/M-5): track the D2 stage for interaction labeling
          setExperimentD2Stage(
            status.d2Stage === 'LEARNING' || status.d2Stage === 'EVALUATION'
              ? status.d2Stage
              : null
          );
        } else {
          setShowExplanations(true);
          setControlledProtocolActive(false);
          setExperimentSessionLayoutMode(null);
          setExperimentD2Stage(null);
        }
      })
      .catch(() => {
        if (!cancelled) {
          setShowExplanations(true);
          setHasActiveExperimentSession(false);
          setActiveExperimentSessionId(null);
          setActiveExperimentCondition(null);
          setControlledProtocolActive(false);
          setExperimentSessionLayoutMode(null);
          setExperimentD2Stage(null);
        }
      });
    return () => {
      cancelled = true;
    };
  }, [isAuthenticated, currentRole, dashboardMode]);

  // Phase 4.3B (Batch B1, ESC-01): user-facing mode switch gate — during a controlled
  // IN_PROGRESS session only the server-assigned current condition is allowed.
  // Returns true when the switch was applied, false when blocked by the experiment.
  const requestDashboardMode = useCallback(
    (mode: DashboardMode): boolean => {
      if (
        hasActiveExperimentSession &&
        controlledProtocolActive &&
        experimentSessionLayoutMode !== null &&
        mode !== experimentSessionLayoutMode
      ) {
        console.warn(
          `[Experiment] Chế độ do thực nghiệm kiểm soát — chỉ cho phép điều kiện hiện hành của phiên (${experimentSessionLayoutMode}).`
        );
        return false;
      }
      setDashboardMode(mode);
      return true;
    },
    [hasActiveExperimentSession, controlledProtocolActive, experimentSessionLayoutMode]
  );

  const experimentModeControlled = hasActiveExperimentSession && controlledProtocolActive;

  const [interactionLogs, setInteractionLogs] = useState<InteractionLogEvent[]>([]);
  // ĐỢT A (A3): cờ cảnh báo mất đồng bộ telemetry (hiển thị thay vì nuốt im lặng).
  const [telemetrySyncWarning, setTelemetrySyncWarning] = useState<boolean>(false);
  const [widgets, setWidgets] = useState<WidgetInstance[]>([]);
  const [layoutVersion, setLayoutVersion] = useState<number>(1);
  const [canUndoLayout, setCanUndoLayout] = useState<boolean>(false);
  const [recommendationSyncVersion, setRecommendationSyncVersion] = useState<number>(0);
  const [isLayoutLocked, setIsLayoutLocked] = useState<boolean>(false);
  const [searchQuery, setSearchQuery] = useState('');
  const [isLoggerOpen, setIsLoggerOpen] = useState(false);
  const [isLoading, setIsLoading] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  // P6 Preview Mode state
  const [previewState, setPreviewState] = useState<PreviewRecommendationResponseDto | null>(null);
  const [previewViewTab, setPreviewViewTab] = useState<'PROPOSED' | 'CURRENT'>('PROPOSED');
  const isPreviewMode = Boolean(previewState);

  // Ref to skip re-fetching layout if we just applied an authoritative D2 layout from AcceptRecommendation
  const skipNextModeFetchRef = useRef<boolean>(false);

  const generateUuidV4 = (): string => {
    if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
      return crypto.randomUUID();
    }
    return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, c => {
      const r = (Math.random() * 16) | 0;
      const v = c === 'x' ? r : (r & 0x3) | 0x8;
      return v.toString(16);
    });
  };

  // BUG-P4-02 Fix: Use canonical UUID v4 for SessionId so Backend preserves exact session identity
  const sessionIdRef = useRef<string>(generateUuidV4());
  const clientSequenceRef = useRef<number>(1);
  const lastLoggedViewRef = useRef<string>('');

  // Phase 1.3 Fix: Per-widget DwellTimeMs tracker (capped at 5 min) so reading Widget A
  // is never falsely attributed to Widget B on the next click.
  const MAX_DWELL_MS = 300_000;
  const visibleSliceStartRef = useRef<number>(Date.now());
  const accumulatedVisibleMsRef = useRef<number>(0);
  const isTabVisibleRef = useRef<boolean>(typeof document !== 'undefined' ? !document.hidden : true);
  const lastTrackedWidgetRef = useRef<string | null>(null);

  const consumeActiveDwellTimeMs = useCallback((targetWidgetCode?: string): number => {
    const now = Date.now();
    let totalMs = accumulatedVisibleMsRef.current;
    if (isTabVisibleRef.current) {
      totalMs += Math.max(0, now - visibleSliceStartRef.current);
    }
    accumulatedVisibleMsRef.current = 0;
    visibleSliceStartRef.current = now;

    const normalizedTarget = targetWidgetCode || 'DASHBOARD_CONTAINER';
    const prevWidget = lastTrackedWidgetRef.current;
    lastTrackedWidgetRef.current = normalizedTarget;

    // Only attribute accumulated dwell time if continuing on the same widget or container;
    // switching to a different widget starts a fresh dwell window (0ms on initial click).
    if (prevWidget && prevWidget !== normalizedTarget && normalizedTarget !== 'DASHBOARD_CONTAINER') {
      return 0;
    }

    return Math.min(MAX_DWELL_MS, Math.round(totalMs));
  }, []);

  useEffect(() => {
    if (typeof document === 'undefined') return;

    const handleVisibilityChange = () => {
      const now = Date.now();
      if (document.hidden) {
        if (isTabVisibleRef.current) {
          accumulatedVisibleMsRef.current += Math.max(0, now - visibleSliceStartRef.current);
          isTabVisibleRef.current = false;
        }
      } else {
        isTabVisibleRef.current = true;
        visibleSliceStartRef.current = now;
      }
    };

    document.addEventListener('visibilitychange', handleVisibilityChange);
    return () => {
      document.removeEventListener('visibilitychange', handleVisibilityChange);
    };
  }, []);

  const currentUser: UserProfile = useMemo(() => {
    const baseTemplate = USER_PROFILES[currentRole] || USER_PROFILES.LEADERSHIP;
    if (!authUser) {
      return baseTemplate;
    }

    const roleLabelMap: Record<UserRole, string> = {
      LEADERSHIP: authUser.activeRole === 'ADMIN' ? 'Quản trị / Lãnh đạo' : 'Lãnh đạo',
      LECTURER: 'Giảng viên',
      STUDENT: 'Sinh viên'
    };

    return {
      ...baseTemplate,
      id: authUser.id,
      name: authUser.fullName || baseTemplate.name,
      title: authUser.fullName || baseTemplate.title,
      role: currentRole,
      roleLabel: roleLabelMap[currentRole],
      department: authUser.department || baseTemplate.department
    };
  }, [authUser, currentRole]);

  const isUsingMock = isMockMode();

  // ĐỢT A (A3): gửi telemetry với retry nhẹ — không bao giờ coi thất bại là thành công.
  const sendInteractionWithRetry = useCallback(async (payload: LogInteractionRequestDto) => {
    for (let attempt = 1; attempt <= 2; attempt++) {
      const res = await interactionService.logEvent(payload).catch(() => null);
      if (res && res.success === true) {
        setTelemetrySyncWarning(false);
        return;
      }
      if (attempt < 2) {
        await new Promise(resolve => setTimeout(resolve, 400 * attempt));
      }
    }
    console.warn('[DashboardContext] Telemetry mất đồng bộ: không ghi nhận được sự kiện lên server sau 2 lần thử.');
    setTelemetrySyncWarning(true);
  }, []);

  const logInteraction = useCallback(
    (
      actionType: InteractionActionType,
      widgetCode?: string,
      metadata?: Record<string, unknown>,
      explicitDwellTimeMs?: number
    ) => {
      // ĐỢT A (A4): thông báo cho ExperimentModal về mọi tương tác thật trên Dashboard
      // (!isMetaAction && actionType !== 'VIEW') NGAY CẢ KHI consent tắt giữa phiên — sự kiện
      // chỉ cấp cho bộ đếm clickCount cục bộ của tác vụ (không ghi server), và ExperimentModal
      // chỉ đếm CLICK/FILTER/SEARCH theo DEC-02.
      const isMetaAction = Boolean(metadata && metadata.isMetaAction);
      if (
        typeof window !== 'undefined' &&
        !isMetaAction &&
        actionType !== 'VIEW' &&
        widgetCode &&
        widgetCode !== 'DASHBOARD_CONTAINER'
      ) {
        window.dispatchEvent(
          new CustomEvent('experiment:dashboard-interaction', {
            detail: { actionType, widgetCode }
          })
        );
      }

      // Phase 1.2 Ethics Tracking Gate: do not record telemetry without user ResearchConsent
      if (!isAuthenticated || !authUser?.researchConsent) {
        return;
      }

      const currentSeq = clientSequenceRef.current++;
      const occurredAt = new Date().toISOString();
      const computedDwellMs =
        explicitDwellTimeMs !== undefined
          ? Math.min(MAX_DWELL_MS, Math.max(0, Math.round(explicitDwellTimeMs)))
          : consumeActiveDwellTimeMs(widgetCode);

      const newEvent: InteractionLogEvent = {
        id: `evt-${Date.now()}-${Math.random().toString(36).substring(2, 7)}`,
        sequenceNumber: currentSeq,
        clientSequence: currentSeq,
        sessionId: sessionIdRef.current,
        userId: currentUser.id,
        role: currentRole,
        widgetCode,
        actionType,
        occurredAt,
        dwellTimeMs: computedDwellMs,
        dashboardMode,
        metadata
      };

      setInteractionLogs(prev => [newEvent, ...prev.slice(0, 99)]);

      const apiPayload: LogInteractionRequestDto = {
        widgetCode: widgetCode || 'DASHBOARD_CONTAINER',
        actionType: actionType as ActionType,
        sessionId: sessionIdRef.current,
        clientSequence: currentSeq,
        occurredAt,
        dwellTimeMs: computedDwellMs,
        dashboardMode,
        experimentTaskId: activeExperimentTaskIdRef.current || undefined,
        // Phase 4.3B (Batch B2, ESC-04/M-5): label interactions with the D2 stage (server
        // truth) so LEARNING behavior is separable from EVALUATION behavior during analysis.
        metadata: {
          ...(metadata ?? {}),
          ...(experimentD2Stage ? { d2Stage: experimentD2Stage } : {})
        }
      };

      // ĐỢT A (A3): retry nhẹ (tối đa 2 lần) + bật cảnh báo mất đồng bộ thay vì nuốt im lặng.
      void sendInteractionWithRetry(apiPayload);
    },
    [isAuthenticated, authUser?.researchConsent, currentRole, currentUser.id, dashboardMode, consumeActiveDwellTimeMs, experimentD2Stage, sendInteractionWithRetry]
  );

  const mapLayoutDtoToWidgets = useCallback(
    (items: LayoutItemDto[]): WidgetInstance[] => {
      return items.map((item, idx) => {
        const fallbackDef = ALL_WIDGET_DEFINITIONS.find(d => d.code === item.widgetCode);
        return {
          instanceId: `inst-${item.widgetCode}`,
          widgetId: item.widgetId,
          code: item.widgetCode,
          title: CANONICAL_WIDGET_TITLES[item.widgetCode] || item.title || fallbackDef?.title || item.widgetCode,
          description: CANONICAL_WIDGET_DESCRIPTIONS[item.widgetCode] || item.description || fallbackDef?.subtitle || '',
          category: item.category || fallbackDef?.category || 'Academic',
          posX: item.posX,
          posY: item.posY,
          width: item.width,
          height: item.height,
          minWidth: item.minWidth ?? 3,
          minHeight: item.minHeight ?? 2,
          isMandatory: item.isMandatory,
          isPinned: item.isPinned,
          isVisible: item.isVisible,
          gridSpan: item.width,
          order: item.displayOrder > 0 ? item.displayOrder : idx + 1
        };
      });
    },
    []
  );

  // BUG-P6-05 Fix: Synchronize widgets, layoutVersion, canUndoLayout, and mode directly from Backend's authoritative DashboardLayoutDto
  const applyBackendLayoutResponse = useCallback(
    (layoutDto: DashboardLayoutDto) => {
      if (!layoutDto || !layoutDto.items) {
        return;
      }

      const mapped = mapLayoutDtoToWidgets(layoutDto.items);
      setWidgets(mapped);
      setLayoutVersion(layoutDto.version || 1);
      setCanUndoLayout(Boolean(layoutDto.canUndo));
      setIsLayoutLocked(layoutDto.mode !== 'D2' || Boolean(layoutDto.isLocked));
      setPreviewState(null);

      if (layoutDto.mode && layoutDto.mode !== dashboardMode) {
        skipNextModeFetchRef.current = true;
        setDashboardMode(layoutDto.mode);
      }
    },
    [dashboardMode, mapLayoutDtoToWidgets]
  );

  const initRoleLayout = useCallback(async () => {
    setIsLoading(true);
    setErrorMessage(null);

    try {
      const [layoutDto, permittedWidgets] = await Promise.all([
        layoutService.getLayout(currentRole, dashboardMode),
        widgetService.getWidgetsForRole(currentRole)
      ]);

      if (layoutDto && layoutDto.items && layoutDto.items.length > 0) {
        const mapped = mapLayoutDtoToWidgets(layoutDto.items);
        setWidgets(mapped);
        setLayoutVersion(layoutDto.version || 1);
        setCanUndoLayout(Boolean(layoutDto.canUndo));
        setIsLayoutLocked(dashboardMode !== 'D2' || Boolean(layoutDto.isLocked));
        return;
      }

      if (permittedWidgets && permittedWidgets.length > 0) {
        let curX = 0;
        let curY = 0;
        const fromCatalog: WidgetInstance[] = permittedWidgets.map((w, idx) => {
          const width = w.defaultWidth || 6;
          const height = w.defaultHeight || 4;
          if (curX + width > 12) {
            curX = 0;
            curY += 4;
          }
          const inst: WidgetInstance = {
            instanceId: `inst-${w.code}`,
            widgetId: w.id,
            code: w.code,
            title: w.title,
            description: w.description,
            category: w.category,
            posX: curX,
            posY: curY,
            width,
            height,
            minWidth: w.minWidth || 3,
            minHeight: w.minHeight || 2,
            isMandatory: w.isMandatoryForRole,
            // GAP-P1-06: Consistent with backend GetLayout (IsPinned=false default, no auto-pinning)
            isPinned: false,
            isVisible: true,
            gridSpan: width,
            order: idx + 1
          };
          curX += width;
          return inst;
        });

        setWidgets(fromCatalog);
        setLayoutVersion(1);
        setCanUndoLayout(false);
        setIsLayoutLocked(dashboardMode !== 'D2');
        return;
      }

      // Offline fallback to local role definitions
      const roleDefs = ALL_WIDGET_DEFINITIONS.filter(def => def.allowedRoles.includes(currentRole));
      let curX = 0;
      let curY = 0;
      const fallbackInstances: WidgetInstance[] = roleDefs.map((def, idx) => {
        const width = def.defaultGridSpan.cols;
        const height = def.defaultGridSpan.rows ?? 4;
        if (curX + width > 12) {
          curX = 0;
          curY += 4;
        }
        const inst: WidgetInstance = {
          instanceId: `inst-${def.code}`,
          widgetId: def.id,
          code: def.code,
          title: def.title,
          description: def.subtitle,
          category: def.category,
          posX: curX,
          posY: curY,
          width,
          height,
          minWidth: 3,
          minHeight: 2,
          isMandatory: def.isMandatoryForRole?.[currentRole] ?? false,
          // GAP-P1-06: Consistent with backend GetLayout (IsPinned=false default, no auto-pinning)
          isPinned: false,
          isVisible: true,
          gridSpan: width,
          order: idx + 1
        };
        curX += width;
        return inst;
      });

      setWidgets(fallbackInstances);
      setLayoutVersion(1);
      setCanUndoLayout(false);
      setIsLayoutLocked(dashboardMode !== 'D2');
    } catch (err: unknown) {
      setErrorMessage(err instanceof Error ? err.message : 'Lỗi khi khởi tạo layout dashboard');
    } finally {
      setIsLoading(false);
    }
  }, [currentRole, dashboardMode, mapLayoutDtoToWidgets]);

  useEffect(() => {
    if (!isAuthenticated) {
      return;
    }

    if (skipNextModeFetchRef.current) {
      skipNextModeFetchRef.current = false;
    } else {
      setPreviewState(null);
      initRoleLayout();
    }

    const viewKey = `${currentRole}_${dashboardMode}`;
    if (lastLoggedViewRef.current !== viewKey) {
      lastLoggedViewRef.current = viewKey;
      // GAP-P1-06: Auto VIEW on role/mode change is a meta-UI container signal, not task interaction
      logInteraction('VIEW', undefined, {
        note: `Active role ${currentRole} under ${dashboardMode}`,
        isMetaAction: true
      });
    }
  }, [isAuthenticated, currentRole, dashboardMode, initRoleLayout, logInteraction]);

  const persistWidgetsToBackend = useCallback(
    async (itemsToSave: WidgetInstance[]) => {
      if (dashboardMode !== 'D2') {
        return;
      }

      try {
        const res = await layoutService.saveLayout({
          role: currentRole,
          mode: dashboardMode,
          items: itemsToSave.map((w, idx) => ({
            widgetId: w.widgetId,
            widgetCode: w.code,
            posX: w.posX ?? 0,
            posY: w.posY ?? idx * 3,
            width: w.width ?? w.gridSpan ?? 6,
            height: w.height ?? 4,
            isPinned: w.isPinned,
            isVisible: w.isVisible,
            displayOrder: idx + 1
          }))
        });

        if (res && res.version) {
          setLayoutVersion(res.version);
          setCanUndoLayout(res.canUndo ?? res.version > 1);
        }
      } catch (err) {
        console.debug('[DashboardContext] saveLayout handled:', err);
      }
    },
    [currentRole, dashboardMode]
  );

  // Phase 1.4 Fix: Keep a synchronous ref to latest widgets so React 19 batched updaters
  // never cause updateGridLayout to read an empty snapshot and silently drop auto-saves.
  const widgetsRef = useRef<WidgetInstance[]>(widgets);
  widgetsRef.current = widgets;

  const updateGridLayout = useCallback(
    async (updates: GridPositionUpdate[], autoSave = true) => {
      if (dashboardMode !== 'D2' || isPreviewMode) {
        return;
      }

      const updateMap = new Map(updates.map(u => [u.widgetCode, u]));
      const currentWidgets = widgetsRef.current;
      const nextWidgets = currentWidgets.map((w, idx) => {
        const u = updateMap.get(w.code);
        if (!u) return w;
        return {
          ...w,
          posX: u.posX,
          posY: u.posY,
          width: u.width,
          height: u.height,
          gridSpan: u.width,
          order: idx + 1
        };
      });

      widgetsRef.current = nextWidgets;
      setWidgets(nextWidgets);

      if (autoSave && nextWidgets.length > 0) {
        await persistWidgetsToBackend(nextWidgets);
      }
    },
    [dashboardMode, isPreviewMode, persistWidgetsToBackend]
  );

  const saveCurrentLayout = useCallback(async () => {
    await persistWidgetsToBackend(widgets);
  }, [persistWidgetsToBackend, widgets]);

  const undoLayout = useCallback(async () => {
    if (dashboardMode !== 'D2') {
      return;
    }

    try {
      setPreviewState(null);
      const restored = await layoutService.undoLayout(dashboardMode);
      if (restored && restored.items) {
        setWidgets(mapLayoutDtoToWidgets(restored.items));
        setLayoutVersion(restored.version || 1);
        setCanUndoLayout(Boolean(restored.canUndo));
        if (restored.undoneTriggerSource === 'AI_ADAPTATION') {
          setRecommendationSyncVersion(v => v + 1);
        }
        logInteraction('CLICK', undefined, {
          action: 'UNDO_LAYOUT',
          restoredVersion: restored.version,
          undoneTriggerSource: restored.undoneTriggerSource ?? 'USER_MANUAL',
          undoneRecommendationId: restored.undoneRecommendationId ?? null,
          previousDecisionAction: restored.previousDecisionAction ?? null,
          isMetaAction: true
        });
      }
    } catch (err) {
      console.debug('[DashboardContext] undoLayout handled:', err);
    }
  }, [dashboardMode, mapLayoutDtoToWidgets, logInteraction]);

  const togglePinWidget = (code: string) => {
    if (dashboardMode !== 'D2' || isPreviewMode) {
      return;
    }

    setWidgets(prev => {
      const nextWidgets = prev.map(w => {
        if (w.code === code) {
          const nextPinned = !w.isPinned;
          // GAP-P1-06: Unpin must NEVER be counted as a positive CLICK (+1.0 ImplicitScore) or Pin
          logInteraction(
            nextPinned ? 'PIN' : 'CLICK',
            code,
            nextPinned
              ? { isPinned: true }
              : { action: 'UNPIN_WIDGET', isPinned: false, isMetaAction: true }
          );
          return { ...w, isPinned: nextPinned };
        }
        return w;
      });

      persistWidgetsToBackend(nextWidgets);
      return nextWidgets;
    });
  };

  const hideWidget = (code: string) => {
    if (dashboardMode !== 'D2' || isPreviewMode) {
      return;
    }

    const target = widgets.find(w => w.code === code);
    if (target?.isMandatory) {
      alert(`Widget "${target.title || code}" là widget bắt buộc đối với vai trò ${currentUser.roleLabel}, không thể ẩn!`);
      return;
    }

    setWidgets(prev => {
      const nextWidgets = prev.map(w => (w.code === code ? { ...w, isVisible: false } : w));
      logInteraction('HIDE', code);
      persistWidgetsToBackend(nextWidgets);
      return nextWidgets;
    });
  };

  const showWidget = (code: string) => {
    if (dashboardMode !== 'D2' || isPreviewMode) {
      return;
    }

    setWidgets(prev => {
      const nextWidgets = prev.map(w => (w.code === code ? { ...w, isVisible: true } : w));
      logInteraction('CLICK', code, { action: 'SHOW_WIDGET' });
      persistWidgetsToBackend(nextWidgets);
      return nextWidgets;
    });
  };

  // BUG-P6-03 & BUG-P6-05 Fix: Preview Mode & Authoritative Accept/Reject Handlers
  const openRecommendationPreview = useCallback(
    async (algorithm: string, recommendationId?: string) => {
      try {
        const res = await recommendationService.previewRecommendationLayout({
          algorithm,
          recommendationId
        });

        if (res && res.proposedLayout) {
          setPreviewState(res);
          setPreviewViewTab('PROPOSED');
          logInteraction('VIEW', res.targetWidgetCode || 'W15', {
            action: 'PREVIEW_RECOMMENDATION_LAYOUT',
            algorithm: res.algorithm,
            recommendationId: res.recommendationId,
            isMetaAction: true
          });
        }
      } catch (err) {
        console.debug('[DashboardContext] openRecommendationPreview handled:', err);
      }
    },
    [logInteraction]
  );

  const acceptRecommendationAndApplyD2 = useCallback(
    async (recommendationId: string, algorithm?: string) => {
      try {
        const res = await recommendationService.acceptRecommendation(recommendationId, undefined, algorithm);
        if (res && res.layout && res.layout.items) {
          applyBackendLayoutResponse(res.layout);
          logInteraction('CLICK', res.widgetCode || 'W15', {
            action: 'ACCEPT_RECOMMENDATION_D2',
            recommendationId,
            algorithm: res.algorithm || algorithm,
            newVersion: res.layout.version,
            isMetaAction: true
          });
        }
      } catch (err) {
        console.debug('[DashboardContext] acceptRecommendationAndApplyD2 handled:', err);
      }
    },
    [applyBackendLayoutResponse, logInteraction]
  );

  const rejectRecommendationPreview = useCallback(
    async (recommendationId?: string, reason = 'Người dùng từ chối khi xem trước bố cục D2') => {
      const targetRecId = recommendationId || previewState?.recommendationId || undefined;
      try {
        if (targetRecId) {
          await recommendationService.rejectRecommendation(targetRecId, reason);
        }
        logInteraction('CLICK', previewState?.targetWidgetCode || 'W15', {
          action: 'REJECT_RECOMMENDATION_PREVIEW',
          recommendationId: targetRecId,
          isMetaAction: true
        });
      } catch (err) {
        console.debug('[DashboardContext] rejectRecommendationPreview handled:', err);
      } finally {
        setPreviewState(null);
      }
    },
    [previewState, logInteraction]
  );

  const cancelRecommendationPreview = useCallback(() => {
    logInteraction('CLICK', previewState?.targetWidgetCode || 'W15', {
      action: 'CANCEL_RECOMMENDATION_PREVIEW',
      recommendationId: previewState?.recommendationId,
      isMetaAction: true
    });
    setPreviewState(null);
  }, [previewState, logInteraction]);

  const addWidgetFromRecommendation = useCallback(
    (code: string) => {
      setWidgets(prev => {
        const nextWidgets = prev.map(w => (w.code === code ? { ...w, isVisible: true } : w));
        persistWidgetsToBackend(nextWidgets);
        return nextWidgets;
      });

      logInteraction('CLICK', code, {
        action: 'ACCEPT_RECOMMENDATION',
        isMetaAction: true
      });
    },
    [persistWidgetsToBackend, logInteraction]
  );

  const giveWidgetFeedback = (code: string, feedback: 'LIKE' | 'DISLIKE') => {
    // DEC-01: Explicit personalization feedback is strictly locked in D0 and D1 modes
    if (dashboardMode !== 'D2') {
      return;
    }

    setWidgets(prev => prev.map(w => (w.code === code ? { ...w, lastFeedback: feedback } : w)));
    // Phase 4.1 (P1-13 / B-09): LIKE/DISLIKE is an explicit feedback signal only.
    // Do NOT also send logInteraction(feedback, code) to avoid double-counting in ImplicitScore.
    preferenceService
      .submitFeedback({
        widgetCode: code,
        feedback,
        dashboardMode
      })
      .catch(err => console.debug('[DashboardContext] submitFeedback handled:', err));
  };

  const resetLayout = useCallback(() => {
    if (dashboardMode !== 'D2') {
      return;
    }
    setPreviewState(null);
    logInteraction('CLICK', undefined, { action: 'RESET_LAYOUT', mode: dashboardMode, isMetaAction: true });

    layoutService
      .resetLayout(dashboardMode)
      .then(restored => {
        if (restored && restored.items) {
          setWidgets(mapLayoutDtoToWidgets(restored.items));
          setLayoutVersion(restored.version || 1);
          setCanUndoLayout(Boolean(restored.canUndo));
        } else {
          initRoleLayout();
        }
      })
      .catch(() => {
        initRoleLayout();
      });
  }, [dashboardMode, initRoleLayout, logInteraction, mapLayoutDtoToWidgets]);

  const toggleSidebar = () => setIsSidebarCollapsed(prev => !prev);
  const toggleMobileSidebar = () => setIsMobileSidebarOpen(prev => !prev);

  const displayedWidgets = useMemo(() => {
    if (!previewState) {
      return widgets;
    }
    const targetLayout =
      previewViewTab === 'PROPOSED' ? previewState.proposedLayout : previewState.currentLayout;
    return targetLayout?.items ? mapLayoutDtoToWidgets(targetLayout.items) : widgets;
  }, [previewState, previewViewTab, widgets, mapLayoutDtoToWidgets]);

  return (
    <DashboardContext.Provider
      value={{
        currentRole,
        setCurrentRole,
        dashboardMode,
        setDashboardMode,
        requestDashboardMode,
        experimentModeControlled,
        experimentSessionLayoutMode,
        showExplanations,
        setShowExplanations,
        hasActiveExperimentSession,
        setHasActiveExperimentSession,
        activeExperimentSessionId,
        activeExperimentCondition,
        activeExperimentTaskId,
        setActiveExperimentTaskId,
        currentUser,
        widgets: displayedWidgets,
        layoutVersion,
        canUndoLayout,
        recommendationSyncVersion,
        isLayoutLocked,
        isSidebarCollapsed,
        toggleSidebar,
        isMobileSidebarOpen,
        toggleMobileSidebar,
        activeMenu,
        setActiveMenu,
        theme,
        toggleTheme,
        interactionLogs,
        logInteraction,
        togglePinWidget,
        hideWidget,
        showWidget,
        addWidgetFromRecommendation,
        applyBackendLayoutResponse,
        isPreviewMode,
        previewState,
        previewViewTab,
        setPreviewViewTab,
        openRecommendationPreview,
        acceptRecommendationAndApplyD2,
        rejectRecommendationPreview,
        cancelRecommendationPreview,
        giveWidgetFeedback,
        updateGridLayout,
        saveCurrentLayout,
        undoLayout,
        resetLayout,
        searchQuery,
        setSearchQuery,
        isLoggerOpen,
        setIsLoggerOpen,
        isUsingMock,
        isLoading,
        errorMessage,
        telemetrySyncWarning
      }}
    >
      {children}
    </DashboardContext.Provider>
  );
};

export const useDashboard = () => {
  const context = useContext(DashboardContext);
  if (!context) {
    throw new Error('useDashboard must be used within a DashboardProvider');
  }
  return context;
};
