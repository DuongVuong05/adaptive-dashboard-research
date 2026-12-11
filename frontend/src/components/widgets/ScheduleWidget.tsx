import React from 'react';
import { ArrowRight, Clock, MapPin } from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';

export const ScheduleWidget: React.FC = () => {
  const { logInteraction } = useDashboard();

  const schedules = [
    {
      day: 'T2',
      date: '24/11',
      dotColor: '#2563eb',
      course: 'Lập trình Web nâng cao',
      time: '08:00 - 10:00',
      room: 'Phòng A301'
    },
    {
      day: 'T3',
      date: '25/11',
      dotColor: '#10b981',
      course: 'Cơ sở dữ liệu',
      time: '10:00 - 12:00',
      room: 'Phòng B203'
    },
    {
      day: 'T4',
      date: '26/11',
      dotColor: '#8b5cf6',
      course: 'Trí tuệ nhân tạo',
      time: '14:00 - 16:00',
      room: 'Phòng C102'
    }
  ];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '14px' }}>
      <div style={{ display: 'flex', justifyContent: 'flex-end' }}>
        <button
          onClick={() => logInteraction('CLICK', 'SCHEDULE_VIEW_ALL')}
          style={{
            fontSize: '13px',
            color: '#2563eb',
            fontWeight: 600,
            display: 'flex',
            alignItems: 'center',
            gap: '4px'
          }}
        >
          <span>Xem tất cả</span>
          <ArrowRight size={14} />
        </button>
      </div>

      <div style={{ display: 'flex', flexDirection: 'column', gap: '12px' }}>
        {schedules.map((item, i) => (
          <div
            key={i}
            style={{
              display: 'flex',
              alignItems: 'center',
              padding: '12px 16px',
              backgroundColor: '#f8fafc',
              border: '1px solid #e2e8f0',
              borderRadius: '14px',
              gap: '16px',
              transition: 'all 0.2s'
            }}
          >
            {/* Day badge */}
            <div
              style={{
                display: 'flex',
                flexDirection: 'column',
                alignItems: 'center',
                justifyContent: 'center',
                padding: '6px 10px',
                backgroundColor: '#ffffff',
                border: '1px solid #e2e8f0',
                borderRadius: '10px',
                minWidth: '46px'
              }}
            >
              <span style={{ fontSize: '14px', fontWeight: 800, color: '#0f172a' }}>{item.day}</span>
              <span style={{ fontSize: '10px', color: '#64748b', fontWeight: 600 }}>{item.date}</span>
            </div>

            {/* Course & room info */}
            <div style={{ display: 'flex', alignItems: 'center', gap: '10px', flex: 1 }}>
              <span style={{ width: '8px', height: '8px', borderRadius: '50%', backgroundColor: item.dotColor, flexShrink: 0 }} />
              <div>
                <div style={{ fontSize: '14px', fontWeight: 700, color: '#0f172a' }}>
                  {item.course}
                </div>
                <div style={{ display: 'flex', alignItems: 'center', gap: '12px', fontSize: '12px', color: '#64748b', marginTop: '2px' }}>
                  <span style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
                    <Clock size={12} />
                    {item.time}
                  </span>
                  <span>•</span>
                  <span style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
                    <MapPin size={12} />
                    {item.room}
                  </span>
                </div>
              </div>
            </div>
          </div>
        ))}
      </div>
    </div>
  );
};
