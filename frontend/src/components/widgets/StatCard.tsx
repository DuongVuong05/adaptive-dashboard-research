import React from 'react';
import { LucideIcon } from 'lucide-react';

interface StatCardProps {
  title: string;
  value: string;
  trend?: string;
  trendUp?: boolean;
  trendColor?: string;
  icon: LucideIcon;
  iconColor: string;
  iconBgColor: string;
  isSpecialText?: boolean;
}

export const StatCard: React.FC<StatCardProps> = ({
  title,
  value,
  trend,
  trendUp = true,
  trendColor,
  icon: Icon,
  iconColor,
  iconBgColor,
  isSpecialText = false
}) => {
  return (
    <div
      className="ui-card"
      style={{
        padding: '16px 18px',
        display: 'flex',
        alignItems: 'center',
        gap: '14px',
        minHeight: '86px',
        height: '100%',
        boxSizing: 'border-box'
      }}
    >
      <div
        style={{
          width: '44px',
          height: '44px',
          borderRadius: '12px',
          backgroundColor: iconBgColor,
          color: iconColor,
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          flexShrink: 0
        }}
      >
        <Icon size={22} />
      </div>

      <div style={{ flex: 1, minWidth: 0, display: 'flex', flexDirection: 'column', justifyContent: 'center' }}>
        <div
          title={title}
          style={{
            fontSize: '12px',
            color: '#64748b',
            fontWeight: 600,
            whiteSpace: 'nowrap',
            overflow: 'hidden',
            textOverflow: 'ellipsis',
            marginBottom: '3px'
          }}
        >
          {title}
        </div>

        <div
          title={value}
          style={{
            fontSize: isSpecialText ? '15px' : '20px',
            fontWeight: 800,
            color: '#0f172a',
            letterSpacing: isSpecialText ? 'normal' : '-0.02em',
            lineHeight: 1.25,
            whiteSpace: 'nowrap',
            overflow: 'hidden',
            textOverflow: 'ellipsis'
          }}
        >
          {value}
        </div>

        {trend && (
          <div
            title={trend}
            style={{
              fontSize: '11.5px',
              fontWeight: 600,
              color: trendColor || (trendUp ? '#10b981' : '#ef4444'),
              marginTop: '3px',
              whiteSpace: 'nowrap',
              overflow: 'hidden',
              textOverflow: 'ellipsis'
            }}
          >
            {trend}
          </div>
        )}
      </div>
    </div>
  );
};
