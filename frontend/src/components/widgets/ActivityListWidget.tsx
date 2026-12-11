import React from 'react';
import { Clock, ArrowRight, BarChart2, Settings, Users } from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';
import { DashboardOverviewResponseDto } from '../../api';

export interface ActivityListWidgetProps {
  mode?: 'LEADERSHIP' | 'LECTURER';
  overview?: DashboardOverviewResponseDto | null;
}

export const ActivityListWidget: React.FC<ActivityListWidgetProps> = ({ overview }) => {
  const { logInteraction } = useDashboard();

  const notifications = overview?.notifications ?? [];
  const activities = notifications.slice(0, 5).map((n, idx) => {
    const palette = [
      { icon: BarChart2, iconColor: '#2563eb', iconBg: '#eff6ff', tagBg: '#ecfdf5', tagColor: '#059669' },
      { icon: Settings, iconColor: '#8b5cf6', iconBg: '#faf5ff', tagBg: '#eff6ff', tagColor: '#2563eb' },
      { icon: Users, iconColor: '#10b981', iconBg: '#ecfdf5', tagBg: '#faf5ff', tagColor: '#7c3aed' }
    ][idx % 3];
    return {
      ...palette,
      title: n.title,
      time: n.createdAt ? new Date(n.createdAt).toLocaleDateString('vi-VN') : '',
      tag: n.category || 'Học vụ'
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
            <Clock size={16} />
          </div>
          <h3 style={{ fontSize: '14.5px', fontWeight: 700, color: 'var(--text-heading)', margin: 0 }}>
            Hoạt động hệ thống gần đây
          </h3>
        </div>

        <button
          onClick={() => logInteraction('CLICK', 'ACTIVITY_VIEW_ALL')}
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

      {/* Activity Items */}
      {activities.length === 0 ? (
        <div
          style={{
            padding: '16px 12px',
            textAlign: 'center',
            color: 'var(--text-muted)',
            fontSize: '12px',
            backgroundColor: 'var(--bg-body)',
            borderRadius: '10px',
            border: '1px dashed var(--border-card)'
          }}
        >
          Chưa có hoạt động học vụ mới được ghi nhận.
        </div>
      ) : (
      <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
        {activities.map((item, i) => {
          const Icon = item.icon;
          return (
            <div
              key={i}
              style={{
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'space-between',
                padding: '9px 12px',
                borderRadius: '11px',
                backgroundColor: 'var(--bg-body)',
                border: '1px solid var(--border-card)',
                gap: '10px'
              }}
            >
              <div style={{ display: 'flex', alignItems: 'center', gap: '10px', minWidth: 0 }}>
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
                    flexShrink: 0
                  }}
                >
                  <Icon size={17} />
                </div>
                <div style={{ minWidth: 0 }}>
                  <div style={{ fontSize: '12.5px', fontWeight: 600, color: 'var(--text-heading)' }}>
                    {item.title}
                  </div>
                  <div style={{ fontSize: '11px', color: 'var(--text-muted)' }}>
                    {item.time}
                  </div>
                </div>
              </div>

              <span
                style={{
                  fontSize: '10.5px',
                  fontWeight: 700,
                  padding: '3px 9px',
                  borderRadius: '9999px',
                  backgroundColor: item.tagBg,
                  color: item.tagColor,
                  whiteSpace: 'nowrap',
                  flexShrink: 0
                }}
              >
                {item.tag}
              </span>
            </div>
          );
        })}
      </div>
      )}
    </div>
  );
};
