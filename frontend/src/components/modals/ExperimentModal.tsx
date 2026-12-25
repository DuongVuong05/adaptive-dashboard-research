import React, { useState, useEffect, useRef, useCallback, useMemo } from 'react';
import {
  X,
  Play,
  CheckCircle,
  Clock,
  Download,
  Award,
  ClipboardCheck,
  ShieldCheck,
  AlertCircle,
  Sparkles,
  PlusCircle
} from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';
import {
  experimentService,
  ApiError,
  DashboardMode,
  ExperimentConditionCode,
  ExperimentTaskDto,
  SusAnswersDto,
  NasaTlxAnswersDto,
  TrustAnswersDto,
  MySurveyStatusDto,
  ExperimentSurveyDetailDto,
  CompletedTaskResultDto,
  ExperimentConflictDetailsDto
} from '../../api';

const CONDITION_ORDER_PRESETS = [
  'D0->D1->D2_OFF->D2_ON',
  'D0->D2_OFF->D2_ON->D1',
  'D1->D0->D2_OFF->D2_ON',
  'D1->D2_OFF->D2_ON->D0',
  'D2_OFF->D2_ON->D0->D1',
  'D2_OFF->D2_ON->D1->D0',
  'D0->D1->D2_ON->D2_OFF',
  'D0->D2_ON->D2_OFF->D1',
  'D1->D0->D2_ON->D2_OFF',
  'D1->D2_ON->D2_OFF->D0',
  'D2_ON->D2_OFF->D0->D1',
  'D2_ON->D2_OFF->D1->D0',
  'D0->D1->D2'
] as const;

function toLayoutDashboardMode(cond: ExperimentConditionCode): DashboardMode {
  if (cond === 'D0' || cond === 'D1') return cond;
  return 'D2';
}

function isD2Condition(cond: ExperimentConditionCode): boolean {
  return cond === 'D2' || cond === 'D2_OFF' || cond === 'D2_ON';
}

function parseConditionOrder(rawOrder?: string | null): ExperimentConditionCode[] {
  if (!rawOrder || !rawOrder.trim()) {
    return ['D0', 'D1', 'D2'];
  }
  const tokens = rawOrder
    .split(/->|,|\s+/)
    .map(t => t.trim().toUpperCase())
    .filter(
      (t): t is ExperimentConditionCode =>
        t === 'D0' || t === 'D1' || t === 'D2' || t === 'D2_OFF' || t === 'D2_ON'
    );

  const unique: ExperimentConditionCode[] = [];
  for (const t of tokens) {
    if (!unique.includes(t)) unique.push(t);
  }
  if (unique.length === 4 || unique.length === 3) {
    return unique;
  }
  return ['D0', 'D1', 'D2'];
}

interface ExperimentModalProps {
  isOpen: boolean;
  onClose: () => void;
}

const SUS_QUESTIONS: { key: keyof SusAnswersDto; index: number; text: string; isPositive: boolean }[] = [
  { key: 'q1', index: 1, text: '1. Tôi nghĩ rằng tôi sẽ muốn sử dụng hệ thống Dashboard này thường xuyên.', isPositive: true },
  { key: 'q2', index: 2, text: '2. Tôi thấy hệ thống Dashboard này phức tạp một cách không cần thiết.', isPositive: false },
  { key: 'q3', index: 3, text: '3. Tôi thấy hệ thống Dashboard này dễ sử dụng.', isPositive: true },
  { key: 'q4', index: 4, text: '4. Tôi nghĩ rằng tôi sẽ cần sự hỗ trợ của người có chuyên môn kỹ thuật để có thể sử dụng hệ thống này.', isPositive: false },
  { key: 'q5', index: 5, text: '5. Tôi nhận thấy các chức năng khác nhau trong hệ thống Dashboard được tích hợp rất tốt.', isPositive: true },
  { key: 'q6', index: 6, text: '6. Tôi nghĩ rằng có quá nhiều sự thiếu nhất quán trong hệ thống Dashboard này.', isPositive: false },
  { key: 'q7', index: 7, text: '7. Tôi hình dung rằng hầu hết mọi người sẽ học cách sử dụng hệ thống này rất nhanh.', isPositive: true },
  { key: 'q8', index: 8, text: '8. Tôi thấy hệ thống Dashboard này rất rườm rà và bất tiện khi sử dụng.', isPositive: false },
  { key: 'q9', index: 9, text: '9. Tôi cảm thấy rất tự tin khi sử dụng hệ thống Dashboard này.', isPositive: true },
  { key: 'q10', index: 10, text: '10. Tôi cần phải học rất nhiều thứ trước khi có thể bắt đầu làm việc với hệ thống này.', isPositive: false }
];

const NASA_TLX_DIMENSIONS: {
  key: keyof NasaTlxAnswersDto;
  title: string;
  subtitle: string;
  lowAnchor: string;
  highAnchor: string;
}[] = [
  {
    key: 'mentalDemand',
    title: '1. Yêu cầu trí lực (Mental Demand)',
    subtitle: 'Mức độ suy nghĩ, tính toán, ghi nhớ và tìm kiếm thông tin cần thiết khi làm việc trên Dashboard.',
    lowAnchor: '0 (Rất thấp)',
    highAnchor: '100 (Rất cao)'
  },
  {
    key: 'physicalDemand',
    title: '2. Yêu cầu thao tác (Physical Demand)',
    subtitle: 'Mức độ thao tác chuột, bàn phím, kéo-thả, cuộn trang trên giao diện Dashboard.',
    lowAnchor: '0 (Rất nhẹ nhàng)',
    highAnchor: '100 (Rất vất vả)'
  },
  {
    key: 'temporalDemand',
    title: '3. Áp lực thời gian (Temporal Demand)',
    subtitle: 'Mức độ áp lực về nhịp độ và thời gian khi thực hiện các tác vụ tra cứu/quản lý.',
    lowAnchor: '0 (Thong thả)',
    highAnchor: '100 (Rất gấp gáp)'
  },
  {
    key: 'performance',
    title: '4. Gánh nặng kết quả thực hiện (Own Performance Workload)',
    subtitle: 'Theo chuẩn NASA-TLX: 0 là hoàn thành xuất sắc như mong muốn (Perfect), 100 là chưa đạt yêu cầu (Failure).',
    lowAnchor: '0 (Hoàn thành tốt / Tải thấp)',
    highAnchor: '100 (Chưa tốt / Tải cao)'
  },
  {
    key: 'effort',
    title: '5. Mức độ nỗ lực (Effort)',
    subtitle: 'Mức độ cố gắng về tinh thần và thao tác bạn phải bỏ ra để đạt được kết quả công việc.',
    lowAnchor: '0 (Ít tốn sức)',
    highAnchor: '100 (Rất tốn sức)'
  },
  {
    key: 'frustration',
    title: '6. Mức độ căng thẳng / Bực bội (Frustration Level)',
    subtitle: 'Mức độ bối rối, khó chịu, căng thẳng so với sự thoải mái và hài lòng khi dùng hệ thống.',
    lowAnchor: '0 (Rất thoải mái)',
    highAnchor: '100 (Rất căng thẳng)'
  }
];

const TRUST_QUESTIONS: { key: keyof TrustAnswersDto; index: number; text: string }[] = [
  {
    key: 'q1',
    index: 1,
    text: '1. Các đề xuất sắp xếp và ưu tiên Widget của hệ thống phù hợp với vai trò và nhu cầu công việc của tôi.'
  },
  {
    key: 'q2',
    index: 2,
    text: '2. Lời giải thích (Explanation) đi kèm mỗi đề xuất giúp tôi hiểu rõ lý do vì sao Widget đó được ưu tiên.'
  },
  {
    key: 'q3',
    index: 3,
    text: '3. Cơ chế Xem trước bố cục (Preview Mode) và Giải thích giúp quá trình thích ứng D2 trở nên minh bạch.'
  },
  {
    key: 'q4',
    index: 4,
    text: '4. Tôi cảm thấy yên tâm vì luôn có quyền Chấp nhận, Từ chối, Ghim cố định hoặc Hoàn tác (Undo) các thay đổi.'
  },
  {
    key: 'q5',
    index: 5,
    text: '5. Nhìn chung, tôi tin tưởng vào hệ thống Dashboard thích ứng và sẵn sàng áp dụng các đề xuất trong thực tế.'
  }
];

