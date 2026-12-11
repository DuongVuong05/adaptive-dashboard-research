import React, { useState } from 'react';
import { Maximize2, Minimize2 } from 'lucide-react';

export const CampusCoverBanner: React.FC = () => {
  const [isFullView, setIsFullView] = useState(false);

  return (
    <div
      className="ui-card"
      style={{
        width: '100%',
        height: isFullView ? 'auto' : '330px',
        maxHeight: isFullView ? 'none' : '360px',
        position: 'relative',
        overflow: 'hidden',
        borderRadius: '16px',
        boxShadow: '0 4px 16px rgba(15, 23, 42, 0.06)',
        border: '1px solid #e2e8f0',
        backgroundColor: '#0f172a',
        transition: 'all 0.3s ease'
      }}
    >
      {/* Full-frame ICTU Campus Photograph:
          Căn chỉnh 'center 98%' (sát đáy) để chữ 3D 'I . C . T . U' và bệ đá hiển thị 100% trọn vẹn, không bị cắt.
          Tăng chiều cao từ 240px lên 330px để lấy trọn cả quả cầu vòm, tòa nhà và chữ ICTU. */}
      <img
        src="/images/campus-ictu.jpg"
        alt="Trường Đại học Công nghệ Thông tin & Truyền thông - ICTU"
        style={{
          width: '100%',
          height: isFullView ? 'auto' : '100%',
          aspectRatio: isFullView ? '16 / 9' : undefined,
          objectFit: isFullView ? 'contain' : 'cover',
          objectPosition: 'center 98%',
          display: 'block'
        }}
      />

      {/* Nút bấm tiện ích cho phép xem toàn bộ ảnh gốc tỉ lệ 16:9 hoặc thu gọn */}
      <button
        onClick={() => setIsFullView(!isFullView)}
        title={isFullView ? 'Thu gọn dạng Banner' : 'Xem toàn cảnh trọn vẹn 100% (16:9)'}
        style={{
          position: 'absolute',
          top: '14px',
          right: '16px',
          backgroundColor: 'rgba(15, 23, 42, 0.65)',
          backdropFilter: 'blur(8px)',
          color: '#ffffff',
          border: '1px solid rgba(255, 255, 255, 0.25)',
          borderRadius: '9999px',
          padding: '6px 14px',
          fontSize: '12px',
          fontWeight: 600,
          display: 'flex',
          alignItems: 'center',
          gap: '6px',
          cursor: 'pointer',
          boxShadow: '0 2px 8px rgba(0,0,0,0.2)',
          transition: 'all 0.2s ease',
          zIndex: 10
        }}
      >
        {isFullView ? (
          <>
            <Minimize2 size={13} />
            <span>Thu gọn banner</span>
          </>
        ) : (
          <>
            <Maximize2 size={13} />
            <span>Xem trọn vẹn ảnh (16:9)</span>
          </>
        )}
      </button>
    </div>
  );
};
