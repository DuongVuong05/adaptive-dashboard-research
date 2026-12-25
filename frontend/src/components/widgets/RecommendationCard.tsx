import React, { useState, useEffect, useCallback, useRef } from 'react';
import {
  Sparkles,
  Check,
  X,
  RefreshCw,
  ThumbsUp,
  ThumbsDown,
  Eye,
  MessageSquare,
  CheckCircle2,
  AlertCircle
} from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';
import {
  recommendationService,
  RecommendationItemDto,
  ExplanationFeedbackItemDto
} from '../../api';

const ALGORITHM_OPTIONS = [
  { code: 'A3', label: 'A3: Hybrid (0.4R + 0.4I + 0.2E)' },
  { code: 'A0', label: 'A0: Role-only Baseline' },
  { code: 'A1', label: 'A1: Role + Implicit' },
  { code: 'A2', label: 'A2: Role + Explicit' },
  { code: 'POPULARITY', label: 'Popularity-based' },
  { code: 'RECENCY_AWARE', label: 'Recency-aware Decay' }
];

interface DraftExplanationEval {
  usefulnessScore: number;
  trustScore: number;
  comment: string;
  isSubmitting?: boolean;
  errorMessage?: string | null;
}

export const RecommendationCard: React.FC = () => {
  const {
    currentRole,
    dashboardMode,
    showExplanations,
    hasActiveExperimentSession,
    activeExperimentSessionId,
    activeExperimentCondition,
    openRecommendationPreview,
    acceptRecommendationAndApplyD2,
    giveWidgetFeedback,
    widgets,
    logInteraction,
    previewState,
    recommendationSyncVersion
  } = useDashboard();

  // Phase 4.4 (B5 / F3-08): Lock algorithm selector to A3 for ALL participants (including LEADERSHIP)
  // during an active controlled experiment session.
  const isAlgorithmLockedForExperiment = hasActiveExperimentSession;

  const [selectedAlgorithm, setSelectedAlgorithm] = useState<string>('A3');

  useEffect(() => {
    if (isAlgorithmLockedForExperiment && selectedAlgorithm !== 'A3') {
      setSelectedAlgorithm('A3');
    }
  }, [isAlgorithmLockedForExperiment, selectedAlgorithm]);
  const [items, setItems] = useState<RecommendationItemDto[]>([]);
  const [apiShowExplanations, setApiShowExplanations] = useState<boolean>(true);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [respondedStatuses, setRespondedStatuses] = useState<Record<string, 'ACCEPTED' | 'REJECTED'>>({});

  // P7.1 Explanation Evaluation state
  const [expandedEvalId, setExpandedEvalId] = useState<string | null>(null);
  const [draftEvals, setDraftEvals] = useState<Record<string, DraftExplanationEval>>({});
  const [submittedEvals, setSubmittedEvals] = useState<Record<string, ExplanationFeedbackItemDto>>({});

  const fetchRecommendationsAndFeedbacks = useCallback(
    async (refresh = false) => {
      // DEC-01: Never query adaptive recommendations in D0 or D1 modes
      if (dashboardMode !== 'D2') {
        setItems([]);
        setIsLoading(false);
        return;
      }

      setIsLoading(true);
      try {
        const [recRes, fbRes] = await Promise.all([
          recommendationService.getRecommendations(
            currentRole,
            dashboardMode,
            selectedAlgorithm,
            refresh
          ),
          recommendationService.getMyExplanationFeedbacks().catch(() => null)
        ]);

        setItems(recRes.recommendations || []);
        setApiShowExplanations(recRes.showExplanations !== false);

        if (fbRes && fbRes.items) {
          const map: Record<string, ExplanationFeedbackItemDto> = {};
          for (const fb of fbRes.items) {
            map[fb.recommendationId] = fb;
          }
          setSubmittedEvals(map);
        }
      } catch (err) {
        console.debug('[RecommendationCard] Failed to fetch recommendations:', err);
      } finally {
        setIsLoading(false);
      }
    },
    // BUG-BG-01 fix: include showExplanations so D2_OFF -> D2_ON transition re-fetches immediately without F5
    [currentRole, dashboardMode, selectedAlgorithm, showExplanations]
  );

  useEffect(() => {
    fetchRecommendationsAndFeedbacks(false);
  }, [fetchRecommendationsAndFeedbacks]);

  // GAP-P1-03: Refresh recommendation statuses after an AI_ADAPTATION layout undo
  useEffect(() => {
    if (recommendationSyncVersion > 0) {
      setRespondedStatuses({});
      fetchRecommendationsAndFeedbacks(false);
    }
  }, [recommendationSyncVersion, fetchRecommendationsAndFeedbacks]);

  // Phase 4.4 (QD-3 Patch 6 FIX-04/05/06/15): Impression Telemetry Observer for Top-4 cards
  // Emits a 10-field impression event once a card maintains VisibilityRatio >= 0.50 for >= 1000 ms.
  const cardRefs = useRef<Record<string, HTMLDivElement | null>>({});
  const emittedImpressionRef = useRef<Set<string>>(new Set());

  useEffect(() => {
    if (
      !hasActiveExperimentSession ||
      !activeExperimentSessionId ||
      (activeExperimentCondition !== 'D2_OFF' && activeExperimentCondition !== 'D2_ON') ||
      items.length === 0
    ) {
      return;
    }

    const top4 = items.slice(0, 4);
    const timers: Record<string, ReturnType<typeof setTimeout>> = {};
    const visibleStart: Record<string, number> = {};
    const lastRatio: Record<string, number> = {};

    const emitWithRetry = async (item: RecommendationItemDto, ratio: number, durationMs: number) => {
      const key = `${activeExperimentSessionId}:${activeExperimentCondition}:${item.recommendationId}`;
      if (emittedImpressionRef.current.has(key)) return;
      emittedImpressionRef.current.add(key);

      const eventId =
        typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function'
          ? crypto.randomUUID()
          : `${Date.now()}-${Math.random().toString(16).slice(2)}`;

      const payload = {
        eventId,
        experimentSessionId: activeExperimentSessionId,
        dashboardCondition: activeExperimentCondition as 'D2_OFF' | 'D2_ON',
        canonicalBatchId: item.batchId || item.recommendationId,
        recommendationId: item.recommendationId,
        widgetCode: item.widgetCode,
        rank: item.rank ?? 1,
        visibilityRatio: Math.min(1, Math.max(0, Number(ratio.toFixed(4)))),
        visibleDurationMs: Math.max(1000, Math.round(durationMs)),
        isResearchEligible: true,
        occurredAt: new Date().toISOString()
      };

      for (let attempt = 0; attempt < 3; attempt++) {
        try {
          await recommendationService.recordImpressionEvent(payload);
          return;
        } catch {
          if (attempt < 2) {
            await new Promise(r => setTimeout(r, 400 * (attempt + 1)));
          }
        }
      }
    };

    const observer = new IntersectionObserver(
      entries => {
        for (const entry of entries) {
          const recId = (entry.target as HTMLElement).dataset.recId;
          if (!recId) continue;
          const item = top4.find(x => x.recommendationId === recId);
          if (!item) continue;

          if (entry.isIntersecting && entry.intersectionRatio >= 0.5) {
            lastRatio[recId] = entry.intersectionRatio;
            if (!visibleStart[recId]) {
              visibleStart[recId] = Date.now();
            }
            if (!timers[recId]) {
              timers[recId] = setTimeout(() => {
                const elapsed = Date.now() - (visibleStart[recId] || Date.now());
                void emitWithRetry(item, lastRatio[recId] ?? 0.5, elapsed);
              }, 1000);
            }
          } else {
            if (timers[recId]) {
              clearTimeout(timers[recId]);
              delete timers[recId];
            }
            delete visibleStart[recId];
          }
        }
      },
      { threshold: [0.5, 0.75, 1.0] }
    );

    for (const item of top4) {
      const el = cardRefs.current[item.recommendationId];
      if (el) observer.observe(el);
    }

    return () => {
      observer.disconnect();
      Object.values(timers).forEach(clearTimeout);
    };
  }, [hasActiveExperimentSession, activeExperimentSessionId, activeExperimentCondition, items]);

  const handlePreview = async (rec?: RecommendationItemDto) => {
    await openRecommendationPreview(selectedAlgorithm, rec?.recommendationId);
  };

  const handleAccept = async (rec: RecommendationItemDto) => {
    await acceptRecommendationAndApplyD2(rec.recommendationId, selectedAlgorithm);
    setRespondedStatuses(prev => ({ ...prev, [rec.recommendationId]: 'ACCEPTED' }));
  };

  const handleReject = async (rec: RecommendationItemDto) => {
    try {
      await recommendationService.rejectRecommendation(rec.recommendationId, 'Người dùng bỏ qua đề xuất thích ứng');
      setRespondedStatuses(prev => ({ ...prev, [rec.recommendationId]: 'REJECTED' }));
      logInteraction('CLICK', rec.widgetCode, {
        action: 'REJECT_RECOMMENDATION',
        algorithm: selectedAlgorithm,
        isMetaAction: true
      });
    } catch (err) {
      console.debug('[RecommendationCard] rejectRecommendation handled:', err);
    }
  };

  const getOrInitDraft = (recId: string): DraftExplanationEval => {
    return (
      draftEvals[recId] || {
        usefulnessScore: 5,
        trustScore: 5,
        comment: '',
        isSubmitting: false,
        errorMessage: null
      }
    );
  };

  const updateDraft = (recId: string, patch: Partial<DraftExplanationEval>) => {
    setDraftEvals(prev => ({
      ...prev,
      [recId]: {
        ...getOrInitDraft(recId),
        ...patch
      }
    }));
  };

  const handleSubmitExplanationEval = async (rec: RecommendationItemDto) => {
    const draft = getOrInitDraft(rec.recommendationId);
    updateDraft(rec.recommendationId, { isSubmitting: true, errorMessage: null });

    try {
      const res = await recommendationService.submitExplanationFeedback({
        recommendationId: rec.recommendationId,
        usefulnessScore: draft.usefulnessScore,
        trustScore: draft.trustScore,
        comment: draft.comment.trim() || undefined
      });

      const savedItem: ExplanationFeedbackItemDto = {
        feedbackId: res.feedbackId || `fb-${Date.now()}`,
        recommendationId: rec.recommendationId,
        sessionId: res.sessionId || null,
        widgetCode: rec.widgetCode,
        widgetTitle: rec.widgetTitle,
        explanationText: rec.reason ?? '',
        feedbackAction: res.feedbackAction || 'EVALUATED',
        usefulnessScore: draft.usefulnessScore,
        trustScore: draft.trustScore,
        comment: draft.comment.trim() || null,
        createdAt: res.createdAt || new Date().toISOString(),
        evaluatedAt: res.evaluatedAt || new Date().toISOString()
      };

      setSubmittedEvals(prev => ({
        ...prev,
        [rec.recommendationId]: savedItem
      }));
      setExpandedEvalId(null);

      logInteraction('CLICK', rec.widgetCode, {
        action: 'EVALUATE_EXPLANATION_P71',
        recommendationId: rec.recommendationId,
        usefulnessScore: draft.usefulnessScore,
        trustScore: draft.trustScore,
        isMetaAction: true
      });
    } catch (err: any) {
      updateDraft(rec.recommendationId, {
        isSubmitting: false,
        errorMessage: err?.message || 'Không thể gửi đánh giá lời giải thích. Vui lòng thử lại.'
      });
    }
  };

  const effectiveShowExplanations = showExplanations && apiShowExplanations;

  return (
    <div
      className="recommendation-card"
      style={{
        padding: '16px 18px',
        display: 'flex',
        flexDirection: 'column',
        gap: '12px',
        height: '100%'
      }}
    >
      {/* Header & Algorithm Selector */}
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: '8px' }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
          <Sparkles size={16} color="#7c3aed" />
          <h3
            style={{
              margin: 0,
              fontSize: '13.5px',
              fontWeight: 800,
              color: '#6d28d9'
            }}
          >
            {effectiveShowExplanations
              ? 'Đề xuất cá nhân hóa & Đánh giá Explanation (P5–P7)'
              : 'Đề xuất bố cục thích ứng'}
          </h3>
        </div>

        <div style={{ display: 'flex', alignItems: 'center', gap: '6px', flexWrap: 'wrap' }}>
          {effectiveShowExplanations && (
            <select
              aria-label="Chọn thuật toán xếp hạng P5"
              value={isAlgorithmLockedForExperiment ? 'A3' : selectedAlgorithm}
              disabled={isAlgorithmLockedForExperiment}
              title={
                isAlgorithmLockedForExperiment
                  ? 'Thuật toán A3 (Hybrid) được cố định trong phiên thực nghiệm đang diễn ra'
                  : 'Chọn thuật toán xếp hạng P5'
              }
              onChange={e => {
                if (isAlgorithmLockedForExperiment) return;
                setSelectedAlgorithm(e.target.value);
                logInteraction('FILTER', undefined, {
                  algorithm: e.target.value,
                  source: 'RECOMMENDATION_PANEL',
                  isMetaAction: true
                });
              }}
              style={{
                padding: '3px 8px',
                borderRadius: '6px',
                border: '1px solid #c4b5fd',
                backgroundColor: isAlgorithmLockedForExperiment ? '#f1f5f9' : '#ffffff',
                color: isAlgorithmLockedForExperiment ? '#64748b' : '#5b21b6',
                fontSize: '11.5px',
                fontWeight: 700,
                cursor: isAlgorithmLockedForExperiment ? 'not-allowed' : 'pointer'
              }}
            >
              {ALGORITHM_OPTIONS.map(opt => (
                <option key={opt.code} value={opt.code}>
                  {opt.label}
                </option>
              ))}
            </select>
          )}

          <button
            onClick={() => handlePreview(items[0])}
            title="Xem trước bố cục D2 thích ứng (không ghi đè DB)"
            style={{
              padding: '4px 9px',
              borderRadius: '6px',
              backgroundColor: '#7c3aed',
              color: '#ffffff',
              border: '1px solid #6d28d9',
              fontSize: '11px',
              fontWeight: 700,
              cursor: 'pointer',
              display: 'inline-flex',
              alignItems: 'center',
              gap: '4px'
            }}
          >
            <Eye size={12} />
            <span>Xem trước D2</span>
          </button>

          <button
            onClick={() => fetchRecommendationsAndFeedbacks(true)}
            disabled={hasActiveExperimentSession && items.length === 0}
            title={
              hasActiveExperimentSession && items.length === 0
                ? 'Đang ở trạng thái khởi đầu (cold-start) trong phiên thực nghiệm kiểm soát'
                : 'Tính toán lại xếp hạng mới'
            }
            style={{
              padding: '4px 7px',
              borderRadius: '6px',
              backgroundColor: hasActiveExperimentSession && items.length === 0 ? '#f1f5f9' : '#ede9fe',
              color: hasActiveExperimentSession && items.length === 0 ? '#94a3b8' : '#6d28d9',
              border: '1px solid #ddd6fe',
              cursor: hasActiveExperimentSession && items.length === 0 ? 'not-allowed' : 'pointer',
              display: 'inline-flex',
              alignItems: 'center'
            }}
          >
            <RefreshCw size={12} />
          </button>
        </div>
      </div>

      {/* Recommendations List */}
      {isLoading ? (
        <div style={{ padding: '20px', textAlign: 'center', fontSize: '12.5px', color: '#64748b' }}>
          Đang xếp hạng Widget theo thuật toán {selectedAlgorithm}...
        </div>
      ) : items.length === 0 ? (
        <div style={{ padding: '20px', textAlign: 'center', fontSize: '12.5px', color: '#64748b' }}>
          Chưa có gợi ý nào cho vai trò hiện tại.
        </div>
      ) : (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
          {items.slice(0, 4).map(item => {
            const localStatus = respondedStatuses[item.recommendationId] || item.status;
            const isPinnedInGrid = widgets.some(w => w.code === item.widgetCode && w.isPinned && w.isVisible);
            const isPreviewingThis = previewState?.recommendationId === item.recommendationId;
            const existingEval = submittedEvals[item.recommendationId];
            const isEvalExpanded = expandedEvalId === item.recommendationId;
            const draft = getOrInitDraft(item.recommendationId);

            return (
              <div
                key={item.recommendationId}
                data-rec-id={item.recommendationId}
                ref={el => {
                  cardRefs.current[item.recommendationId] = el;
                }}
                style={{
                  backgroundColor: isPreviewingThis ? '#f5f3ff' : '#ffffff',
                  border: isPreviewingThis ? '1.5px solid #7c3aed' : '1px solid #e2e8f0',
                  borderRadius: '10px',
                  padding: '10px 12px',
                  display: 'flex',
                  flexDirection: 'column',
                  gap: '6px',
                  opacity: localStatus === 'REJECTED' ? 0.55 : 1
                }}
              >
                <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: '8px' }}>
                  <div style={{ display: 'flex', alignItems: 'center', gap: '8px', minWidth: 0 }}>
                    <span
                      style={{
                        fontFamily: 'monospace',
                        fontSize: '11px',
                        fontWeight: 800,
                        padding: '2px 6px',
                        borderRadius: '5px',
                        backgroundColor: '#ede9fe',
                        color: '#6d28d9',
                        flexShrink: 0
                      }}
                    >
                      #{item.rank ?? 1} • {item.widgetCode}
                    </span>
                    <span
                      style={{
                        fontSize: '12.5px',
                        fontWeight: 700,
                        color: '#0f172a',
                        whiteSpace: 'nowrap',
                        overflow: 'hidden',
                        textOverflow: 'ellipsis'
                      }}
                    >
                      {item.widgetTitle}
                    </span>
                  </div>

                  {showExplanations && apiShowExplanations && item.matchPercentage != null && item.score != null && (
                    <span
                      style={{
                        fontSize: '11px',
                        fontWeight: 800,
                        padding: '2px 8px',
                        borderRadius: '9999px',
                        backgroundColor: '#ecfdf5',
                        color: '#059669',
                        flexShrink: 0
                      }}
                    >
                      {item.matchPercentage}% (S={item.score.toFixed(2)})
                    </span>
                  )}
                </div>

                {/* Lời giải thích (Recommendation Explanation) – controlled by ExperimentSession.ShowExplanations & Backend API (Batch F / RQ4) */}
                {showExplanations && apiShowExplanations && Boolean(item.reason && item.reason.trim()) && (
                  <>
                <div
                  style={{
                    fontSize: '11.5px',
                    color: '#334155',
                    lineHeight: 1.4,
                    padding: '6px 9px',
                    borderRadius: '7px',
                    backgroundColor: '#f8fafc',
                    borderLeft: '3px solid #7c3aed'
                  }}
                >
                  <strong>Giải thích (Explanation):</strong> {item.reason}
                </div>

                {/* P7.1: Trạng thái đã đánh giá hoặc nút mở biểu mẫu đánh giá Explanation */}
                {existingEval ? (
                  <div
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      flexWrap: 'wrap',
                      gap: '6px',
                      padding: '5px 9px',
                      borderRadius: '7px',
                      backgroundColor: '#ecfdf5',
                      border: '1px solid #a7f3d0',
                      fontSize: '11px',
                      color: '#065f46'
                    }}
                  >
                    <div style={{ display: 'flex', alignItems: 'center', gap: '5px', fontWeight: 700 }}>
                      <CheckCircle2 size={12} color="#059669" />
                      <span>
                        Đã đánh giá giải thích: Hữu ích {existingEval.usefulnessScore}/5 • Tin tưởng {existingEval.trustScore}/5
                      </span>
                    </div>
                    {existingEval.comment && (
                      <span style={{ fontStyle: 'italic', color: '#047857' }}>"{existingEval.comment}"</span>
                    )}
                  </div>
                ) : (
                  <div>
                    {!isEvalExpanded ? (
                      <button
                        onClick={() => setExpandedEvalId(item.recommendationId)}
                        style={{
                          padding: '3px 8px',
                          borderRadius: '6px',
                          backgroundColor: '#faf5ff',
                          border: '1px dashed #c4b5fd',
                          color: '#6d28d9',
                          fontSize: '11px',
                          fontWeight: 700,
                          cursor: 'pointer',
                          display: 'inline-flex',
                          alignItems: 'center',
                          gap: '4px'
                        }}
                      >
                        <MessageSquare size={11} />
                        <span>Đánh giá mức độ hữu ích & tin tưởng của lời giải thích (P7.1)</span>
                      </button>
                    ) : (
                      <div
                        style={{
                          padding: '10px',
                          borderRadius: '8px',
                          backgroundColor: '#faf5ff',
                          border: '1px solid #d8b4fe',
                          display: 'flex',
                          flexDirection: 'column',
                          gap: '8px'
                        }}
                      >
                        <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
                          <span style={{ fontSize: '11.5px', fontWeight: 800, color: '#5b21b6' }}>
                            Đánh giá Lời giải thích (RQ4/H4 – Thang 1 đến 5)
                          </span>
                          <button
                            onClick={() => setExpandedEvalId(null)}
                            style={{
                              background: 'none',
                              border: 'none',
                              color: '#64748b',
                              cursor: 'pointer',
                              fontSize: '11px',
                              fontWeight: 700
                            }}
                          >
                            Đóng
                          </button>
                        </div>

                        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(180px, 1fr))', gap: '8px' }}>
                          {/* Usefulness Score 1..5 */}
                          <div style={{ display: 'flex', flexDirection: 'column', gap: '4px' }}>
                            <label style={{ fontSize: '11px', fontWeight: 700, color: '#334155' }}>
                              1. Mức độ hữu ích (Usefulness: {draft.usefulnessScore}/5)
                            </label>
                            <div style={{ display: 'flex', gap: '4px' }}>
                              {[1, 2, 3, 4, 5].map(score => (
                                <button
                                  key={score}
                                  type="button"
                                  onClick={() => updateDraft(item.recommendationId, { usefulnessScore: score })}
                                  style={{
                                    flex: 1,
                                    padding: '4px 0',
                                    borderRadius: '5px',
                                    border: draft.usefulnessScore === score ? '1.5px solid #7c3aed' : '1px solid #cbd5e1',
                                    backgroundColor: draft.usefulnessScore === score ? '#7c3aed' : '#ffffff',
                                    color: draft.usefulnessScore === score ? '#ffffff' : '#334155',
                                    fontSize: '11px',
                                    fontWeight: 700,
                                    cursor: 'pointer'
                                  }}
                                >
                                  {score}
                                </button>
                              ))}
                            </div>
                          </div>

                          {/* Trust Score 1..5 */}
                          <div style={{ display: 'flex', flexDirection: 'column', gap: '4px' }}>
                            <label style={{ fontSize: '11px', fontWeight: 700, color: '#334155' }}>
                              2. Mức độ tin tưởng (Trust: {draft.trustScore}/5)
                            </label>
                            <div style={{ display: 'flex', gap: '4px' }}>
                              {[1, 2, 3, 4, 5].map(score => (
                                <button
                                  key={score}
                                  type="button"
                                  onClick={() => updateDraft(item.recommendationId, { trustScore: score })}
                                  style={{
                                    flex: 1,
                                    padding: '4px 0',
                                    borderRadius: '5px',
                                    border: draft.trustScore === score ? '1.5px solid #059669' : '1px solid #cbd5e1',
                                    backgroundColor: draft.trustScore === score ? '#059669' : '#ffffff',
                                    color: draft.trustScore === score ? '#ffffff' : '#334155',
                                    fontSize: '11px',
                                    fontWeight: 700,
                                    cursor: 'pointer'
                                  }}
                                >
                                  {score}
                                </button>
                              ))}
                            </div>
                          </div>
                        </div>

                        <input
                          type="text"
                          value={draft.comment}
                          onChange={e => updateDraft(item.recommendationId, { comment: e.target.value })}
                          placeholder="Nhận xét thêm về lời giải thích này (tùy chọn)..."
                          maxLength={500}
                          style={{
                            width: '100%',
                            padding: '6px 9px',
                            borderRadius: '6px',
                            border: '1px solid #cbd5e1',
                            fontSize: '11.5px',
                            backgroundColor: '#ffffff',
                            color: '#0f172a'
                          }}
                        />

                        {draft.errorMessage && (
                          <div style={{ display: 'flex', alignItems: 'center', gap: '4px', color: '#dc2626', fontSize: '11px', fontWeight: 600 }}>
                            <AlertCircle size={12} />
                            <span>{draft.errorMessage}</span>
                          </div>
                        )}

                        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '6px' }}>
                          <button
                            type="button"
                            disabled={draft.isSubmitting}
                            onClick={() => handleSubmitExplanationEval(item)}
                            style={{
                              padding: '5px 12px',
                              borderRadius: '6px',
                              backgroundColor: '#7c3aed',
                              color: '#ffffff',
                              border: 'none',
                              fontSize: '11.5px',
                              fontWeight: 700,
                              cursor: draft.isSubmitting ? 'not-allowed' : 'pointer'
                            }}
                          >
                            {draft.isSubmitting ? 'Đang lưu...' : 'Gửi đánh giá giải thích'}
                          </button>
                        </div>
                      </div>
                    )}
                  </div>
                )}
                  </>
                )}

                <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', paddingTop: '2px', flexWrap: 'wrap', gap: '6px' }}>
                  <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
                    <button
                      onClick={() => {
                        giveWidgetFeedback(item.widgetCode, 'LIKE');
                        setTimeout(() => fetchRecommendationsAndFeedbacks(true), 250);
                      }}
                      title="Thích widget này (+Explicit Score)"
                      style={{
                        padding: '3px 7px',
                        borderRadius: '6px',
                        backgroundColor: '#f8fafc',
                        border: '1px solid #e2e8f0',
                        color: '#059669',
                        fontSize: '11px',
                        cursor: 'pointer',
                        display: 'inline-flex',
                        alignItems: 'center',
                        gap: '3px'
                      }}
                    >
                      <ThumbsUp size={11} />
                      <span>Thích</span>
                    </button>

                    <button
                      onClick={() => {
                        giveWidgetFeedback(item.widgetCode, 'DISLIKE');
                        setTimeout(() => fetchRecommendationsAndFeedbacks(true), 250);
                      }}
                      title="Không thích widget này (-Explicit Score)"
                      style={{
                        padding: '3px 7px',
                        borderRadius: '6px',
                        backgroundColor: '#f8fafc',
                        border: '1px solid #e2e8f0',
                        color: '#dc2626',
                        fontSize: '11px',
                        cursor: 'pointer',
                        display: 'inline-flex',
                        alignItems: 'center',
                        gap: '3px'
                      }}
                    >
                      <ThumbsDown size={11} />
                    </button>
                  </div>

                  <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
                    <button
                      onClick={() => handlePreview(item)}
                      title="Xem trước bố cục D2 nếu áp dụng gợi ý này"
                      style={{
                        padding: '4px 8px',
                        borderRadius: '6px',
                        backgroundColor: '#f3e8ff',
                        color: '#6d28d9',
                        border: '1px solid #d8b4fe',
                        fontSize: '11px',
                        fontWeight: 700,
                        display: 'inline-flex',
                        alignItems: 'center',
                        gap: '4px',
                        cursor: 'pointer'
                      }}
                    >
                      <Eye size={11} />
                      <span>Xem trước</span>
                    </button>

                    <button
                      onClick={() => handleAccept(item)}
                      style={{
                        padding: '4px 10px',
                        borderRadius: '6px',
                        backgroundColor: localStatus === 'ACCEPTED' || isPinnedInGrid ? '#dcfce7' : '#6366f1',
                        color: localStatus === 'ACCEPTED' || isPinnedInGrid ? '#15803d' : '#ffffff',
                        fontSize: '11.5px',
                        fontWeight: 700,
                        display: 'inline-flex',
                        alignItems: 'center',
                        gap: '4px',
                        cursor: 'pointer'
                      }}
                    >
                      <Check size={12} />
                      <span>{localStatus === 'ACCEPTED' ? 'Đã áp dụng D2' : 'Áp dụng'}</span>
                    </button>

                    {localStatus !== 'REJECTED' && (
                      <button
                        onClick={() => handleReject(item)}
                        title="Từ chối đề xuất này"
                        style={{
                          padding: '4px 8px',
                          borderRadius: '6px',
                          backgroundColor: '#fee2e2',
                          color: '#b91c1c',
                          fontSize: '11.5px',
                          fontWeight: 700,
                          display: 'inline-flex',
                          alignItems: 'center',
                          cursor: 'pointer'
                        }}
                      >
                        <X size={12} />
                      </button>
                    )}
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
};
