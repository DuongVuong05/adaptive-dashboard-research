import React from 'react';
import { Pin, EyeOff, ThumbsUp, ThumbsDown } from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';

interface WidgetWrapperProps {
  widgetCode: string;
  title: string;
  subtitle?: string;
  isPinned?: boolean;
  children: React.ReactNode;
  headerAction?: React.ReactNode;
}

export const WidgetWrapper: React.FC<WidgetWrapperProps> = ({
  widgetCode,
  title,
  subtitle,
  isPinned = false,
  children,
  headerAction
}) => {
  const { togglePinWidget, hideWidget, giveWidgetFeedback, logInteraction, widgets } = useDashboard();

  const currentInstance = widgets.find(w => w.code === widgetCode);
  const feedback = currentInstance?.lastFeedback;

  return (
    <div
      className="ui-card"
      style={{
        padding: '22px 24px',
        display: 'flex',
        flexDirection: 'column',
        gap: '16px',
        position: 'relative'
      }}
      onClick={() => logInteraction('CLICK', widgetCode)}
    >
      {/* Widget Header */}
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
          {isPinned && (
            <div
              title="Widget đã được ghim ưu tiên"
              style={{
                display: 'flex',
                alignItems: 'center',
                color: '#2563eb'
              }}
            >
              <Pin size={16} fill="#2563eb" />
            </div>
          )}
          <div>
            <h3 style={{ fontSize: '16px', fontWeight: 700, color: '#0f172a' }}>
              {title}
            </h3>
            {subtitle && (
              <p style={{ fontSize: '12px', color: '#64748b', fontWeight: 500 }}>
                {subtitle}
              </p>
            )}
          </div>
        </div>

        {/* Action Toolbar */}
        <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
          {headerAction}

          {/* Explicit Feedback buttons (Research requirement) */}
          <div
            style={{
              display: 'flex',
              alignItems: 'center',
              backgroundColor: '#f8fafc',
              borderRadius: '8px',
              padding: '2px 4px',
              border: '1px solid #f1f5f9'
            }}
          >
            <button
              onClick={e => {
                e.stopPropagation();
                giveWidgetFeedback(widgetCode, 'LIKE');
              }}
              style={{
                padding: '4px',
                borderRadius: '4px',
                color: feedback === 'LIKE' ? '#10b981' : '#94a3b8'
              }}
              title="Thích widget này (Explicit Positive Feedback)"
            >
              <ThumbsUp size={14} fill={feedback === 'LIKE' ? '#10b981' : 'none'} />
            </button>
            <button
              onClick={e => {
                e.stopPropagation();
                giveWidgetFeedback(widgetCode, 'DISLIKE');
              }}
              style={{
                padding: '4px',
                borderRadius: '4px',
                color: feedback === 'DISLIKE' ? '#ef4444' : '#94a3b8'
              }}
              title="Không thích widget này (Explicit Negative Feedback)"
            >
              <ThumbsDown size={14} fill={feedback === 'DISLIKE' ? '#ef4444' : 'none'} />
            </button>
          </div>

          {/* Pin/Unpin */}
          <button
            onClick={e => {
              e.stopPropagation();
              togglePinWidget(widgetCode);
            }}
            style={{
              padding: '6px',
              borderRadius: '8px',
              color: isPinned ? '#2563eb' : '#94a3b8',
              backgroundColor: isPinned ? '#eff6ff' : 'transparent'
            }}
            title={isPinned ? 'Bỏ ghim widget' : 'Ghim widget (bảo vệ khỏi thuật toán sắp xếp)'}
          >
            <Pin size={15} fill={isPinned ? '#2563eb' : 'none'} />
          </button>

          {/* Hide widget */}
          <button
            onClick={e => {
              e.stopPropagation();
              hideWidget(widgetCode);
            }}
            style={{
              padding: '6px',
              borderRadius: '8px',
              color: '#94a3b8'
            }}
            title="Ẩn widget khỏi Dashboard"
          >
            <EyeOff size={15} />
          </button>
        </div>
      </div>

      {/* Widget Body Content */}
      <div style={{ flex: 1 }}>{children}</div>
    </div>
  );
};