export const ExperimentModal: React.FC<ExperimentModalProps> = ({ isOpen, onClose }) => {
  const {
    dashboardMode,
    setDashboardMode,
    setShowExplanations,
    setActiveExperimentTaskId,
    currentRole,
    logInteraction
  } = useDashboard();

  const [activeTab, setActiveTab] = useState<'TASKS' | 'SURVEY'>('TASKS');
  const [surveyStatus, setSurveyStatus] = useState<MySurveyStatusDto | null>(null);
  const [submittedSurveyDetail, setSubmittedSurveyDetail] = useState<ExperimentSurveyDetailDto | null>(null);
  const [tasks, setTasks] = useState<ExperimentTaskDto[]>([]);
  const [isLoadingSession, setIsLoadingSession] = useState<boolean>(false);
  const [sessionId, setSessionId] = useState<string | null>(null);
  const [participantCode, setParticipantCode] = useState<string>('SUBJ_USER');

  // Within-subject condition & research session configuration (Batch C: DEC-04 & DEC-05)
  const [selectedCondition, setSelectedCondition] = useState<ExperimentConditionCode>(dashboardMode);
  const [newSessionPhase, setNewSessionPhase] = useState<'PILOT' | 'MAIN'>('MAIN');
  const [newSessionOrder, setNewSessionOrder] = useState<string>('D0->D1->D2_OFF->D2_ON');
  const [newSessionShowExplanations, setNewSessionShowExplanations] = useState<boolean>(true);
  const [isCompletingSession, setIsCompletingSession] = useState<boolean>(false);
  const [isAdvancingCondition, setIsAdvancingCondition] = useState<boolean>(false);
  const [isFreezingProfile, setIsFreezingProfile] = useState<boolean>(false);
  const [isAbortingSession, setIsAbortingSession] = useState<boolean>(false);
  const [conflictDetails, setConflictDetails] = useState<ExperimentConflictDetailsDto | null>(null);

  // Task execution state
  const [activeTask, setActiveTask] = useState<ExperimentTaskDto | null>(null);
  const [isRunning, setIsRunning] = useState(false);
  const [elapsedMs, setElapsedMs] = useState(0);
  const [clickCount, setClickCount] = useState(0);
  const [taskNote, setTaskNote] = useState<string>('');
  const [isExporting, setIsExporting] = useState(false);

  // P7.2 Survey form state
  // ĐỢT A (A2): khởi tạo "chưa trả lời" (null) cho toàn bộ 21 mục — không có giá trị mặc định
  // ảo; người tham gia buộc phải trả lời đủ 21/21 mới được gửi khảo sát.
  const [susAnswers, setSusAnswers] = useState<SusAnswersDto>({
    q1: null,
    q2: null,
    q3: null,
    q4: null,
    q5: null,
    q6: null,
    q7: null,
    q8: null,
    q9: null,
    q10: null
  });

  const [nasaAnswers, setNasaAnswers] = useState<NasaTlxAnswersDto>({
    mentalDemand: null,
    physicalDemand: null,
    temporalDemand: null,
    performance: null,
    effort: null,
    frustration: null
  });

  const [trustAnswers, setTrustAnswers] = useState<TrustAnswersDto>({
    q1: null,
    q2: null,
    q3: null,
    q4: null,
    q5: null
  });

  const [generalComment, setGeneralComment] = useState<string>('');
  const [isConfirmingSubmit, setIsConfirmingSubmit] = useState<boolean>(false);
  const [isSubmittingSurvey, setIsSubmittingSurvey] = useState<boolean>(false);
  const [surveyError, setSurveyError] = useState<string | null>(null);
  const [surveySuccessMsg, setSurveySuccessMsg] = useState<string | null>(null);

  // ĐỢT A (A2): đưa toàn bộ khảo sát về trạng thái "chưa trả lời" (dùng khi mở điều kiện mới).
  const resetSurveyAnswers = () => {
    setSusAnswers({ q1: null, q2: null, q3: null, q4: null, q5: null, q6: null, q7: null, q8: null, q9: null, q10: null });
    setNasaAnswers({
      mentalDemand: null,
      physicalDemand: null,
      temporalDemand: null,
      performance: null,
      effort: null,
      frustration: null
    });
    setTrustAnswers({ q1: null, q2: null, q3: null, q4: null, q5: null });
    setGeneralComment('');
  };

  const timerRef = useRef<NodeJS.Timeout | null>(null);
  const startTimeRef = useRef<number>(0);

  const orderedConditions = useMemo<ExperimentConditionCode[]>(
    () =>
      surveyStatus?.requiredConditions && surveyStatus.requiredConditions.length > 0
        ? surveyStatus.requiredConditions
        : parseConditionOrder(surveyStatus?.conditionOrder),
    [surveyStatus?.requiredConditions, surveyStatus?.conditionOrder]
  );

  const submittedConditions = useMemo<ExperimentConditionCode[]>(
    () => (surveyStatus?.submittedConditions ?? []) as ExperimentConditionCode[],
    [surveyStatus?.submittedConditions]
  );

  const isControlledProtocol = Boolean(surveyStatus?.controlledProtocolActive);
  // Phase 4.3B (Batch B1, ESC-01/M-7): during controlled sessions, every experiment payload
  // (startTask / completeTask / survey) carries the SERVER's current condition — the
  // client-selected condition is never trusted. Outside controlled protocol, keep free choice.
  const effectiveCondition: ExperimentConditionCode =
    isControlledProtocol && surveyStatus?.currentCondition
      ? surveyStatus.currentCondition
      : selectedCondition;
  // Phase 4.4 (B5 / F3-08): LEADERSHIP participants follow the controlled protocol (only ADMIN is coordinator).
  const isCoordinatorRole = false;

  // Phase 4.3B (Batch B2, ESC-04/M-5): D2 LEARNING phase countdown. The server is the source of
  // truth for the gate — the UI only displays the stage and disables the freeze button until
  // MinLearningSeconds have elapsed since D2LearningStartedAt.
  const minLearningSeconds = surveyStatus?.minLearningSeconds ?? 180;
  const d2LearningStartedAtMs = surveyStatus?.d2LearningStartedAt
    ? new Date(surveyStatus.d2LearningStartedAt).getTime()
    : null;
  const isInD2LearningPhase = Boolean(
    isControlledProtocol &&
      isD2Condition(selectedCondition) &&
      surveyStatus?.d2Stage === 'LEARNING'
  );
  const isD2LearningTimeUp = Boolean(
    d2LearningStartedAtMs && Date.now() - d2LearningStartedAtMs >= minLearningSeconds * 1000
  );
  // Non-controlled (legacy/coordinator) sessions keep the pre-B2 behavior: freeze anytime at D2.
  const canFreezeNow = !isControlledProtocol || isD2LearningTimeUp;
  const [learningRemainingSeconds, setLearningRemainingSeconds] = useState<number>(0);

  useEffect(() => {
    if (!isInD2LearningPhase || !d2LearningStartedAtMs) {
      setLearningRemainingSeconds(0);
      return;
    }
    const compute = () => {
      const elapsedMs = Date.now() - d2LearningStartedAtMs;
      setLearningRemainingSeconds(Math.max(0, Math.ceil((minLearningSeconds * 1000 - elapsedMs) / 1000)));
    };
    compute();
    const timer = window.setInterval(compute, 1000);
    return () => window.clearInterval(timer);
  }, [isInD2LearningPhase, d2LearningStartedAtMs, minLearningSeconds]);

  const taskResultMap = useMemo(() => {
    const map: Record<string, CompletedTaskResultDto> = {};
    for (const r of surveyStatus?.completedTaskResults ?? []) {
      const key = `${r.taskCode}:${String(r.dashboardCondition).toUpperCase()}`;
      map[key] = r;
    }
    return map;
  }, [surveyStatus?.completedTaskResults]);

  const isSelectedConditionSurveySubmitted = submittedConditions.includes(selectedCondition);
  const sessionStatusValue = (surveyStatus?.sessionStatus || 'IN_PROGRESS').toUpperCase();
  const isSessionAborted = sessionStatusValue === 'ABORTED';
  const isSessionCompleted = sessionStatusValue === 'COMPLETED';
  const totalRequiredTaskSlots = tasks.length * orderedConditions.length;

  const loadSurveyDetailForCondition = useCallback(
    async (sid: string, cond: ExperimentConditionCode, submittedList: ExperimentConditionCode[]) => {
      if (!submittedList.includes(cond)) {
        setSubmittedSurveyDetail(null);
        return;
      }
      const detail = await experimentService.getSessionSurvey(sid, cond).catch(() => null);
      setSubmittedSurveyDetail(detail);
    },
    []
  );

  const loadExperimentData = useCallback(async () => {
    setIsLoadingSession(true);
    setSurveyError(null);
    setConflictDetails(null);
    try {
      // BUG-BG-02 fix: resolve active condition BEFORE fetching tasks so M1 condition-specific
      // task variants are never overwritten by an unconditioned getTasks() call.
      const statusDto = await experimentService.getMySurveyStatus();
      setParticipantCode(statusDto.participantCode || 'SUBJ_USER');

      if (statusDto.hasSession && statusDto.sessionId) {
        setSessionId(statusDto.sessionId);
        setSurveyStatus(statusDto);
        setShowExplanations(statusDto.showExplanations !== false);

        const condOrder =
          statusDto.requiredConditions && statusDto.requiredConditions.length > 0
            ? statusDto.requiredConditions
            : parseConditionOrder(statusDto.conditionOrder);
        const initialCond: ExperimentConditionCode = condOrder.includes(statusDto.currentCondition)
          ? statusDto.currentCondition
          : condOrder[0];
        setSelectedCondition(initialCond);
        setDashboardMode(toLayoutDashboardMode(initialCond));

        const [taskList] = await Promise.all([
          experimentService.getTasks(initialCond),
          loadSurveyDetailForCondition(
            statusDto.sessionId,
            initialCond,
            (statusDto.submittedConditions ?? []) as ExperimentConditionCode[]
          )
        ]);
        setTasks(taskList || []);
      } else {
        const newSession = await experimentService.startSession(statusDto.participantCode);
        setSessionId(newSession.sessionId);
        setParticipantCode(newSession.participantCode);
        const assignedCond = newSession.assignedMode || 'D0';
        setSelectedCondition(assignedCond);
        setDashboardMode(newSession.layoutMode || toLayoutDashboardMode(assignedCond));
        const [refreshedStatus, taskList] = await Promise.all([
          experimentService.getMySurveyStatus(),
          experimentService.getTasks(assignedCond)
        ]);
        setTasks(taskList || []);
        setSurveyStatus(refreshedStatus);
        setShowExplanations(refreshedStatus.showExplanations !== false);
        setSubmittedSurveyDetail(null);
      }
    } catch (err: unknown) {
      setSurveyError(err instanceof Error ? err.message : 'Không thể đồng bộ phiên thực nghiệm từ PostgreSQL.');
    } finally {
      setIsLoadingSession(false);
    }
  }, [loadSurveyDetailForCondition, setDashboardMode, setShowExplanations]);

  useEffect(() => {
    return () => {
      setActiveExperimentTaskId(null);
    };
  }, [setActiveExperimentTaskId]);

  useEffect(() => {
    if (isSessionCompleted || isSessionAborted) {
      setActiveExperimentTaskId(null);
    }
  }, [isSessionCompleted, isSessionAborted, setActiveExperimentTaskId]);

  useEffect(() => {
    if (isOpen) {
      loadExperimentData();
    }
  }, [isOpen, loadExperimentData]);

  // W2-Q1 (M1): Refresh condition-specific equivalent task instructions & options when condition changes
  useEffect(() => {
    if (!isOpen || !selectedCondition) return;
    let cancelled = false;
    experimentService
      .getTasks(selectedCondition)
      .then(list => {
        if (!cancelled && Array.isArray(list)) {
          setTasks(list);
        }
      })
      .catch(() => {});
    return () => {
      cancelled = true;
    };
  }, [isOpen, selectedCondition]);

  useEffect(() => {
    if (isRunning) {
      startTimeRef.current = Date.now() - elapsedMs;
      timerRef.current = setInterval(() => {
        setElapsedMs(Date.now() - startTimeRef.current);
      }, 50);
    } else if (timerRef.current) {
      clearInterval(timerRef.current);
    }
    return () => {
      if (timerRef.current) clearInterval(timerRef.current);
    };
  }, [isRunning, elapsedMs]);

  // Live preview of standard SUS (0..100), Raw NASA-TLX (0..100), and Trust Score (1..5)
  // ĐỢT A (A2): chỉ tính/hiển thị điểm khi phần tương ứng đã trả lời ĐỦ — nếu chưa đủ thì null.
  const previewScores = useMemo(() => {
    const susVals = [
      susAnswers.q1,
      susAnswers.q2,
      susAnswers.q3,
      susAnswers.q4,
      susAnswers.q5,
      susAnswers.q6,
      susAnswers.q7,
      susAnswers.q8,
      susAnswers.q9,
      susAnswers.q10
    ];
    const susComplete = susVals.every(v => v !== null);
    let susContrib = 0;
    susVals.forEach((v, idx) => {
      if (v !== null) {
        susContrib += (idx + 1) % 2 === 1 ? v - 1 : 5 - v;
      }
    });
    const susScore = susComplete ? Math.round(susContrib * 2.5 * 100) / 100 : null;

    const nasaVals = [
      nasaAnswers.mentalDemand,
      nasaAnswers.physicalDemand,
      nasaAnswers.temporalDemand,
      nasaAnswers.performance,
      nasaAnswers.effort,
      nasaAnswers.frustration
    ];
    const nasaComplete = nasaVals.every(v => v !== null);
    const nasaTlxScore = nasaComplete
      ? Math.round((nasaVals.reduce((a, b) => (a ?? 0) + (b ?? 0), 0) / 6.0) * 100) / 100
      : null;

    const trustVals = [
      trustAnswers.q1,
      trustAnswers.q2,
      trustAnswers.q3,
      trustAnswers.q4,
      trustAnswers.q5
    ];
    const trustComplete = trustVals.every(v => v !== null);
    const trustScore = trustComplete
      ? Math.round((trustVals.reduce((a, b) => (a ?? 0) + (b ?? 0), 0) / 5.0) * 100) / 100
      : null;

    return {
      susScore,
      nasaTlxScore,
      trustScore,
      susAnsweredCount: susVals.filter(v => v !== null).length,
      nasaAnsweredCount: nasaVals.filter(v => v !== null).length,
      trustAnsweredCount: trustVals.filter(v => v !== null).length,
      susComplete,
      nasaComplete,
      trustComplete
    };
  }, [susAnswers, nasaAnswers, trustAnswers]);

  // ĐỢT A (A2): chặn gửi khi chưa trả lời đủ 21/21 mục + liệt kê mục còn thiếu.
  const isSurveyComplete =
    previewScores.susComplete && previewScores.nasaComplete && previewScores.trustComplete;
  const surveyMissingItems = useMemo(() => {
    const missing: string[] = [];
    if (!previewScores.susComplete) {
      missing.push(`SUS (còn ${10 - previewScores.susAnsweredCount}/10 câu)`);
    }
    if (!previewScores.nasaComplete) {
      missing.push(`NASA-TLX (còn ${6 - previewScores.nasaAnsweredCount}/6 thang)`);
    }
    if (!previewScores.trustComplete) {
      missing.push(`Trust Score (còn ${5 - previewScores.trustAnsweredCount}/5 câu)`);
    }
    return missing;
  }, [previewScores]);

  // Phase 1.3 Fix (P0-7): MUST be declared before `if (!isOpen) return null;` to obey React Rules of Hooks
  // (avoids React Error #310 white-screen crash when toggling `isOpen` false -> true).
  useEffect(() => {
    if (!isOpen || !isRunning || !activeTask) {
      return;
    }

    // ĐỢT A (A4): chỉ đếm các hành động khai thác dữ liệu thật theo DEC-02
    // (CLICK / FILTER / SEARCH) — bỏ qua PIN/HIDE/MOVE/RESIZE để clickCount phản ánh
    // đúng chi phí thao tác của tác vụ.
    const handleDashboardInteraction = (event: Event) => {
      const detail = (event as CustomEvent<{ actionType?: string; widgetCode?: string }>)?.detail;
      const actionType = String(detail?.actionType ?? '').toUpperCase();
      if (actionType === 'CLICK' || actionType === 'FILTER' || actionType === 'SEARCH') {
        setClickCount(c => c + 1);
      }
    };

    window.addEventListener('experiment:dashboard-interaction', handleDashboardInteraction);
    return () => {
      window.removeEventListener('experiment:dashboard-interaction', handleDashboardInteraction);
    };
  }, [isOpen, isRunning, activeTask]);

  if (!isOpen) return null;

  const handleSelectCondition = async (cond: ExperimentConditionCode) => {
    if (isRunning) return;
    if (isControlledProtocol && cond !== surveyStatus?.currentCondition) {
      return;
    }
    setSelectedCondition(cond);
    setDashboardMode(toLayoutDashboardMode(cond));
    setSurveyError(null);
    setSurveySuccessMsg(null);
    setConflictDetails(null);
    setIsConfirmingSubmit(false);
    if (sessionId) {
      await loadSurveyDetailForCondition(sessionId, cond, submittedConditions);
    }
  };

  const handleFreezeD2Profile = async () => {
    if (!sessionId || isFreezingProfile) return;
    setIsFreezingProfile(true);
    setSurveyError(null);
    try {
      await experimentService.freezeD2Profile(sessionId);
      const refreshed = await experimentService.getMySurveyStatus();
      setSurveyStatus(refreshed);
      setShowExplanations(refreshed.showExplanations !== false);
      setSurveySuccessMsg('Đã khóa hồ sơ sở thích D2 (EVALUATION Phase). Bạn có thể bắt đầu thực hiện tác vụ đánh giá.');
    } catch (err: unknown) {
      setSurveyError(err instanceof Error ? err.message : 'Không thể khóa hồ sơ D2.');
    } finally {
      setIsFreezingProfile(false);
    }
  };

  const handleAdvanceCondition = async () => {
    if (!sessionId || isAdvancingCondition || isRunning) return;
    setIsAdvancingCondition(true);
    setSurveyError(null);
    setSurveySuccessMsg(null);
    setConflictDetails(null);
    try {
      const res = await experimentService.advanceCondition(sessionId);
      const refreshed = await experimentService.getMySurveyStatus();
      setSurveyStatus(refreshed);
      const nextCond = (res?.currentCondition || refreshed.currentCondition) as ExperimentConditionCode;
      setSelectedCondition(nextCond);
      setDashboardMode(res?.layoutMode || toLayoutDashboardMode(nextCond));
      setShowExplanations(refreshed.showExplanations !== false);
      setSubmittedSurveyDetail(null);
      setIsConfirmingSubmit(false);
      setActiveExperimentTaskId(null);
      // ĐỢT A (A2): reset toàn bộ 21 mục khảo sát về "chưa trả lời" cho điều kiện mới.
      resetSurveyAnswers();
      // ĐỢT A (A5): về tab TASKS để người tham gia không đứng nhầm ở tab Khảo sát.
      setActiveTab('TASKS');
      setSurveySuccessMsg(`Đã chuyển sang điều kiện kế tiếp: ${nextCond}.`);
    } catch (err: unknown) {
      setSurveyError(err instanceof Error ? err.message : 'Chưa thể chuyển sang điều kiện kế tiếp.');
    } finally {
      setIsAdvancingCondition(false);
    }
  };

  const handleStartNewSession = async () => {
    setIsLoadingSession(true);
    setSurveyError(null);
    setSurveySuccessMsg(null);
    setConflictDetails(null);
    try {
      const orderConditions = parseConditionOrder(newSessionOrder);
      const firstCondition = orderConditions[0];
      const newSess = isCoordinatorRole
        ? await experimentService.startSession(participantCode, firstCondition, {
            conditionOrder: newSessionOrder,
            experimentPhase: newSessionPhase,
            showExplanations: newSessionShowExplanations,
            allowCoordinatorOverride: true
          })
        : await experimentService.startSession(participantCode);
      setSessionId(newSess.sessionId);
      const assignedCond = newSess.assignedMode || firstCondition;
      setSelectedCondition(assignedCond);
      setDashboardMode(newSess.layoutMode || toLayoutDashboardMode(assignedCond));
      setSubmittedSurveyDetail(null);
      // ĐỢT A (A2): khảo sát của phiên mới bắt đầu ở trạng thái "chưa trả lời".
      resetSurveyAnswers();
      // ĐỢT A (A5): bắt đầu phiên mới ở tab TASKS.
      setActiveTab('TASKS');
      setIsConfirmingSubmit(false);
      setActiveTask(null);
      setActiveExperimentTaskId(null);
      setIsRunning(false);
      const refreshed = await experimentService.getMySurveyStatus();
      setSurveyStatus(refreshed);
      setShowExplanations(refreshed.showExplanations !== false);
    } catch (err: unknown) {
      setSurveyError(err instanceof Error ? err.message : 'Không thể khởi tạo phiên thực nghiệm mới.');
    } finally {
      setIsLoadingSession(false);
    }
  };

  const handleStartTask = async (task: ExperimentTaskDto) => {
    if (isSessionAborted || !sessionId) return;
    if (taskResultMap[`${task.taskCode}:${effectiveCondition}`]?.isCompleted) return;
    setSurveyError(null);
    setSurveySuccessMsg(null);
    setConflictDetails(null);
    try {
      await experimentService.startTask(sessionId, task.taskCode, effectiveCondition);
    } catch (err: unknown) {
      if (err instanceof ApiError && err.statusCode === 409) {
        setSurveyError('Tác vụ này đã được hoàn thành và khóa, không thể thực hiện lại.');
        return;
      }
    }
    setActiveTask(task);
    setActiveExperimentTaskId(task.id);
    setElapsedMs(0);
    // Phase 1.3 Fix: Start real dashboard widget clickCount at 0; increment only on actual dashboard interactions
    setClickCount(0);
    setTaskNote('');
    setIsRunning(true);
    logInteraction('CLICK', task.targetWidgetCode, {
      action: 'EXPERIMENT_TASK_START',
      taskCode: task.taskCode,
      dashboardMode: effectiveCondition,
      participantCode,
      sessionId,
      isMetaAction: true
    });
  };

  const handleCompleteActiveTask = async () => {
    if (!activeTask || !sessionId || isSessionAborted) return;

    const requiresAnswer =
      activeTask.answerValidationType && activeTask.answerValidationType !== 'NONE';
    if (requiresAnswer && !taskNote.trim()) {
      setSurveyError('Vui lòng nhập hoặc chọn đáp án trước khi nộp kết quả tác vụ.');
      return;
    }

    setIsRunning(false);
    setSurveyError(null);
    setConflictDetails(null);
    const finalDuration = Math.max(200, elapsedMs);

    try {
      await experimentService.completeTask({
        sessionId,
        taskCode: activeTask.taskCode,
        dashboardCondition: effectiveCondition,
        durationMs: finalDuration,
        clickCount: Math.max(0, clickCount),
        isCompleted: true,
        submittedAnswer: taskNote.trim() || undefined
      });

      const refreshed = await experimentService.getMySurveyStatus();
      setSurveyStatus(refreshed);
      setShowExplanations(refreshed.showExplanations !== false);
      // W2-Q2 = V1: Show non-spoiler confirmation (never reveal CorrectAnswer or spoil right/wrong during experiment)
      setSurveySuccessMsg(`Đã ghi nhận kết quả và khóa tác vụ ${activeTask.taskCode} (${effectiveCondition}).`);

      logInteraction('CLICK', activeTask.targetWidgetCode, {
        action: 'EXPERIMENT_TASK_COMPLETE',
        taskCode: activeTask.taskCode,
        durationMs: finalDuration,
        dashboardMode: effectiveCondition,
        sessionId,
        isMetaAction: true
      });
      setActiveTask(null);
      setActiveExperimentTaskId(null);
      setTaskNote('');
    } catch (err: unknown) {
      if (err instanceof ApiError && err.statusCode === 409) {
        setConflictDetails((err.details as ExperimentConflictDetailsDto) || null);
      }
      setSurveyError(err instanceof Error ? err.message : 'Lỗi khi lưu kết quả tác vụ thực nghiệm.');
    }
  };

  const handleSubmitSurvey = async () => {
    if (!sessionId || isSessionAborted || isSelectedConditionSurveySubmitted) return;
    // ĐỢT A (A2): chặn cứng việc gửi khảo sát chưa trả lời đủ 21/21 mục.
    if (!isSurveyComplete) {
      setSurveyError(
        `Chưa trả lời đủ khảo sát: ${surveyMissingItems.join(' • ')}. Vui lòng hoàn thành trước khi gửi.`
      );
      return;
    }

    setIsSubmittingSurvey(true);
    setSurveyError(null);
    setSurveySuccessMsg(null);
    setConflictDetails(null);

    try {
      const res = await experimentService.submitSurvey(sessionId, {
        evaluatedCondition: effectiveCondition,
        sus: susAnswers,
        nasaTlx: nasaAnswers,
        trust: trustAnswers,
        generalComment: generalComment.trim() || undefined
      });

      setSurveySuccessMsg(
        res.message ||
          `Đã lưu khảo sát điều kiện ${effectiveCondition}! SUS = ${res.susScore}/100 • NASA-TLX = ${res.nasaTlxScore}/100 • Trust = ${res.trustScore}/5.0`
      );
      setIsConfirmingSubmit(false);

      const [refreshedStatus, detail] = await Promise.all([
        experimentService.getMySurveyStatus(),
        experimentService.getSessionSurvey(sessionId, effectiveCondition).catch(() => null)
      ]);
      setSurveyStatus(refreshedStatus);
      setSubmittedSurveyDetail(detail);

      logInteraction('CLICK', 'EXPERIMENT_SURVEY_SUBMIT_P72', {
        sessionId,
        evaluatedCondition: effectiveCondition,
        susScore: res.susScore,
        nasaTlxScore: res.nasaTlxScore,
        trustScore: res.trustScore,
        isMetaAction: true
      });
    } catch (err: unknown) {
      if (err instanceof ApiError && err.statusCode === 409) {
        setConflictDetails((err.details as ExperimentConflictDetailsDto) || null);
      }
      setSurveyError(err instanceof Error ? err.message : 'Không thể lưu dữ liệu khảo sát. Vui lòng kiểm tra lại.');
    } finally {
      setIsSubmittingSurvey(false);
    }
  };

  const handleCompleteSession = async () => {
    if (!sessionId || isSessionAborted) return;
    setIsCompletingSession(true);
    setSurveyError(null);
    setSurveySuccessMsg(null);
    setConflictDetails(null);
    try {
      const res = await experimentService.completeSession(sessionId);
      setSurveySuccessMsg(res.message || 'Đã hoàn tất phiên thực nghiệm thành công.');
      const refreshed = await experimentService.getMySurveyStatus();
      setSurveyStatus(refreshed);
      setShowExplanations(refreshed.showExplanations !== false);
    } catch (err: unknown) {
      if (err instanceof ApiError && err.statusCode === 409) {
        setConflictDetails((err.details as ExperimentConflictDetailsDto) || null);
      }
      setSurveyError(err instanceof Error ? err.message : 'Phiên thực nghiệm chưa đủ điều kiện hoàn tất.');
    } finally {
      setIsCompletingSession(false);
    }
  };

  // Phase 4.3B (Pilot readiness): participants can abort an IN_PROGRESS session so D-13a
  // (no double IN_PROGRESS sessions) never leaves them stuck after a technical failure.
  const handleAbortSession = async () => {
    if (!sessionId || isSessionAborted || isSessionCompleted) return;
    if (!window.confirm(
      'Hủy phiên thực nghiệm hiện tại? Dữ liệu đã ghi của phiên được giữ lại, phiên sẽ chuyển trạng thái ABORTED và bạn có thể tạo phiên mới.')) {
      return;
    }
    setIsAbortingSession(true);
    setSurveyError(null);
    setSurveySuccessMsg(null);
    try {
      const res = await experimentService.abortSession(sessionId);
      setSurveySuccessMsg(res.message || 'Đã hủy phiên thực nghiệm.');
      const refreshed = await experimentService.getMySurveyStatus();
      setSurveyStatus(refreshed);
      setShowExplanations(refreshed.showExplanations !== false);
    } catch (err: unknown) {
      setSurveyError(err instanceof Error ? err.message : 'Không thể hủy phiên thực nghiệm.');
    } finally {
      setIsAbortingSession(false);
    }
  };

  const handleExportCsv = async () => {
    setIsExporting(true);
    try {
      await experimentService.downloadMetricsCsv('results');
    } catch (err) {
      console.debug('[ExperimentModal] CSV export handled:', err);
    } finally {
      setIsExporting(false);
    }
  };

  // Phase 1.3 Fix: When a timed task is running, dock into a non-blocking floating panel
  // at bottom-right so participants can freely view and interact with Dashboard widgets.
  if (isRunning && activeTask) {
    return (
      <div
        role="region"
        aria-label="Thanh tác vụ thực nghiệm đang đo"
        style={{
          position: 'fixed',
          bottom: 20,
          right: 20,
          width: '430px',
          maxWidth: 'calc(100vw - 32px)',
          maxHeight: '78vh',
          overflowY: 'auto',
          backgroundColor: '#ffffff',
          borderRadius: '14px',
          border: '2px solid #2563eb',
          boxShadow: '0 20px 45px rgba(15, 23, 42, 0.28)',
          zIndex: 9999,
          padding: '16px',
          color: '#0f172a'
        }}
      >
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '8px' }}>
          <span style={{ fontSize: '12px', fontWeight: 800, color: '#1d4ed8' }}>
            ⏱ Đang đo: {activeTask.taskCode} ({effectiveCondition})
          </span>
          <span style={{ fontSize: '12px', fontWeight: 700, color: '#0f172a' }}>
            {(elapsedMs / 1000).toFixed(1)}s • {clickCount} tương tác
          </span>
        </div>

        <div style={{ fontSize: '13.5px', fontWeight: 700, marginBottom: '4px' }}>{activeTask.title}</div>
        <div style={{ fontSize: '12px', color: '#475569', lineHeight: 1.45, marginBottom: '10px' }}>
          {activeTask.instruction}
        </div>

        {surveyError && (
          <div style={{ marginBottom: '8px', padding: '6px 10px', borderRadius: '8px', background: '#fef2f2', color: '#b91c1c', fontSize: '12px' }}>
            {surveyError}
          </div>
        )}

        {activeTask.answerValidationType === 'MULTIPLE_CHOICE' && activeTask.answerOptions && activeTask.answerOptions.length > 0 ? (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '6px', marginBottom: '10px' }}>
            {activeTask.answerOptions.map(opt => (
              <label
                key={opt.value}
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  gap: '8px',
                  padding: '6px 10px',
                  borderRadius: '8px',
                  border: taskNote === opt.value ? '1.5px solid #2563eb' : '1px solid #cbd5e1',
                  backgroundColor: taskNote === opt.value ? '#eff6ff' : '#ffffff',
                  fontSize: '12.5px',
                  cursor: 'pointer'
                }}
              >
                <input
                  type="radio"
                  name={`floating-task-answer-${activeTask.taskCode}`}
                  value={opt.value}
                  checked={taskNote === opt.value}
                  onChange={e => setTaskNote(e.target.value)}
                />
                <span>{opt.label}</span>
              </label>
            ))}
          </div>
        ) : (
          <input
            type="text"
            inputMode={
              activeTask.answerValidationType === 'NUMERIC_EXACT'
                ? 'numeric'
                : activeTask.answerValidationType === 'NUMERIC_TOLERANCE'
                ? 'decimal'
                : 'text'
            }
            value={taskNote}
            onChange={e => setTaskNote(e.target.value)}
            placeholder="Nhập đáp án quan sát được từ Widget..."
            style={{
              width: '100%',
              padding: '8px 10px',
              borderRadius: '8px',
              border: '1px solid #93c5fd',
              fontSize: '12.5px',
              marginBottom: '10px'
            }}
          />
        )}

        <div style={{ display: 'flex', gap: '8px' }}>
          <button
            type="button"
            onClick={handleCompleteActiveTask}
            style={{
              flex: 1,
              padding: '8px 12px',
              borderRadius: '8px',
              border: 'none',
              backgroundColor: '#16a34a',
              color: '#ffffff',
              fontWeight: 700,
              fontSize: '12.5px',
              cursor: 'pointer'
            }}
          >
            Nộp đáp án &amp; Dừng đo
          </button>
          <button
            type="button"
            onClick={() => {
              setIsRunning(false);
              setActiveTask(null);
              setActiveExperimentTaskId(null);
            }}
            style={{
              padding: '8px 12px',
              borderRadius: '8px',
              border: '1px solid #cbd5e1',
              backgroundColor: '#f8fafc',
              color: '#475569',
              fontWeight: 600,
              fontSize: '12.5px',
              cursor: 'pointer'
            }}
          >
            Hủy
          </button>
        </div>
      </div>
    );
  }

  return (
    <div
      style={{
        position: 'fixed',
        inset: 0,
        backgroundColor: 'rgba(15, 23, 42, 0.65)',
        backdropFilter: 'blur(4px)',
        zIndex: 9999,
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        padding: '16px'
      }}
    >
      <div
        className="ui-card"
        style={{
          width: '100%',
          maxWidth: '880px',
          maxHeight: '92vh',
          display: 'flex',
          flexDirection: 'column',
          backgroundColor: '#ffffff',
          borderRadius: '16px',
          overflow: 'hidden',
          boxShadow: '0 25px 50px -12px rgba(0, 0, 0, 0.25)'
        }}
      >
        {/* Header */}
        <div
          style={{
            padding: '18px 24px',
            borderBottom: '1px solid #e2e8f0',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'space-between',
            background: 'linear-gradient(135deg, #1e293b 0%, #0f172a 100%)',
            color: '#ffffff'
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: '12px' }}>
            <Award size={24} style={{ color: '#38bdf8' }} />
            <div>
              <h2 style={{ fontSize: '17px', fontWeight: 800, margin: 0 }}>
                Hệ thống Thực nghiệm & Khảo sát Đánh giá P7 (SUS • NASA-TLX • Trust Score)
              </h2>
              <p style={{ fontSize: '12px', color: '#94a3b8', margin: '3px 0 0 0' }}>
                Thu thập dữ liệu thực nghiệm kết nối trực tiếp PostgreSQL phục vụ kiểm định RQ3 & RQ4/H4
              </p>
            </div>
          </div>
          <button
            onClick={onClose}
            style={{
              background: 'none',
              border: 'none',
              color: '#94a3b8',
              cursor: 'pointer',
              padding: '6px',
              borderRadius: '8px'
            }}
          >
            <X size={20} />
          </button>
        </div>

        {/* Session Status & Mode Switcher Bar */}
        <div
          style={{
            padding: '12px 24px',
            backgroundColor: '#f8fafc',
            borderBottom: '1px solid #e2e8f0',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'space-between',
            flexWrap: 'wrap',
            gap: '12px'
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: '16px', flexWrap: 'wrap', fontSize: '12.5px' }}>
            <div>
              <span style={{ color: '#64748b' }}>Mã người tham gia: </span>
              <strong style={{ color: '#0f172a', fontFamily: 'monospace' }}>{participantCode}</strong>
            </div>
            <div>
              <span style={{ color: '#64748b' }}>Vai trò: </span>
              <strong style={{ color: '#2563eb' }}>{currentRole}</strong>
            </div>
            <div>
              <span style={{ color: '#64748b' }}>Điều kiện đang chọn: </span>
              <strong
                style={{
                  backgroundColor: isD2Condition(selectedCondition) ? '#10b981' : selectedCondition === 'D1' ? '#2563eb' : '#64748b',
                  color: '#ffffff',
                  padding: '2px 8px',
                  borderRadius: '6px',
                  fontSize: '11px'
                }}
              >
                {selectedCondition}
              </strong>
            </div>
            <div>
              <span style={{ color: '#64748b' }}>Giai đoạn (Phase): </span>
              <strong style={{ color: surveyStatus?.experimentPhase === 'PILOT' ? '#d97706' : '#0f172a' }}>
                {surveyStatus?.experimentPhase || 'MAIN'}
              </strong>
            </div>
            <div>
              <span style={{ color: '#64748b' }}>Giải thích (RQ4): </span>
              <strong style={{ color: surveyStatus?.showExplanations === false ? '#dc2626' : '#059669' }}>
                {surveyStatus?.showExplanations === false ? 'Tắt' : 'Bật'}
              </strong>
            </div>
            <div>
              <span style={{ color: '#64748b' }}>Thứ tự: </span>
              <strong style={{ color: '#334155', fontFamily: 'monospace' }}>
                {surveyStatus?.conditionOrder || '—'}
              </strong>
            </div>
            <div>
              <span style={{ color: '#64748b' }}>Đánh giá Explanation (P7.1): </span>
              <strong style={{ color: '#7c3aed' }}>{surveyStatus?.explanationFeedbackCount ?? 0} lượt</strong>
            </div>
          </div>

          <div style={{ display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
            <button
              onClick={() => setActiveTab('TASKS')}
              style={{
                padding: '6px 12px',
                borderRadius: '8px',
                fontSize: '12px',
                fontWeight: 700,
                border: activeTab === 'TASKS' ? '1.5px solid #2563eb' : '1px solid #cbd5e1',
                backgroundColor: activeTab === 'TASKS' ? '#eff6ff' : '#ffffff',
                color: activeTab === 'TASKS' ? '#1d4ed8' : '#475569',
                cursor: 'pointer'
              }}
            >
              1. Tác vụ ({surveyStatus?.completedTaskCount ?? 0}/{totalRequiredTaskSlots || tasks.length * 3})
            </button>

            <button
              onClick={() => setActiveTab('SURVEY')}
              style={{
                padding: '6px 12px',
                borderRadius: '8px',
                fontSize: '12px',
                fontWeight: 700,
                border: activeTab === 'SURVEY' ? '1.5px solid #7c3aed' : '1px solid #cbd5e1',
                backgroundColor: activeTab === 'SURVEY' ? '#f5f3ff' : '#ffffff',
                color: activeTab === 'SURVEY' ? '#6d28d9' : '#475569',
                cursor: 'pointer',
                display: 'inline-flex',
                alignItems: 'center',
                gap: '5px'
              }}
            >
              <ClipboardCheck size={14} />
              <span>2. Khảo sát P7.2 ({submittedConditions.length}/{orderedConditions.length})</span>
            </button>

            <button
              onClick={handleCompleteSession}
              disabled={isCompletingSession || isSessionAborted || !sessionId}
              style={{
                padding: '6px 12px',
                borderRadius: '8px',
                fontSize: '12px',
                fontWeight: 700,
                border: 'none',
                backgroundColor: isSessionCompleted ? '#059669' : isSessionAborted ? '#94a3b8' : '#0f172a',
                color: '#ffffff',
                cursor: isCompletingSession || isSessionAborted ? 'not-allowed' : 'pointer'
              }}
            >
              {isCompletingSession
                ? 'Đang hoàn tất...'
                : isSessionCompleted
                  ? 'Phiên đã hoàn tất'
                  : 'Hoàn tất phiên'}
            </button>

            {/* Phase 4.3B (Pilot readiness): abort current session (D-13a safe exit) */}
            <button
              onClick={handleAbortSession}
              disabled={isAbortingSession || isSessionAborted || isSessionCompleted || !sessionId}
              style={{
                padding: '6px 12px',
                borderRadius: '8px',
                fontSize: '12px',
                fontWeight: 700,
                border: '1px solid #dc2626',
                backgroundColor: '#ffffff',
                color: '#dc2626',
                cursor: isAbortingSession || isSessionAborted || isSessionCompleted ? 'not-allowed' : 'pointer',
                opacity: isSessionAborted || isSessionCompleted ? 0.55 : 1
              }}
            >
              {isAbortingSession ? 'Đang hủy...' : isSessionAborted ? 'Phiên đã hủy' : 'Hủy phiên'}
            </button>

            {currentRole === 'LEADERSHIP' && (
              <button
                onClick={handleExportCsv}
                disabled={isExporting}
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '5px',
                  padding: '6px 11px',
                  borderRadius: '8px',
                  border: '1px solid #cbd5e1',
                  backgroundColor: '#ffffff',
                  fontSize: '12px',
                  fontWeight: 600,
                  color: '#0f172a',
                  cursor: 'pointer'
                }}
              >
                <Download size={13} />
                <span>Xuất CSV</span>
              </button>
            )}
          </div>
        </div>

        {/* Within-Subject Condition Stepper (follows backend ConditionOrder) & New Session Controls */}
        <div
          style={{
            padding: '10px 24px',
            backgroundColor: '#ffffff',
            borderBottom: '1px solid #e2e8f0',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'space-between',
            flexWrap: 'wrap',
            gap: '10px'
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
            <span style={{ fontSize: '12px', fontWeight: 700, color: '#475569' }}>
              {isControlledProtocol ? 'Tiến trình điều kiện (Server):' : 'Chuyển điều kiện:'}
            </span>
            {orderedConditions.map((cond, idx) => {
              const condDoneTasks = tasks.filter(t => taskResultMap[`${t.taskCode}:${cond}`]?.isCompleted).length;
              const condSurveyDone = submittedConditions.includes(cond);
              const isSelected = selectedCondition === cond;
              const isLockedByServer = isControlledProtocol && cond !== surveyStatus?.currentCondition;
              return (
                <button
                  key={cond}
                  type="button"
                  disabled={isRunning || isLockedByServer}
                  onClick={() => handleSelectCondition(cond)}
                  title={isLockedByServer ? 'Điều kiện bị khóa theo thứ tự kiểm soát từ máy chủ (DEC-04)' : undefined}
                  style={{
                    padding: '5px 10px',
                    borderRadius: '8px',
                    fontSize: '11.5px',
                    fontWeight: 700,
                    border: isSelected ? '1.5px solid #2563eb' : '1px solid #cbd5e1',
                    backgroundColor: isSelected ? '#eff6ff' : '#f8fafc',
                    color: isSelected ? '#1d4ed8' : '#334155',
                    opacity: isLockedByServer && !condSurveyDone ? 0.55 : 1,
                    cursor: isRunning || isLockedByServer ? 'not-allowed' : 'pointer',
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: '6px'
                  }}
                >
                  <span>
                    {idx + 1}. {cond}
                  </span>
                  <span style={{ fontSize: '10.5px', color: condDoneTasks === tasks.length && tasks.length > 0 ? '#059669' : '#64748b' }}>
                    Task {condDoneTasks}/{tasks.length}
                  </span>
                  <span
                    style={{
                      fontSize: '10px',
                      padding: '1px 5px',
                      borderRadius: '4px',
                      backgroundColor: condSurveyDone ? '#dcfce7' : '#f1f5f9',
                      color: condSurveyDone ? '#15803d' : '#64748b'
                    }}
                  >
                    {condSurveyDone ? 'Survey ✓' : 'Chưa nộp'}
                  </span>
                </button>
              );
            })}

            {/* Phase 4.3B (Batch B2, ESC-04/M-5): D2 stage banner + LEARNING countdown */}
            {isD2Condition(selectedCondition) && surveyStatus?.d2Stage && (
              <span
                style={{
                  fontSize: '11px',
                  fontWeight: 700,
                  padding: '4px 10px',
                  borderRadius: '9999px',
                  border: '1px solid',
                  whiteSpace: 'nowrap',
                  ...(surveyStatus.d2Stage === 'LEARNING'
                    ? {
                        backgroundColor: '#fef3c7',
                        borderColor: '#fcd34d',
                        color: '#b45309'
                      }
                    : {
                        backgroundColor: '#dcfce7',
                        borderColor: '#86efac',
                        color: '#15803d'
                      })
                }}
                title={
                  surveyStatus.d2Stage === 'LEARNING'
                    ? `Giai đoạn làm quen D2 — cần tối thiểu ${minLearningSeconds} giây trước khi khóa hồ sơ`
                    : 'Giai đoạn đánh giá D2 — hồ sơ đã khóa'
                }
              >
                {surveyStatus.d2Stage === 'LEARNING'
                  ? `🧪 LEARNING — ${learningRemainingSeconds > 0 ? `còn ${learningRemainingSeconds}s` : 'đủ thời gian'}`
                  : '🔒 EVALUATION — hồ sơ đã khóa'}
              </span>
            )}

            {sessionId && isD2Condition(selectedCondition) && surveyStatus?.d2Stage === 'LEARNING' && (
              <button
                type="button"
                onClick={handleFreezeD2Profile}
                disabled={isFreezingProfile || isRunning || !canFreezeNow}
                title={
                  !canFreezeNow
                    ? `Cần tối thiểu ${minLearningSeconds} giây làm quen D2 trước khi khóa hồ sơ`
                    : undefined
                }
                style={{
                  padding: '5px 10px',
                  borderRadius: '8px',
                  fontSize: '11.5px',
                  fontWeight: 700,
                  border: '1px solid #7c3aed',
                  backgroundColor: '#7c3aed',
                  color: '#ffffff',
                  cursor: isFreezingProfile || !canFreezeNow ? 'not-allowed' : 'pointer',
                  opacity: !canFreezeNow ? 0.55 : 1
                }}
              >
                {isFreezingProfile
                  ? 'Đang khóa hồ sơ...'
                  : canFreezeNow
                    ? 'Khóa hồ sơ D2 → Đánh giá'
                    : `Khóa hồ sơ D2 (còn ${learningRemainingSeconds}s)`}
              </button>
            )}

            {surveyStatus?.canAdvanceCondition && surveyStatus?.nextCondition && (
              <button
                type="button"
                onClick={handleAdvanceCondition}
                disabled={isAdvancingCondition || isRunning}
                style={{
                  padding: '5px 10px',
                  borderRadius: '8px',
                  fontSize: '11.5px',
                  fontWeight: 700,
                  border: '1px solid #059669',
                  backgroundColor: '#059669',
                  color: '#ffffff',
                  cursor: isAdvancingCondition ? 'not-allowed' : 'pointer'
                }}
              >
                {isAdvancingCondition ? 'Đang chuyển...' : `Sang điều kiện tiếp (${surveyStatus.nextCondition}) →`}
              </button>
            )}
          </div>

          {isCoordinatorRole && (
          <div style={{ display: 'flex', alignItems: 'center', gap: '6px', flexWrap: 'wrap', fontSize: '11.5px' }}>
            <select
              aria-label="ExperimentPhase"
              value={newSessionPhase}
              onChange={e => setNewSessionPhase(e.target.value as 'PILOT' | 'MAIN')}
              style={{ padding: '4px 6px', borderRadius: '6px', border: '1px solid #cbd5e1', fontSize: '11.5px' }}
            >
              <option value="MAIN">Phase: MAIN</option>
              <option value="PILOT">Phase: PILOT</option>
            </select>
            <select
              aria-label="ConditionOrder"
              value={newSessionOrder}
              onChange={e => setNewSessionOrder(e.target.value)}
              style={{ padding: '4px 6px', borderRadius: '6px', border: '1px solid #cbd5e1', fontSize: '11.5px' }}
            >
              {CONDITION_ORDER_PRESETS.map(order => (
                <option key={order} value={order}>
                  {order}
                </option>
              ))}
            </select>
            <label style={{ display: 'inline-flex', alignItems: 'center', gap: '4px', color: '#334155', cursor: 'pointer' }}>
              <input
                type="checkbox"
                checked={newSessionShowExplanations}
                onChange={e => setNewSessionShowExplanations(e.target.checked)}
              />
              <span>Giải thích</span>
            </label>
            <button
              type="button"
              onClick={handleStartNewSession}
              disabled={isLoadingSession || isRunning}
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: '4px',
                padding: '4px 9px',
                borderRadius: '6px',
                border: '1px solid #cbd5e1',
                backgroundColor: '#ffffff',
                color: '#0f172a',
                fontSize: '11.5px',
                fontWeight: 700,
                cursor: isLoadingSession || isRunning ? 'not-allowed' : 'pointer'
              }}
            >
              <PlusCircle size={12} />
              <span>Phiên mới</span>
            </button>
          </div>
          )}
        </div>

        {/* Body Content */}
        <div style={{ padding: '20px 24px', overflowY: 'auto', flex: 1 }}>
          {isSessionAborted && (
            <div
              style={{
                padding: '10px 14px',
                marginBottom: '14px',
                borderRadius: '8px',
                backgroundColor: '#fef2f2',
                border: '1.5px solid #ef4444',
                color: '#991b1b',
                fontSize: '12.5px',
                fontWeight: 700
              }}
            >
              Phiên thực nghiệm này đang ở trạng thái ABORTED (đã hủy). Không thể ghi nhận thêm kết quả tác vụ, nộp khảo sát hoặc hoàn tất phiên. Vui lòng tạo phiên mới nếu cần tiếp tục.
            </div>
          )}

          {isSessionCompleted && (
            <div
              style={{
                padding: '10px 14px',
                marginBottom: '14px',
                borderRadius: '8px',
                backgroundColor: '#ecfdf5',
                border: '1.5px solid #10b981',
                color: '#065f46',
                fontSize: '12.5px',
                fontWeight: 700
              }}
            >
              Phiên thực nghiệm đã đạt trạng thái COMPLETED (đủ tất cả tác vụ ở D0, D1, D2 và đủ 3 khảo sát D0, D1, D2).
            </div>
          )}

          {surveyError && (
            <div
              style={{
                padding: '10px 14px',
                marginBottom: '16px',
                borderRadius: '8px',
                backgroundColor: '#fef2f2',
                border: '1px solid #fecaca',
                color: '#b91c1c',
                fontSize: '12.5px',
                fontWeight: 600,
                display: 'flex',
                flexDirection: 'column',
                gap: '6px'
              }}
            >
              <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
                <AlertCircle size={16} />
                <span>{surveyError}</span>
              </div>
              {conflictDetails?.missingTasks && conflictDetails.missingTasks.length > 0 && (
                <div style={{ fontSize: '12px', color: '#7f1d1d', paddingLeft: '24px' }}>
                  <strong>Tác vụ còn thiếu:</strong> {conflictDetails.missingTasks.join(', ')}
                </div>
              )}
              {conflictDetails?.missingSurveyConditions && conflictDetails.missingSurveyConditions.length > 0 && (
                <div style={{ fontSize: '12px', color: '#7f1d1d', paddingLeft: '24px' }}>
                  <strong>Khảo sát còn thiếu:</strong> {conflictDetails.missingSurveyConditions.join(', ')}
                </div>
              )}
            </div>
          )}

          {surveySuccessMsg && (
            <div
              style={{
                padding: '10px 14px',
                marginBottom: '16px',
                borderRadius: '8px',
                backgroundColor: '#ecfdf5',
                border: '1px solid #a7f3d0',
                color: '#065f46',
                fontSize: '12.5px',
                fontWeight: 700,
                display: 'flex',
                alignItems: 'center',
                gap: '8px'
              }}
            >
              <CheckCircle size={16} color="#059669" />
              <span>{surveySuccessMsg}</span>
            </div>
          )}

          {isLoadingSession ? (
            <div style={{ padding: '40px', textAlign: 'center', color: '#64748b', fontSize: '13px' }}>
              Đang kết nối phiên thực nghiệm với PostgreSQL...
            </div>
          ) : activeTab === 'TASKS' ? (
            <div>
              {activeTask && (
                <div
                  style={{
                    padding: '18px',
                    border: '2px solid #2563eb',
                    borderRadius: '12px',
                    backgroundColor: '#eff6ff',
                    marginBottom: '20px'
                  }}
                >
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '10px' }}>
                    <span
                      style={{
                        fontSize: '11.5px',
                        fontWeight: 800,
                        backgroundColor: '#2563eb',
                        color: '#ffffff',
                        padding: '3px 10px',
                        borderRadius: '6px'
                      }}
                    >
                      ĐANG ĐO THỜI GIAN TÁC VỤ: {activeTask.taskCode}
                    </span>
                    <div
                      style={{
                        display: 'flex',
                        alignItems: 'center',
                        gap: '6px',
                        fontSize: '18px',
                        fontWeight: 800,
                        color: '#dc2626'
                      }}
                    >
                      <Clock size={18} />
                      <span>{(elapsedMs / 1000).toFixed(2)}s</span>
                    </div>
                  </div>

                  <h3 style={{ fontSize: '15px', fontWeight: 800, color: '#0f172a', margin: '0 0 6px 0' }}>
                    {activeTask.title}
                  </h3>
                  <p style={{ fontSize: '12.5px', color: '#334155', margin: '0 0 10px 0' }}>
                    {activeTask.instruction}
                  </p>
                  <div style={{ fontSize: '12px', color: '#475569', marginBottom: '12px' }}>
                    Widget mục tiêu: <strong>{activeTask.targetWidgetCode} – {activeTask.targetWidgetName}</strong>
                  </div>

                  {activeTask.answerValidationType === 'MULTIPLE_CHOICE' &&
                  activeTask.answerOptions &&
                  activeTask.answerOptions.length > 0 ? (
                    <div style={{ display: 'flex', flexDirection: 'column', gap: '6px', marginBottom: '12px' }}>
                      <span style={{ fontSize: '12px', fontWeight: 700, color: '#1e3a8a' }}>
                        Chọn đáp án chính xác (bắt buộc):
                      </span>
                      {activeTask.answerOptions.map(opt => (
                        <label
                          key={opt.value}
                          style={{
                            display: 'flex',
                            alignItems: 'center',
                            gap: '8px',
                            padding: '7px 10px',
                            borderRadius: '8px',
                            border: taskNote === opt.value ? '1.5px solid #2563eb' : '1px solid #cbd5e1',
                            backgroundColor: taskNote === opt.value ? '#dbeafe' : '#ffffff',
                            fontSize: '12.5px',
                            cursor: 'pointer'
                          }}
                        >
                          <input
                            type="radio"
                            name={`task-answer-${activeTask.taskCode}`}
                            value={opt.value}
                            checked={taskNote === opt.value}
                            onChange={e => {
                              setTaskNote(e.target.value);
                            }}
                          />
                          <span>{opt.label}</span>
                        </label>
                      ))}
                    </div>
                  ) : (
                    <input
                      type={
                        activeTask.answerValidationType === 'NUMERIC_EXACT' ||
                        activeTask.answerValidationType === 'NUMERIC_TOLERANCE'
                          ? 'text'
                          : 'text'
                      }
                      inputMode={
                        activeTask.answerValidationType === 'NUMERIC_EXACT'
                          ? 'numeric'
                          : activeTask.answerValidationType === 'NUMERIC_TOLERANCE'
                          ? 'decimal'
                          : 'text'
                      }
                      value={taskNote}
                      onChange={e => {
                        setTaskNote(e.target.value);
                      }}
                      placeholder={
                        activeTask.answerValidationType === 'NUMERIC_EXACT'
                          ? 'Nhập số nguyên chính xác quan sát được từ Widget (bắt buộc)...'
                          : activeTask.answerValidationType === 'NUMERIC_TOLERANCE'
                          ? 'Nhập giá trị số thập phân / tỷ lệ % (bắt buộc)...'
                          : 'Nhập đáp án quan sát được từ Widget (bắt buộc)...'
                      }
                      style={{
                        width: '100%',
                        padding: '8px 12px',
                        borderRadius: '8px',
                        border: '1px solid #93c5fd',
                        backgroundColor: '#ffffff',
                        fontSize: '12.5px',
                        marginBottom: '12px'
                      }}
                    />
                  )}

                  <div style={{ display: 'flex', gap: '10px' }}>
                    <button
                      onClick={handleCompleteActiveTask}
                      style={{
                        flex: 1,
                        padding: '9px 14px',
                        backgroundColor: '#2563eb',
                        color: '#ffffff',
                        border: 'none',
                        borderRadius: '8px',
                        fontSize: '12.5px',
                        fontWeight: 700,
                        cursor: 'pointer'
                      }}
                    >
                      Hoàn thành tác vụ & Lưu thời gian vào PostgreSQL
                    </button>
                    <button
                      onClick={() => {
                        // Phase 4.3B (Batch B9, ESC-10): canceling a task must clear the active
                        // experiment task id so later interactions are not attached to a stale task.
                        setIsRunning(false);
                        setActiveTask(null);
                        setActiveExperimentTaskId(null);
                      }}
                      style={{
                        padding: '9px 14px',
                        backgroundColor: '#ffffff',
                        border: '1px solid #cbd5e1',
                        borderRadius: '8px',
                        fontSize: '12.5px',
                        color: '#475569',
                        cursor: 'pointer'
                      }}
                    >
                      Hủy
                    </button>
                  </div>
                </div>
              )}

              <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginBottom: '12px' }}>
                <h4 style={{ fontSize: '14px', fontWeight: 800, color: '#0f172a', margin: 0 }}>
                  Tác vụ Thực nghiệm ({selectedCondition}) • Vai trò {currentRole} (Session: {sessionId?.slice(0, 8)}...)
                </h4>
                <button
                  onClick={() => setActiveTab('SURVEY')}
                  style={{
                    padding: '6px 12px',
                    borderRadius: '8px',
                    backgroundColor: '#7c3aed',
                    color: '#ffffff',
                    border: 'none',
                    fontSize: '12px',
                    fontWeight: 700,
                    cursor: 'pointer'
                  }}
                >
                  Chuyển sang Khảo sát {selectedCondition} →
                </button>
              </div>

              <div style={{ display: 'flex', flexDirection: 'column', gap: '10px' }}>
                {tasks.map(task => {
                  const res = taskResultMap[`${task.taskCode}:${selectedCondition}`];
                  const isDone = Boolean(res?.isCompleted);
                  const isAttemptedIncomplete = Boolean(res && !res.isCompleted);
                  return (
                    <div
                      key={task.id}
                      style={{
                        padding: '14px 16px',
                        borderRadius: '10px',
                        border: isDone ? '1px solid #86efac' : isAttemptedIncomplete ? '1px solid #fcd34d' : '1px solid #e2e8f0',
                        backgroundColor: isDone ? '#f0fdf4' : isAttemptedIncomplete ? '#fffbeb' : '#ffffff',
                        display: 'flex',
                        alignItems: 'center',
                        justifyContent: 'space-between',
                        gap: '12px'
                      }}
                    >
                      <div style={{ flex: 1 }}>
                        <div style={{ display: 'flex', alignItems: 'center', gap: '8px', marginBottom: '4px', flexWrap: 'wrap' }}>
                          <span
                            style={{
                              fontSize: '11px',
                              fontWeight: 800,
                              backgroundColor: '#e2e8f0',
                              color: '#334155',
                              padding: '2px 7px',
                              borderRadius: '4px',
                              fontFamily: 'monospace'
                            }}
                          >
                            {task.taskCode}
                          </span>
                          <strong style={{ fontSize: '13.5px', color: '#0f172a' }}>{task.title}</strong>
                          <span style={{ fontSize: '11.5px', color: '#2563eb', fontWeight: 700 }}>
                            [{task.targetWidgetCode} - {task.targetWidgetName}]
                          </span>
                        </div>
                        <p style={{ fontSize: '12px', color: '#475569', margin: 0 }}>{task.instruction}</p>
                      </div>

                      {isDone && res ? (
                        <div style={{ display: 'flex', alignItems: 'center', gap: '6px', color: '#16a34a', fontWeight: 800, fontSize: '12.5px', whiteSpace: 'nowrap' }}>
                          <CheckCircle size={16} />
                          <span>Hoàn thành ({(res.durationMs / 1000).toFixed(2)}s)</span>
                        </div>
                      ) : (
                        <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
                          {isAttemptedIncomplete && (
                            <span style={{ fontSize: '11px', fontWeight: 700, color: '#b45309', backgroundColor: '#fef3c7', padding: '2px 7px', borderRadius: '4px' }}>
                              Chưa hoàn thành
                            </span>
                          )}
                          <button
                            onClick={() => handleStartTask(task)}
                            disabled={isRunning || isSessionAborted}
                            style={{
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: '6px',
                              padding: '7px 13px',
                              borderRadius: '8px',
                              backgroundColor: isRunning || isSessionAborted ? '#cbd5e1' : '#2563eb',
                              color: '#ffffff',
                              border: 'none',
                              fontSize: '12px',
                              fontWeight: 700,
                              cursor: isRunning || isSessionAborted ? 'not-allowed' : 'pointer',
                              whiteSpace: 'nowrap'
                            }}
                          >
                            <Play size={13} />
                            <span>{isAttemptedIncomplete ? 'Đo lại' : 'Bắt đầu đo'}</span>
                          </button>
                        </div>
                      )}
                    </div>
                  );
                })}
              </div>
            </div>
          ) : (
            /* TAB 2: P7.2 POST-EXPERIMENT SURVEY (SUS + NASA-TLX + TRUST SCORE) */
            <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
              {isSelectedConditionSurveySubmitted && submittedSurveyDetail ? (
                <div
                  style={{
                    padding: '20px',
                    borderRadius: '12px',
                    backgroundColor: '#f0fdf4',
                    border: '1.5px solid #86efac',
                    display: 'flex',
                    flexDirection: 'column',
                    gap: '14px'
                  }}
                >
                  <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: '10px' }}>
                    <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
                      <ShieldCheck size={22} color="#16a34a" />
                      <div>
                        <h3 style={{ margin: 0, fontSize: '15px', fontWeight: 800, color: '#14532d' }}>
                          Khảo sát Sau Thực nghiệm Đã Hoàn Thành & Lưu trữ trong PostgreSQL
                        </h3>
                        <span style={{ fontSize: '12px', color: '#166534' }}>
                          Phiên: {submittedSurveyDetail.sessionId} • Điều kiện đánh giá: {submittedSurveyDetail.evaluatedCondition}
                        </span>
                      </div>
                    </div>

                    {(isCoordinatorRole || isSessionCompleted) && (
                      <button
                        onClick={handleStartNewSession}
                        style={{
                          display: 'inline-flex',
                          alignItems: 'center',
                          gap: '5px',
                          padding: '6px 12px',
                          borderRadius: '8px',
                          backgroundColor: '#ffffff',
                          border: '1px solid #16a34a',
                          color: '#15803d',
                          fontSize: '12px',
                          fontWeight: 700,
                          cursor: 'pointer'
                        }}
                      >
                        <PlusCircle size={14} />
                        <span>Tạo phiên thực nghiệm mới</span>
                      </button>
                    )}
                  </div>

                  <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))', gap: '12px' }}>
                    <div style={{ padding: '14px', borderRadius: '10px', backgroundColor: '#ffffff', border: '1px solid #bbf7d0' }}>
                      <div style={{ fontSize: '11.5px', fontWeight: 700, color: '#64748b' }}>A. Điểm Khả dụng Hệ thống (SUS)</div>
                      <div style={{ fontSize: '24px', fontWeight: 900, color: '#2563eb', marginTop: '4px' }}>
                        {submittedSurveyDetail.sus.susScore} <span style={{ fontSize: '13px', fontWeight: 600 }}>/ 100</span>
                      </div>
                      <div style={{ fontSize: '11px', color: '#475569', marginTop: '2px' }}>Thang chuẩn John Brooke (10 câu)</div>
                    </div>

                    <div style={{ padding: '14px', borderRadius: '10px', backgroundColor: '#ffffff', border: '1px solid #bbf7d0' }}>
                      <div style={{ fontSize: '11.5px', fontWeight: 700, color: '#64748b' }}>B. Tải Nhận thức (Raw NASA-TLX)</div>
                      <div style={{ fontSize: '24px', fontWeight: 900, color: '#7c3aed', marginTop: '4px' }}>
                        {submittedSurveyDetail.nasaTlx.nasaTlxScore} <span style={{ fontSize: '13px', fontWeight: 600 }}>/ 100</span>
                      </div>
                      <div style={{ fontSize: '11px', color: '#475569', marginTop: '2px' }}>
                        Phương pháp: {submittedSurveyDetail.nasaTlx.scoringMethod}
                      </div>
                    </div>

                    <div style={{ padding: '14px', borderRadius: '10px', backgroundColor: '#ffffff', border: '1px solid #bbf7d0' }}>
                      <div style={{ fontSize: '11.5px', fontWeight: 700, color: '#64748b' }}>C. Mức độ Tin tưởng (Trust Score)</div>
                      <div style={{ fontSize: '24px', fontWeight: 900, color: '#059669', marginTop: '4px' }}>
                        {submittedSurveyDetail.trust.trustScore} <span style={{ fontSize: '13px', fontWeight: 600 }}>/ 5.0</span>
                      </div>
                      <div style={{ fontSize: '11px', color: '#475569', marginTop: '2px' }}>Trung bình 5 tiêu chí Recommendation & Explanation</div>
                    </div>
                  </div>
                </div>
              ) : (
                <>
                  {/* Thanh Tiến trình & Điểm Dự kiến Thời gian thực */}
                  <div
                    style={{
                      padding: '12px 16px',
                      borderRadius: '10px',
                      backgroundColor: '#f5f3ff',
                      border: '1px solid #ddd6fe',
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      flexWrap: 'wrap',
                      gap: '10px'
                    }}
                  >
                    <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
                      <Sparkles size={16} color="#7c3aed" />
                      <span style={{ fontSize: '12.5px', fontWeight: 800, color: '#5b21b6' }}>
                        Tiến trình Khảo sát P7.2: 3 Phần bắt buộc (10 câu SUS • 6 khía cạnh NASA-TLX • 5 câu Trust Score)
                      </span>
                    </div>
                    <div style={{ display: 'flex', gap: '12px', fontSize: '12px', fontWeight: 800 }}>
                      <span style={{ color: '#2563eb' }}>
                        SUS: {previewScores.susAnsweredCount}/10
                      </span>
                      <span style={{ color: '#7c3aed' }}>
                        NASA-TLX: {previewScores.nasaAnsweredCount}/6
                      </span>
                      <span style={{ color: '#059669' }}>
                        Trust: {previewScores.trustAnsweredCount}/5
                      </span>
                      <span style={{ color: '#334155' }}>
                        {isSurveyComplete
                          ? `SUS ${previewScores.susScore}/100 • NASA-TLX ${previewScores.nasaTlxScore}/100 • Trust ${previewScores.trustScore}/5.0`
                          : 'Điểm chỉ hiển thị khi trả lời đủ 21/21 mục'}
                      </span>
                    </div>
                  </div>

                  {/* PHẦN A: 10 CÂU HỎI SUS CHUẨN */}
                  <div
                    style={{
                      padding: '16px',
                      borderRadius: '12px',
                      border: '1px solid #e2e8f0',
                      backgroundColor: '#ffffff',
                      display: 'flex',
                      flexDirection: 'column',
                      gap: '12px'
                    }}
                  >
                    <div>
                      <h3 style={{ margin: 0, fontSize: '14.5px', fontWeight: 800, color: '#0f172a' }}>
                        Phần A – Thang đo Khả dụng Hệ thống Chuẩn (System Usability Scale – SUS, 10 câu)
                      </h3>
                      <p style={{ margin: '3px 0 0 0', fontSize: '12px', color: '#64748b' }}>
                        Thang đo 1 (Hoàn toàn không đồng ý) → 5 (Hoàn toàn đồng ý). Công thức chuẩn: SUS = 2.5 × [Σ(Q_lẻ - 1) + Σ(5 - Q_chẵn)].
                      </p>
                    </div>

                    <div style={{ display: 'flex', flexDirection: 'column', gap: '10px' }}>
                      {SUS_QUESTIONS.map(q => {
                        const currentVal = susAnswers[q.key];
                        return (
                          <div
                            key={q.key}
                            style={{
                              padding: '10px 12px',
                              borderRadius: '8px',
                              backgroundColor: '#f8fafc',
                              border: '1px solid #e2e8f0',
                              display: 'flex',
                              alignItems: 'center',
                              justifyContent: 'space-between',
                              flexWrap: 'wrap',
                              gap: '10px'
                            }}
                          >
                            <span style={{ fontSize: '12.5px', fontWeight: 600, color: '#1e293b', flex: '1 1 380px' }}>
                              {q.text}
                            </span>

                            <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
                              {[1, 2, 3, 4, 5].map(score => (
                                <button
                                  key={score}
                                  type="button"
                                  onClick={() => setSusAnswers(prev => ({ ...prev, [q.key]: score }))}
                                  style={{
                                    width: '32px',
                                    height: '30px',
                                    borderRadius: '6px',
                                    border: currentVal === score ? '1.5px solid #2563eb' : '1px solid #cbd5e1',
                                    backgroundColor: currentVal === score ? '#2563eb' : '#ffffff',
                                    color: currentVal === score ? '#ffffff' : '#334155',
                                    fontSize: '12px',
                                    fontWeight: 700,
                                    cursor: 'pointer'
                                  }}
                                >
                                  {score}
                                </button>
                              ))}
                            </div>
                          </div>
                        );
                      })}
                    </div>
                  </div>

                  {/* PHẦN B: 6 KHÍA CẠNH NASA-TLX */}
                  <div
                    style={{
                      padding: '16px',
                      borderRadius: '12px',
                      border: '1px solid #e2e8f0',
                      backgroundColor: '#ffffff',
                      display: 'flex',
                      flexDirection: 'column',
                      gap: '12px'
                    }}
                  >
                    <div>
                      <h3 style={{ margin: 0, fontSize: '14.5px', fontWeight: 800, color: '#0f172a' }}>
                        Phần B – Đánh giá Tải Nhận thức NASA-TLX (6 Khía cạnh chuẩn, Thang 0–100)
                      </h3>
                      <p style={{ margin: '3px 0 0 0', fontSize: '12px', color: '#64748b' }}>
                        Phương pháp tính điểm: Raw NASA-TLX (RTLX – Trung bình cộng không trọng số của 6 khía cạnh trên thang 0–100).
                      </p>
                    </div>

                    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(340px, 1fr))', gap: '12px' }}>
                      {NASA_TLX_DIMENSIONS.map(dim => {
                        const val = nasaAnswers[dim.key];
                        return (
                          <div
                            key={dim.key}
                            style={{
                              padding: '12px',
                              borderRadius: '8px',
                              backgroundColor: '#f8fafc',
                              border: '1px solid #e2e8f0',
                              display: 'flex',
                              flexDirection: 'column',
                              gap: '6px'
                            }}
                          >
                            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                              <strong style={{ fontSize: '12.5px', color: '#0f172a' }}>{dim.title}</strong>
                              <span
                                style={{
                                  fontSize: '12px',
                                  fontWeight: 800,
                                  padding: '2px 8px',
                                  borderRadius: '9999px',
                                  backgroundColor: val === null ? '#f1f5f9' : '#ede9fe',
                                  color: val === null ? '#64748b' : '#6d28d9'
                                }}
                              >
                                {val === null ? 'Chưa chọn' : `${val} / 100`}
                              </span>
                            </div>
                            <span style={{ fontSize: '11.5px', color: '#475569', lineHeight: 1.35 }}>{dim.subtitle}</span>
                            <input
                              type="range"
                              min={0}
                              max={100}
                              step={5}
                              value={val ?? 0}
                              onChange={e =>
                                setNasaAnswers(prev => ({
                                  ...prev,
                                  [dim.key]: Number(e.target.value)
                                }))
                              }
                              style={{ width: '100%', cursor: 'pointer' }}
                            />
                            <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '10.5px', color: '#64748b', fontWeight: 600 }}>
                              <span>{dim.lowAnchor}</span>
                              <span>{dim.highAnchor}</span>
                            </div>
                          </div>
                        );
                      })}
                    </div>
                  </div>

                  {/* PHẦN C: 5 CÂU HỎI TRUST SCORE */}
                  <div
                    style={{
                      padding: '16px',
                      borderRadius: '12px',
                      border: '1px solid #e2e8f0',
                      backgroundColor: '#ffffff',
                      display: 'flex',
                      flexDirection: 'column',
                      gap: '12px'
                    }}
                  >
                    <div>
                      <h3 style={{ margin: 0, fontSize: '14.5px', fontWeight: 800, color: '#0f172a' }}>
                        Phần C – Mức độ Tin tưởng vào Recommendation & Explanation (Trust Score, Thang 1–5)
                      </h3>
                      <p style={{ margin: '3px 0 0 0', fontSize: '12px', color: '#64748b' }}>
                        Đánh giá mức độ tin cậy và minh bạch của cơ chế gợi ý cá nhân hóa (1: Hoàn toàn không đồng ý → 5: Hoàn toàn đồng ý).
                      </p>
                    </div>

                    <div style={{ display: 'flex', flexDirection: 'column', gap: '10px' }}>
                      {TRUST_QUESTIONS.map(tq => {
                        const currentVal = trustAnswers[tq.key];
                        return (
                          <div
                            key={tq.key}
                            style={{
                              padding: '10px 12px',
                              borderRadius: '8px',
                              backgroundColor: '#f8fafc',
                              border: '1px solid #e2e8f0',
                              display: 'flex',
                              alignItems: 'center',
                              justifyContent: 'space-between',
                              flexWrap: 'wrap',
                              gap: '10px'
                            }}
                          >
                            <span style={{ fontSize: '12.5px', fontWeight: 600, color: '#1e293b', flex: '1 1 380px' }}>
                              {tq.text}
                            </span>

                            <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
                              {[1, 2, 3, 4, 5].map(score => (
                                <button
                                  key={score}
                                  type="button"
                                  onClick={() => setTrustAnswers(prev => ({ ...prev, [tq.key]: score }))}
                                  style={{
                                    width: '32px',
                                    height: '30px',
                                    borderRadius: '6px',
                                    border: currentVal === score ? '1.5px solid #059669' : '1px solid #cbd5e1',
                                    backgroundColor: currentVal === score ? '#059669' : '#ffffff',
                                    color: currentVal === score ? '#ffffff' : '#334155',
                                    fontSize: '12px',
                                    fontWeight: 700,
                                    cursor: 'pointer'
                                  }}
                                >
                                  {score}
                                </button>
                              ))}
                            </div>
                          </div>
                        );
                      })}
                    </div>

                    <div style={{ marginTop: '4px' }}>
                      <label style={{ display: 'block', fontSize: '12px', fontWeight: 700, color: '#334155', marginBottom: '6px' }}>
                        Nhận xét định tính bổ sung sau thực nghiệm (tùy chọn):
                      </label>
                      <textarea
                        rows={2}
                        value={generalComment}
                        onChange={e => setGeneralComment(e.target.value)}
                        placeholder="Chia sẻ cảm nhận của bạn về cơ chế gợi ý D2, chế độ Xem trước (Preview) và lời giải thích..."
                        maxLength={1000}
                        style={{
                          width: '100%',
                          padding: '8px 12px',
                          borderRadius: '8px',
                          border: '1px solid #cbd5e1',
                          fontSize: '12.5px',
                          color: '#0f172a'
                        }}
                      />
                    </div>
                  </div>

                  {/* Xác nhận trước khi gửi (Confirmation Step) */}
                  {!isConfirmingSubmit ? (
                    <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-end', gap: '8px' }}>
                      {!isSurveyComplete && !isSelectedConditionSurveySubmitted && (
                        <div
                          style={{
                            padding: '10px 14px',
                            borderRadius: '10px',
                            backgroundColor: '#fef2f2',
                            border: '1px solid #fecaca',
                            fontSize: '12px',
                            fontWeight: 700,
                            color: '#b91c1c',
                            alignSelf: 'stretch'
                          }}
                        >
                          ⚠️ Chưa thể gửi khảo sát — vui lòng trả lời đầy đủ các phần còn thiếu: {surveyMissingItems.join(' • ')}.
                        </div>
                      )}
                      <button
                        type="button"
                        disabled={isSessionAborted || isSelectedConditionSurveySubmitted || !isSurveyComplete}
                        title={
                          isSelectedConditionSurveySubmitted
                            ? 'Đã gửi khảo sát cho điều kiện này.'
                            : !isSurveyComplete
                            ? `Chưa trả lời đủ: ${surveyMissingItems.join(', ')}`
                            : undefined
                        }
                        onClick={() => setIsConfirmingSubmit(true)}
                        style={{
                          padding: '10px 20px',
                          borderRadius: '10px',
                          backgroundColor: isSessionAborted || isSelectedConditionSurveySubmitted || !isSurveyComplete ? '#94a3b8' : '#7c3aed',
                          color: '#ffffff',
                          border: 'none',
                          fontSize: '13px',
                          fontWeight: 800,
                          cursor: isSessionAborted || isSelectedConditionSurveySubmitted || !isSurveyComplete ? 'not-allowed' : 'pointer'
                        }}
                      >
                        Kiểm tra & Xác nhận Gửi Khảo sát ({selectedCondition}) →
                      </button>
                    </div>
                  ) : (
                    <div
                      style={{
                        padding: '16px',
                        borderRadius: '12px',
                        backgroundColor: '#fffbeb',
                        border: '1.5px solid #f59e0b',
                        display: 'flex',
                        alignItems: 'center',
                        justifyContent: 'space-between',
                        flexWrap: 'wrap',
                        gap: '12px'
                      }}
                    >
                      <div>
                        <strong style={{ fontSize: '13.5px', color: '#92400e', display: 'block' }}>
                          Xác nhận nộp kết quả khảo sát vào cơ sở dữ liệu PostgreSQL?
                        </strong>
                        <span style={{ fontSize: '12px', color: '#b45309' }}>
                          Điểm tổng hợp: SUS = {previewScores.susScore}/100 • NASA-TLX = {previewScores.nasaTlxScore}/100 • Trust Score = {previewScores.trustScore}/5.0. Sau khi nộp, kết quả của phiên này sẽ được khóa để đảm bảo tính toàn vẹn nghiên cứu.
                        </span>
                      </div>

                      <div style={{ display: 'flex', gap: '8px' }}>
                        <button
                          type="button"
                          onClick={() => setIsConfirmingSubmit(false)}
                          disabled={isSubmittingSurvey}
                          style={{
                            padding: '8px 14px',
                            borderRadius: '8px',
                            backgroundColor: '#ffffff',
                            border: '1px solid #cbd5e1',
                            color: '#475569',
                            fontSize: '12px',
                            fontWeight: 700,
                            cursor: 'pointer'
                          }}
                        >
                          Quay lại chỉnh sửa
                        </button>
                        <button
                          type="button"
                          onClick={handleSubmitSurvey}
                          disabled={isSubmittingSurvey}
                          style={{
                            padding: '8px 16px',
                            borderRadius: '8px',
                            backgroundColor: '#16a34a',
                            color: '#ffffff',
                            border: 'none',
                            fontSize: '12.5px',
                            fontWeight: 800,
                            cursor: isSubmittingSurvey ? 'not-allowed' : 'pointer'
                          }}
                        >
                          {isSubmittingSurvey ? 'Đang lưu vào PostgreSQL...' : 'Xác nhận Gửi chính thức'}
                        </button>
                      </div>
                    </div>
                  )}
                </>
              )}
            </div>
          )}
        </div>

        {/* Footer */}
        <div
          style={{
            padding: '14px 24px',
            borderTop: '1px solid #e2e8f0',
            backgroundColor: '#f8fafc',
            display: 'flex',
            justifyContent: 'space-between',
            alignItems: 'center',
            fontSize: '12px',
            color: '#64748b'
          }}
        >
          <span>
            Phiên thực nghiệm PostgreSQL: <strong>{sessionId || 'Đang khởi tạo...'}</strong> • Trạng thái:{' '}
            <strong>{surveyStatus?.sessionStatus || 'IN_PROGRESS'}</strong>
          </span>
          <button
            onClick={onClose}
            style={{
              padding: '7px 16px',
              backgroundColor: '#0f172a',
              color: '#ffffff',
              border: 'none',
              borderRadius: '8px',
              fontSize: '12px',
              fontWeight: 600,
              cursor: 'pointer'
            }}
          >
            Đóng cửa sổ
          </button>
        </div>
      </div>
    </div>
  );
};
