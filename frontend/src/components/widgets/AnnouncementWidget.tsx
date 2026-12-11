import React from 'react';
import { Bell, Megaphone, Info, CheckCircle2, ArrowRight } from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';
import { NotificationItemDto } from '../../api';

export interface AnnouncementWidgetProps {
  notifications?: NotificationItemDto[];
}

export const AnnouncementWidget: React.FC<AnnouncementWidgetProps> = ({ notifications = [] }) => {
  const { logInteraction } = useDashboard();

  const items = notifications.map((n, idx) => {
    const palette = [
      { icon: Megaphone, iconColor: '#ef4444', iconBg: '#fef2f2' },
      { icon: Info, iconColor: '#2563eb', iconBg: '#eff6ff' },
      { icon: CheckCircle2, iconColor: '#10b981', iconBg: '#ecfdf5' }
    ][idx % 3];
    const formattedTime = n.createdAt
      ? new Date(n.createdAt).toLocaleDateString('vi-VN')
      : '';
    return {
      ...palette,
      title: n.title,
      subtitle: n.content,
      time: formattedTime
    };
  });

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '10px' }}>
      {/* Header */}
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
          <div
            style={{
              width: '26px',
              height: '26px',
              borderRadius: '6px',
              backgroundColor: '#eff6ff',
              color: '#2563eb',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              flexShrink: 0
            }}
          >
            <Bell size={16} />
          </div>
          <h3 style={{ fontSize: '14.5px', fontWeight: 700, color: 'var(--text-heading)', margin: 0 }}>
            Thông báo quan trọng ({items.length})
          </h3>
        </div>

        <button
          onClick={() => logInteraction('CLICK', 'W14')}
          style={{
            fontSize: '12px',
            color: '#2563eb',
            fontWeight: 600,
            display: 'flex',
            alignItems: 'center',
            gap: '3px',
            backgroundColor: 'transparent',
            border: 'none',
            cursor: 'pointer'
          }}
        >
          <span>Xem tất cả</span>
          <ArrowRight size={13} />
        </button>
      </div>

      {/* Announcement Items */}
      {items.length === 0 ? (
        <div
          style={{
            padding: '18px 12px',
            textAlign: 'center',
            color: 'var(--text-muted)',
            fontSize: '12px',
            backgroundColor: 'var(--bg-body)',
            borderRadius: '10px',
            border: '1px dashed var(--border-card)'
          }}
        >
          Chưa có thông báo học vụ mới trong phạm vi vai trò của bạn.
        </div>
      ) : (
      <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
        {items.map((item, i) => {
          const Icon = item.icon;
          return (
            <div
              key={i}
              style={{
                display: 'flex',
                alignItems: 'flex-start',
                justifyContent: 'space-between',
                padding: '9px 12px',
                borderRadius: '11px',
                backgroundColor: 'var(--bg-body)',
                border: '1px solid var(--border-card)',
                gap: '10px'
              }}
            >
              <div style={{ display: 'flex', alignItems: 'flex-start', gap: '10px', minWidth: 0 }}>
                <div
                  style={{
                    width: '34px',
                    height: '34px',
                    borderRadius: '9px',
                    backgroundColor: item.iconBg,
                    color: item.iconColor,
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'center',
                    flexShrink: 0,
                    marginTop: '1px'
                  }}
                >
                  <Icon size={17} />
                </div>
                <div style={{ minWidth: 0 }}>
                  <div style={{ fontSize: '12.5px', fontWeight: 700, color: 'var(--text-heading)' }}>
                    {item.title}
                  </div>
                  <div style={{ fontSize: '11.5px', color: 'var(--text-muted)', marginTop: '2px', lineHeight: 1.35 }}>
                    {item.subtitle}
                  </div>
                </div>
              </div>

              <span style={{ fontSize: '10.5px', color: '#94a3b8', fontWeight: 600, whiteSpace: 'nowrap', flexShrink: 0 }}>
                {item.time}
              </span>
            </div>
          );
        })}
      </div>
      )}
    </div>
  );
};
