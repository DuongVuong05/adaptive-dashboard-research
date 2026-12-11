import React from 'react';

export const TipsBanner: React.FC = () => {
  return (
    <div
      style={{
        backgroundColor: '#fffbeb',
        border: '1px solid #fde68a',
        borderRadius: '16px',
        padding: '16px 20px',
        display: 'flex',
        alignItems: 'center',
        gap: '12px',
        boxShadow: '0 1px 3px rgba(0,0,0,0.02)'
      }}
    >
      <span style={{ fontSize: '24px' }}>💡</span>
      <div style={{ fontSize: '14px', color: '#92400e', fontWeight: 600 }}>
        <span>Tips hôm nay: </span>
        <span style={{ fontWeight: 500, color: '#78350f' }}>
          Hãy hoàn thành bài tập trước 23:59 để được cộng điểm nhé!
        </span>
        <span style={{ marginLeft: '6px' }}>💪</span>
      </div>
    </div>
  );
};
