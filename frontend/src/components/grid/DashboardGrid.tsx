import React, { useMemo } from 'react';
import { Responsive, WidthProvider, Layout } from 'react-grid-layout';
import 'react-grid-layout/css/styles.css';
import 'react-resizable/css/styles.css';
import {
  GripVertical,
  Pin,
  EyeOff,
  Eye,
  Lock,
  Save,
  Undo2,
  RotateCcw,
  ShieldCheck,
  Sparkles,
  Inbox,
  Loader2,
  Check,
  X,
  ArrowRight,
  ThumbsUp,
  ThumbsDown,
  AlertTriangle
} from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';
import { WidgetRenderer, WidgetRendererProps } from './WidgetRenderer';
import { RecommendationCard } from '../widgets/RecommendationCard';
import { CANONICAL_WIDGET_TITLES } from '../../mock/data';

const ResponsiveGridLayout = WidthProvider(Responsive);

export interface DashboardGridProps {
  overview: WidgetRendererProps['overview'];
  statistics?: WidgetRendererProps['statistics'];
  assignmentsData?: WidgetRendererProps['assignmentsData'];
  isDataLoading?: boolean;
}

export const DashboardGrid: React.FC<DashboardGridProps> = ({
  overview,
  statistics,
  assignmentsData,
  isDataLoading = false
}) => {
  const {
    widgets,
    dashboardMode,
    layoutVersion,
    canUndoLayout,
    isLayoutLocked,
    isLoading: isLayoutLoading,
    logInteraction,
    togglePinWidget,
    hideWidget,
    showWidget,
    giveWidgetFeedback,
    updateGridLayout,
    saveCurrentLayout,
    undoLayout,
    resetLayout,
    isPreviewMode,
    previewState,
    previewViewTab,
    setPreviewViewTab,
    acceptRecommendationAndApplyD2,
    rejectRecommendationPreview,
    cancelRecommendationPreview,
    telemetrySyncWarning
  } = useDashboard();

  // DEC-01: Only D2 (Adaptive Dashboard) permits layout editing (drag, resize, pin, hide, save, undo)
  const isEditable = dashboardMode === 'D2' && !isLayoutLocked && !isPreviewMode;
  const isGridLoading = Boolean(isLayoutLoading || isDataLoading);

  const visibleWidgets = useMemo(() => widgets.filter(w => w.isVisible), [widgets]);
  const hiddenWidgets = useMemo(() => widgets.filter(w => !w.isVisible), [widgets]);

  const previewChangesByCode = useMemo(() => {
    const map = new Map<string, { changeType: string; summary: string; rank: number; score: number | null }>();
    if (previewState?.changes) {
      for (const ch of previewState.changes) {
        map.set(ch.widgetCode, {
          changeType: ch.changeType,
          summary: ch.summary,
          rank: ch.rank,
          score: ch.score
        });
      }
    }
    return map;
  }, [previewState]);

  const rglLayouts = useMemo(() => {
    // Check if row y=0 only has 2 items with width 4 each (e.g., W01 4x3 at x=0 and W02 4x3 at x=4)
    const rowZeroItems = visibleWidgets.filter((w, idx) => (w.posY ?? Math.floor(idx / 2) * 4) === 0);
    const shouldExpandRowZero =
      rowZeroItems.length === 2 &&
      rowZeroItems.every(item => (item.width ?? item.gridSpan ?? 6) === 4);

    const rawLgLayout: Layout[] = visibleWidgets.map((w, idx) => {
      const rawX = w.posX ?? (idx % 2) * 6;
      const rawY = w.posY ?? Math.floor(idx / 2) * 4;
      let rawW = Math.max(w.minWidth ?? 3, Math.min(12, w.width ?? w.gridSpan ?? 6));
      const rawH = Math.max(w.minHeight ?? 3, Math.max(4, w.height ?? 4));
      let adjX = rawX;

      if (shouldExpandRowZero && rawY === 0) {
        rawW = 6;
        adjX = rawX === 0 ? 0 : 6;
      }

      return {
        i: w.code,
        x: adjX,
        y: rawY,
        w: rawW,
        h: rawH,
        minW: w.minWidth ?? 3,
        minH: w.minHeight ?? 2,
        maxW: 12,
        static: !isEditable
      };
    });

    // Vertically compact layout deterministically so static items (D0/D1) never leave
    // an empty top gap or between-row void when earlier rows are shifted/hidden.
    const sortedForCompact = [...rawLgLayout].sort((a, b) => a.y - b.y || a.x - b.x);
    const placed: Layout[] = [];
    for (const item of sortedForCompact) {
      let y = 0;
      while (
        placed.some(
          p =>
            item.x < p.x + p.w &&
            item.x + item.w > p.x &&
            y < p.y + p.h &&
            y + item.h > p.y
        )
      ) {
        y += 1;
      }
      placed.push({ ...item, y });
    }
    const placedByKey = new Map(placed.map(p => [p.i, p]));
    const lgLayout: Layout[] = rawLgLayout.map(item => placedByKey.get(item.i) ?? item);

    const smLayout: Layout[] = visibleWidgets.map((w, idx) => ({
      i: w.code,
      x: 0,
      y: idx * 4,
      w: 6,
      h: Math.max(w.minHeight ?? 2, Math.max(4, w.height ?? 4)),
      minW: 3,
      minH: 2,
      static: !isEditable
    }));

    const xsLayout: Layout[] = visibleWidgets.map((w, idx) => ({
      i: w.code,
      x: 0,
      y: idx * 4,
      w: 1,
      h: Math.max(w.minHeight ?? 2, Math.max(4, w.height ?? 4)),
      minW: 1,
      minH: 2,
      static: !isEditable
    }));

    return {
      lg: lgLayout,
      md: lgLayout,
      sm: smLayout,
      xs: xsLayout,
      xxs: xsLayout
    };
  }, [visibleWidgets, isEditable]);

  const handleDragStop = (
    currentLayout: Layout[],
    oldItem: Layout,
    newItem: Layout
  ) => {
    if (!isEditable) return;
    if (oldItem.x === newItem.x && oldItem.y === newItem.y) return;

    logInteraction('MOVE', newItem.i, {
      from: { x: oldItem.x, y: oldItem.y, w: oldItem.w, h: oldItem.h },
      to: { x: newItem.x, y: newItem.y, w: newItem.w, h: newItem.h },
      mode: dashboardMode
    });

    updateGridLayout(
      currentLayout.map(l => ({
        widgetCode: l.i,
        posX: l.x,
        posY: l.y,
        width: l.w,
        height: l.h
      })),
      true
    );
  };

  const handleResizeStop = (
    currentLayout: Layout[],
    oldItem: Layout,
    newItem: Layout
  ) => {
    if (!isEditable) return;
    if (oldItem.w === newItem.w && oldItem.h === newItem.h) return;

    logInteraction('RESIZE', newItem.i, {
      from: { x: oldItem.x, y: oldItem.y, w: oldItem.w, h: oldItem.h },
      to: { x: newItem.x, y: newItem.y, w: newItem.w, h: newItem.h },
      mode: dashboardMode
    });

    updateGridLayout(
      currentLayout.map(l => ({
        widgetCode: l.i,
        posX: l.x,
        posY: l.y,
        width: l.w,
        height: l.h
      })),
      true
    );
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '16px' }}>
      {/* ĐỢT A (A3): cảnh báo mất đồng bộ telemetry (không nuốt im lặng) */}
      {telemetrySyncWarning && (
        <div
          style={{
            padding: '10px 14px',
            borderRadius: '10px',
            backgroundColor: '#fef2f2',
            border: '1px solid #fecaca',
            fontSize: '12.5px',
            fontWeight: 700,
            color: '#b91c1c',
            display: 'flex',
            alignItems: 'center',
            gap: '8px'
          }}
        >
          <AlertTriangle size={16} color="#dc2626" />
          <span>
            Cảnh báo: hệ thống đang không ghi nhận được dữ liệu tương tác lên máy chủ (telemetry mất đồng bộ).
            Vui lòng kiểm tra kết nối mạng — dữ liệu thực nghiệm có thể không đầy đủ.
          </span>
        </div>
      )}

      {/* P6 Preview Mode Comparison Banner (Current Layout vs Proposed D2 Layout + Accept / Reject / Cancel) */}
      {isPreviewMode && previewState && (
        <div
          className="ui-card"
          style={{
            padding: '14px 18px',
            border: '2px solid #7c3aed',
            backgroundColor: '#f5f3ff',
            display: 'flex',
            flexDirection: 'column',
            gap: '12px'
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: '10px' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
              <span
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '5px',
                  padding: '4px 10px',
                  borderRadius: '9999px',
                  backgroundColor: '#7c3aed',
                  color: '#ffffff',
                  fontSize: '12px',
                  fontWeight: 800
                }}
              >
                <Sparkles size={13} />
                <span>CHẾ ĐỘ XEM TRƯỚC BỐ CỤC THÍCH ỨNG D2 ({previewState.algorithm})</span>
              </span>

              <span style={{ fontSize: '12px', fontWeight: 700, color: '#4c1d95' }}>
                Phiên bản hiện tại: v{previewState.currentVersion} (Chưa lưu DB • Widget đã ghim & bắt buộc được bảo vệ)
              </span>
            </div>

            {/* Chuyển đổi so sánh Current Layout vs Proposed Layout & 3 nút Accept / Reject / Cancel */}
            <div style={{ display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
              <div
                style={{
                  display: 'inline-flex',
                  borderRadius: '8px',
                  border: '1px solid #c4b5fd',
                  overflow: 'hidden',
                  backgroundColor: '#ffffff'
                }}
              >
                <button
                  onClick={() => setPreviewViewTab('CURRENT')}
                  style={{
                    padding: '5px 10px',
                    fontSize: '11.5px',
                    fontWeight: 700,
                    backgroundColor: previewViewTab === 'CURRENT' ? '#ede9fe' : '#ffffff',
                    color: previewViewTab === 'CURRENT' ? '#5b21b6' : '#64748b',
                    border: 'none',
                    cursor: 'pointer'
                  }}
                >
                  Bố cục hiện tại (Current)
                </button>
                <button
                  onClick={() => setPreviewViewTab('PROPOSED')}
                  style={{
                    padding: '5px 10px',
                    fontSize: '11.5px',
                    fontWeight: 700,
                    backgroundColor: previewViewTab === 'PROPOSED' ? '#7c3aed' : '#ffffff',
                    color: previewViewTab === 'PROPOSED' ? '#ffffff' : '#64748b',
                    border: 'none',
                    cursor: 'pointer'
                  }}
                >
                  Bố cục đề xuất D2 (Proposed)
                </button>
              </div>

              {previewState.recommendationId && (
                <button
                  onClick={() => acceptRecommendationAndApplyD2(previewState.recommendationId!, previewState.algorithm)}
                  style={{
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: '5px',
                    padding: '6px 12px',
                    borderRadius: '8px',
                    backgroundColor: '#16a34a',
                    color: '#ffffff',
                    fontSize: '12px',
                    fontWeight: 700,
                    border: 'none',
                    cursor: 'pointer'
                  }}
                >
                  <Check size={13} />
                  <span>Chấp nhận áp dụng D2 (Accept)</span>
                </button>
              )}

              <button
                onClick={() => rejectRecommendationPreview(previewState.recommendationId || undefined)}
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '5px',
                  padding: '6px 11px',
                  borderRadius: '8px',
                  backgroundColor: '#fee2e2',
                  color: '#b91c1c',
                  fontSize: '12px',
                  fontWeight: 700,
                  border: '1px solid #fecaca',
                  cursor: 'pointer'
                }}
              >
                <X size={13} />
                <span>Từ chối (Reject)</span>
              </button>

              <button
                onClick={cancelRecommendationPreview}
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '5px',
                  padding: '6px 11px',
                  borderRadius: '8px',
                  backgroundColor: '#ffffff',
                  color: '#334155',
                  fontSize: '12px',
                  fontWeight: 700,
                  border: '1px solid #cbd5e1',
                  cursor: 'pointer'
                }}
              >
                <span>Hủy xem trước (Cancel)</span>
              </button>
            </div>
          </div>

          {/* Tóm tắt so sánh thay đổi vị trí Current vs Proposed */}
          {previewState.changes && previewState.changes.length > 0 && (
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: '8px' }}>
              {previewState.changes.map(ch => {
                const isMoved = ch.oldPosX !== ch.newPosX || ch.oldPosY !== ch.newPosY;
                const badgeBg =
                  ch.changeType === 'LOCKED_PINNED'
                    ? '#dbeafe'
                    : ch.changeType === 'PROMOTED' || ch.changeType === 'SHOWN'
                    ? '#dcfce7'
                    : '#ffffff';
                const badgeColor =
                  ch.changeType === 'LOCKED_PINNED'
                    ? '#1e40af'
                    : ch.changeType === 'PROMOTED' || ch.changeType === 'SHOWN'
                    ? '#166534'
                    : '#475569';

                return (
                  <div
                    key={ch.widgetCode}
                    style={{
                      display: 'inline-flex',
                      alignItems: 'center',
                      gap: '6px',
                      padding: '4px 10px',
                      borderRadius: '8px',
                      backgroundColor: badgeBg,
                      color: badgeColor,
                      border: '1px solid #e2e8f0',
                      fontSize: '11.5px',
                      fontWeight: 600
                    }}
                  >
                    <span style={{ fontFamily: 'monospace', fontWeight: 800 }}>{ch.widgetCode}</span>
                    {ch.changeType === 'LOCKED_PINNED' ? (
                      <span>Đã ghim cố định ({ch.newPosX},{ch.newPosY})</span>
                    ) : isMoved ? (
                      <span style={{ display: 'inline-flex', alignItems: 'center', gap: '3px' }}>
                        ({ch.oldPosX},{ch.oldPosY}) <ArrowRight size={11} /> ({ch.newPosX},{ch.newPosY}) • #{ch.rank}
                      </span>
                    ) : (
                      <span>Giữ ({ch.newPosX},{ch.newPosY}) • #{ch.rank}</span>
                    )}
                  </div>
                );
              })}
            </div>
          )}
        </div>
      )}

      {/* Thanh điều khiển Bố cục Grid (D0 / D1 / D2) */}
      <div
        className="ui-card"
        style={{
          padding: '12px 18px',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          flexWrap: 'wrap',
          gap: '12px'
        }}
      >
        <div style={{ display: 'flex', alignItems: 'center', gap: '10px', flexWrap: 'wrap' }}>
          {!isEditable ? (
            <span
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: '6px',
                padding: '4px 10px',
                borderRadius: '9999px',
                backgroundColor: '#fef3c7',
                color: '#b45309',
                fontSize: '12px',
                fontWeight: 700
              }}
            >
              <Lock size={13} />
              <span>
                {isPreviewMode
                  ? `Đang xem trước (${previewViewTab === 'PROPOSED' ? 'Bố cục đề xuất D2' : 'Bố cục hiện tại'})`
                  : dashboardMode === 'D1'
                  ? 'Chế độ D1 – Bố cục theo vai trò (Khóa chỉnh sửa & cá nhân hóa)'
                  : 'Chế độ D0 – Bố cục cố định (Khóa kéo thả & thay đổi kích thước)'}
              </span>
            </span>
          ) : (
            <span
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: '6px',
                padding: '4px 10px',
                borderRadius: '9999px',
                backgroundColor: '#eff6ff',
                color: '#1d4ed8',
                fontSize: '12px',
                fontWeight: 700
              }}
            >
              <Sparkles size={13} />
              <span>
                Chế độ {dashboardMode} – Kéo thanh tiêu đề để di chuyển (MOVE), kéo góc phải dưới để đổi kích thước (RESIZE)
              </span>
            </span>
          )}

          <span
            style={{
              fontSize: '11.5px',
              fontWeight: 700,
              color: 'var(--text-muted)',
              padding: '3px 9px',
              borderRadius: '8px',
              backgroundColor: 'var(--bg-body)',
              border: '1px solid var(--border-card)'
            }}
          >
            Layout v{layoutVersion} • {visibleWidgets.length} Widgets hiển thị
          </span>
        </div>

        <div style={{ display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
          {isEditable && hiddenWidgets.map(hw => (
            <button
              key={hw.code}
              onClick={() => showWidget(hw.code)}
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: '4px',
                padding: '4px 10px',
                borderRadius: '8px',
                backgroundColor: '#f1f5f9',
                color: '#334155',
                border: '1px solid #cbd5e1',
                fontSize: '11.5px',
                fontWeight: 600,
                cursor: 'pointer'
              }}
            >
              <Eye size={12} />
              <span>Hiện {hw.code}</span>
            </button>
          ))}

          {dashboardMode === 'D2' && !isLayoutLocked && (
            <>
              <button
                onClick={saveCurrentLayout}
                disabled={isPreviewMode}
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '5px',
                  padding: '5px 12px',
                  borderRadius: '8px',
                  backgroundColor: isPreviewMode ? '#94a3b8' : '#2563eb',
                  color: '#ffffff',
                  fontSize: '12px',
                  fontWeight: 600,
                  cursor: isPreviewMode ? 'not-allowed' : 'pointer'
                }}
              >
                <Save size={13} />
                <span>Lưu bố cục</span>
              </button>

              <button
                onClick={undoLayout}
                disabled={!canUndoLayout}
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '5px',
                  padding: '5px 12px',
                  borderRadius: '8px',
                  backgroundColor: canUndoLayout ? '#eff6ff' : '#f1f5f9',
                  color: canUndoLayout ? '#1d4ed8' : '#94a3b8',
                  border: '1px solid #bfdbfe',
                  fontSize: '12px',
                  fontWeight: 600,
                  cursor: canUndoLayout ? 'pointer' : 'not-allowed'
                }}
              >
                <Undo2 size={13} />
                <span>Hoàn tác (Undo)</span>
              </button>

              <button
                onClick={resetLayout}
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '5px',
                  padding: '5px 12px',
                  borderRadius: '8px',
                  backgroundColor: 'var(--bg-body)',
                  color: 'var(--text-heading)',
                  border: '1px solid var(--border-card)',
                  fontSize: '12px',
                  fontWeight: 600,
                  cursor: 'pointer'
                }}
              >
                <RotateCcw size={13} />
                <span>Mặc định {dashboardMode}</span>
              </button>
            </>
          )}
        </div>
      </div>

      {/* Trạng thái Loading / Empty / Normal Grid (BUG-P3-04) */}
      {isGridLoading ? (
        <div
          className="ui-card"
          style={{
            padding: '48px 24px',
            display: 'flex',
            flexDirection: 'column',
            alignItems: 'center',
            justifyContent: 'center',
            gap: '12px',
            textAlign: 'center',
            color: 'var(--text-muted)'
          }}
        >
          <Loader2 size={28} color="#2563eb" />
          <div style={{ fontSize: '14px', fontWeight: 700, color: 'var(--text-heading)' }}>
            Đang đồng bộ bố cục Widget ({dashboardMode}) và dữ liệu học vụ...
          </div>
          <div style={{ fontSize: '12.5px', color: 'var(--text-muted)' }}>
            Hệ thống đang tải cấu hình từ PostgreSQL.
          </div>
        </div>
      ) : visibleWidgets.length === 0 ? (
        <div
          className="ui-card"
          style={{
            padding: '48px 24px',
            display: 'flex',
            flexDirection: 'column',
            alignItems: 'center',
            justifyContent: 'center',
            gap: '12px',
            textAlign: 'center',
            border: '1px dashed var(--border-card)'
          }}
        >
          <Inbox size={40} color="var(--text-subtle)" />
          <div style={{ fontSize: '14.5px', fontWeight: 700, color: 'var(--text-heading)' }}>
            Không có Widget nào đang hiển thị trên bố cục
          </div>
          <div style={{ fontSize: '12.5px', color: 'var(--text-muted)', maxWidth: '420px' }}>
            Tất cả widget trong bố cục hiện tại đang bị ẩn hoặc chưa có dữ liệu cấu hình. Bạn có thể bật lại từng widget hoặc khôi phục bố cục mặc định theo vai trò.
          </div>
          <button
            onClick={resetLayout}
            style={{
              marginTop: '4px',
              display: 'inline-flex',
              alignItems: 'center',
              gap: '6px',
              padding: '8px 16px',
              borderRadius: '8px',
              backgroundColor: '#2563eb',
              color: '#ffffff',
              fontSize: '12.5px',
              fontWeight: 600,
              cursor: 'pointer'
            }}
          >
            <RotateCcw size={14} />
            <span>Khôi phục bố cục mặc định ({dashboardMode})</span>
          </button>
        </div>
      ) : (
        <ResponsiveGridLayout
          className="adaptive-rgl-grid"
          layouts={rglLayouts}
          breakpoints={{ lg: 1100, md: 900, sm: 680, xs: 480, xxs: 0 }}
          cols={{ lg: 12, md: 12, sm: 6, xs: 1, xxs: 1 }}
          rowHeight={116}
          margin={[16, 16]}
          containerPadding={[0, 0]}
          isDraggable={isEditable}
          isResizable={isEditable}
          draggableHandle=".widget-drag-handle"
          compactType="vertical"
          preventCollision={false}
          onDragStop={handleDragStop}
          onResizeStop={handleResizeStop}
        >
          {visibleWidgets.map(widget => {
            const previewDiff = isPreviewMode ? previewChangesByCode.get(widget.code) : undefined;
            const isPromotedInPreview =
              isPreviewMode &&
              previewViewTab === 'PROPOSED' &&
              (previewDiff?.changeType === 'PROMOTED' || previewDiff?.changeType === 'SHOWN');
            const feedback = widget.lastFeedback;

            return (
              <div
                key={widget.code}
                className="ui-card"
                // Bắt CLICK tổng quát trên nội dung widget (để các widget không có
                // nút tương tác riêng — W01/W07/W11/W12 — vẫn được đếm vào clickCount).
                // Bỏ qua click trên các phần tử tương tác đã tự ghi nhận (button/select/input/textarea/a)
                // để không đếm trùng; LIKE/DISLIKE/PIN/HIDE đã stopPropagation ở header.
                onClick={e => {
                  const target = e.target as HTMLElement;
                  if (target.closest('button, select, input, textarea, a')) {
                    return;
                  }
                  logInteraction('CLICK', widget.code);
                }}
                style={{
                  display: 'flex',
                  flexDirection: 'column',
                  overflow: 'hidden',
                  border: isPromotedInPreview
                    ? '2px solid #7c3aed'
                    : widget.isPinned
                    ? '1.5px solid #3b82f6'
                    : '1px solid var(--border-card)',
                  boxShadow: isPromotedInPreview
                    ? '0 4px 14px rgba(124, 58, 237, 0.16)'
                    : '0 2px 8px rgba(15, 23, 42, 0.05)'
                }}
              >
                {/* Thanh tiêu đề Widget (Drag Handle + Metadata + Feedback + Pin/Hide controls) */}
                <div
                  className="widget-drag-handle"
                  style={{
                    padding: '10px 14px',
                    borderBottom: '1px solid var(--border-card)',
                    backgroundColor: isPromotedInPreview ? '#f5f3ff' : 'var(--bg-body)',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'space-between',
                    gap: '8px',
                    cursor: isEditable ? 'grab' : 'default',
                    userSelect: 'none'
                  }}
                >
                  <div style={{ display: 'flex', alignItems: 'center', gap: '8px', minWidth: 0 }}>
                    {isEditable && <GripVertical size={15} color="var(--text-muted)" style={{ flexShrink: 0 }} />}
                    <span
                      style={{
                        fontFamily: 'monospace',
                        fontSize: '11px',
                        fontWeight: 800,
                        padding: '2px 7px',
                        borderRadius: '6px',
                        backgroundColor: '#eff6ff',
                        color: '#2563eb',
                        flexShrink: 0
                      }}
                    >
                      {widget.code}
                    </span>
                    <h4
                      style={{
                        margin: 0,
                        fontSize: '13.5px',
                        fontWeight: 800,
                        color: 'var(--text-heading)',
                        whiteSpace: 'nowrap',
                        overflow: 'hidden',
                        textOverflow: 'ellipsis'
                      }}
                    >
                      {widget.title || CANONICAL_WIDGET_TITLES[widget.code]}
                    </h4>
                  </div>

                  <div style={{ display: 'flex', alignItems: 'center', gap: '6px', flexShrink: 0 }}>
                    {isPreviewMode && previewDiff && (
                      <span
                        title={previewDiff.summary}
                        style={{
                          fontSize: '10.5px',
                          fontWeight: 800,
                          padding: '2px 7px',
                          borderRadius: '9999px',
                          backgroundColor:
                            previewDiff.changeType === 'LOCKED_PINNED'
                              ? '#dbeafe'
                              : previewDiff.changeType === 'PROMOTED' || previewDiff.changeType === 'SHOWN'
                              ? '#ede9fe'
                              : '#f1f5f9',
                          color:
                            previewDiff.changeType === 'LOCKED_PINNED'
                              ? '#1d4ed8'
                              : previewDiff.changeType === 'PROMOTED' || previewDiff.changeType === 'SHOWN'
                              ? '#6d28d9'
                              : '#475569'
                        }}
                      >
                        {previewDiff.changeType === 'LOCKED_PINNED'
                          ? 'Đã ghim'
                          : previewDiff.changeType === 'PROMOTED'
                          ? `Đưa lên #${previewDiff.rank}`
                          : `#${previewDiff.rank}`}
                      </span>
                    )}

                    {widget.isMandatory && (
                      <span
                        title="Widget bắt buộc đối với vai trò này"
                        style={{
                          display: 'inline-flex',
                          alignItems: 'center',
                          gap: '3px',
                          fontSize: '10.5px',
                          fontWeight: 700,
                          padding: '2px 7px',
                          borderRadius: '9999px',
                          backgroundColor: '#ecfdf5',
                          color: '#059669'
                        }}
                      >
                        <ShieldCheck size={11} />
                        <span>Bắt buộc</span>
                      </span>
                    )}

                    {/* Explicit Feedback buttons (Like / Dislike) – strictly D2 only (DEC-01) */}
                    {dashboardMode === 'D2' && (
                    <div
                      style={{
                        display: 'inline-flex',
                        alignItems: 'center',
                        backgroundColor: 'var(--bg-card)',
                        borderRadius: '6px',
                        padding: '1px 3px',
                        border: '1px solid var(--border-card)'
                      }}
                    >
                      <button
                        onClick={e => {
                          e.stopPropagation();
                          giveWidgetFeedback(widget.code, 'LIKE');
                        }}
                        title="Thích widget này (Explicit Positive Feedback)"
                        style={{
                          padding: '3px 4px',
                          borderRadius: '4px',
                          color: feedback === 'LIKE' ? '#10b981' : '#94a3b8',
                          backgroundColor: 'transparent',
                          border: 'none',
                          cursor: 'pointer',
                          display: 'inline-flex',
                          alignItems: 'center'
                        }}
                      >
                        <ThumbsUp size={12} fill={feedback === 'LIKE' ? '#10b981' : 'none'} />
                      </button>
                      <button
                        onClick={e => {
                          e.stopPropagation();
                          giveWidgetFeedback(widget.code, 'DISLIKE');
                        }}
                        title="Không thích widget này (Explicit Negative Feedback)"
                        style={{
                          padding: '3px 4px',
                          borderRadius: '4px',
                          color: feedback === 'DISLIKE' ? '#ef4444' : '#94a3b8',
                          backgroundColor: 'transparent',
                          border: 'none',
                          cursor: 'pointer',
                          display: 'inline-flex',
                          alignItems: 'center'
                        }}
                      >
                        <ThumbsDown size={12} fill={feedback === 'DISLIKE' ? '#ef4444' : 'none'} />
                      </button>
                    </div>
                    )}

                    {isEditable && (
                      <>
                        <button
                          onClick={e => {
                            e.stopPropagation();
                            togglePinWidget(widget.code);
                          }}
                          title={widget.isPinned ? 'Bỏ ghim widget' : 'Ghim cố định widget'}
                          style={{
                            padding: '4px 6px',
                            borderRadius: '6px',
                            backgroundColor: widget.isPinned ? '#dbeafe' : 'transparent',
                            color: widget.isPinned ? '#1d4ed8' : 'var(--text-muted)',
                            cursor: 'pointer',
                            display: 'inline-flex',
                            alignItems: 'center'
                          }}
                        >
                          <Pin size={13} />
                        </button>

                        {!widget.isMandatory && (
                          <button
                            onClick={e => {
                              e.stopPropagation();
                              hideWidget(widget.code);
                            }}
                            title="Ẩn widget khỏi bố cục"
                            style={{
                              padding: '4px 6px',
                              borderRadius: '6px',
                              backgroundColor: 'transparent',
                              color: 'var(--text-muted)',
                              cursor: 'pointer',
                              display: 'inline-flex',
                              alignItems: 'center'
                            }}
                          >
                            <EyeOff size={13} />
                          </button>
                        )}
                      </>
                    )}
                  </div>
                </div>

                {/* Nội dung Widget (paddingBottom 24px tránh bị che bởi resize handle ở góc phải dưới) */}
                <div style={{ padding: '14px 16px 24px 16px', flex: 1, overflowY: 'auto' }}>
                  <WidgetRenderer
                    widgetCode={widget.code}
                    overview={overview}
                    statistics={statistics}
                    assignmentsData={assignmentsData}
                  />
                </div>
              </div>
            );
          })}
        </ResponsiveGridLayout>
      )}

      {/* Bảng Đề xuất & Giải thích Thích ứng – strictly D2 only (DEC-01) */}
      {dashboardMode === 'D2' && (
        <div
          className="ui-card"
          style={{
            border: '1px solid #ddd6fe',
            borderRadius: '14px',
            overflow: 'hidden'
          }}
        >
          <RecommendationCard />
        </div>
      )}
    </div>
  );
};
