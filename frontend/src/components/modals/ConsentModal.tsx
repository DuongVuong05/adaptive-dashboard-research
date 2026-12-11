import React, { useState, useEffect } from 'react';
import { ShieldCheck, ShieldOff, Lock, CheckCircle2, XCircle } from 'lucide-react';
import { useAuth } from '../../context/AuthContext';

const CONSENT_DISMISSED_KEY = 'adaptive_consent_prompt_dismissed_v1';

/**
 * Phase 1.2 Informed Consent & Tracking Gate UI.
 * - Prompts non-Admin authenticated users when ResearchConsent == false.
 * - Allows explicit Opt-In (enables behavioral telemetry & adaptive ranking)
 *   or Opt-Out (continues browsing without recording behavior or updating preferences).
 * - Renders a compact bottom-left status pill so users can withdraw (Opt-Out)
 *   or re-enable consent at any time.
 */
export const ConsentModal: React.FC = () => {
  const { user, isAuthenticated, updateResearchConsent } = useAuth();
  const [isOpen, setIsOpen] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [feedbackMsg, setFeedbackMsg] = useState<string | null>(null);

  const isAdmin = (user?.activeRole || '').toUpperCase() === 'ADMIN';
  const hasConsent = Boolean(user?.researchConsent);

  useEffect(() => {
    if (!isAuthenticated || !user || isAdmin) {
      setIsOpen(false);
      return;
    }

    if (!user.researchConsent) {
      const dismissedForUser = sessionStorage.getItem(`${CONSENT_DISMISSED_KEY}:${user.id}`);
      if (!dismissedForUser) {
        setIsOpen(true);
      }
    } else {
      setIsOpen(false);
    }
  }, [isAuthenticated, user, isAdmin]);

  if (!isAuthenticated || !user || isAdmin) {
    return null;
  }

  const handleDecision = async (consent: boolean) => {
    setIsSubmitting(true);
    setFeedbackMsg(null);
    try {
      await updateResearchConsent(consent);
      sessionStorage.setItem(`${CONSENT_DISMISSED_KEY}:${user.id}`, '1');
      setIsOpen(false);
    } catch {
      setFeedbackMsg('Không thể cập nhật trạng thái đồng thuận. Vui lòng thử lại.');
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <>
      {/* Persistent Ethics / Consent Control Pill */}
      <button
        type="button"
        onClick={() => setIsOpen(true)}
        title={
          hasConsent
            ? 'Đang bật ghi nhận hành vi nghiên cứu (nhấn để xem hoặc rút lui)'
            : 'Đã tắt ghi nhận hành vi nghiên cứu (nhấn để bật đồng thuận)'
        }
        style={{
          position: 'fixed',
          bottom: 14,
          left: 14,
          zIndex: 1200,
          display: 'inline-flex',
          alignItems: 'center',
          gap: 6,
          padding: '6px 12px',
          borderRadius: 999,
          border: hasConsent ? '1px solid #bbf7d0' : '1px solid #fecaca',
          background: hasConsent ? '#f0fdf4' : '#fef2f2',
          color: hasConsent ? '#166534' : '#991b1b',
          fontSize: 12,
          fontWeight: 600,
          cursor: 'pointer',
          boxShadow: '0 2px 8px rgba(15,23,42,0.10)'
        }}
      >
        {hasConsent ? <ShieldCheck size={14} /> : <ShieldOff size={14} />}
        <span>{hasConsent ? 'Đồng thuận nghiên cứu: BẬT' : 'Ghi nhận hành vi: TẮT (Opt-out)'}</span>
      </button>

      {isOpen && (
        <div
          role="dialog"
          aria-modal="true"
          aria-labelledby="consent-modal-title"
          style={{
            position: 'fixed',
            inset: 0,
            zIndex: 10050,
            background: 'rgba(15, 23, 42, 0.58)',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            padding: 16
          }}
        >
          <div
            style={{
              width: '100%',
              maxWidth: 560,
              background: '#ffffff',
              borderRadius: 16,
              padding: 24,
              boxShadow: '0 20px 50px rgba(15, 23, 42, 0.25)',
              color: '#0f172a'
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginBottom: 12 }}>
              <div
                style={{
                  width: 38,
                  height: 38,
                  borderRadius: 10,
                  background: '#eff6ff',
                  color: '#1d4ed8',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center'
                }}
              >
                <Lock size={20} />
              </div>
              <div>
                <h2 id="consent-modal-title" style={{ margin: 0, fontSize: 18, fontWeight: 700 }}>
                  Phiếu đồng thuận tham gia nghiên cứu (Informed Consent)
                </h2>
                <div style={{ fontSize: 12, color: '#64748b' }}>
                  Mã ẩn danh của bạn: <strong>{user.participantCode || 'Ẩn danh'}</strong>
                </div>
              </div>
            </div>

            <div
              style={{
                fontSize: 13.5,
                lineHeight: 1.6,
                color: '#334155',
                background: '#f8fafc',
                border: '1px solid #e2e8f0',
                borderRadius: 10,
                padding: 14,
                marginBottom: 16
              }}
            >
              <p style={{ margin: '0 0 8px' }}>
                Hệ thống thuộc đề tài NCKH <strong>&ldquo;Cơ chế thích ứng giao diện Dashboard dựa trên vai trò và hành vi tương tác&rdquo;</strong>.
              </p>
              <ul style={{ margin: 0, paddingLeft: 18 }}>
                <li><strong>Dữ liệu ghi nhận:</strong> Lượt xem, nhấp chuột, lọc dữ liệu, ghim/ẩn/kéo thả widget và phản hồi xếp hạng.</li>
                <li><strong>Ẩn danh &amp; bảo mật:</strong> Dữ liệu xuất nghiên cứu chỉ gắn mã ẩn danh, <em>không</em> thu thập mật khẩu hay thông tin nhạy cảm cá nhân.</li>
                <li><strong>Quyền tự nguyện &amp; rút lui:</strong> Bạn có thể từ chối (Opt-out) hoặc tắt ghi nhận bất kỳ lúc nào qua nút ở góc dưới trái màn hình. Khi tắt, hệ thống sẽ không ghi hành vi và không cập nhật hồ sơ sở thích.</li>
              </ul>
            </div>

            {feedbackMsg && (
              <div
                style={{
                  marginBottom: 12,
                  padding: '8px 12px',
                  borderRadius: 8,
                  background: '#fef2f2',
                  color: '#b91c1c',
                  fontSize: 13
                }}
              >
                {feedbackMsg}
              </div>
            )}

            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 10, justifyContent: 'flex-end' }}>
              <button
                type="button"
                disabled={isSubmitting}
                onClick={() => handleDecision(false)}
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 6,
                  padding: '9px 14px',
                  borderRadius: 10,
                  border: '1px solid #cbd5e1',
                  background: '#ffffff',
                  color: '#334155',
                  fontWeight: 600,
                  fontSize: 13,
                  cursor: isSubmitting ? 'not-allowed' : 'pointer'
                }}
              >
                <XCircle size={15} />
                Từ chối / Tắt ghi nhận (Opt-out)
              </button>

              <button
                type="button"
                disabled={isSubmitting}
                onClick={() => handleDecision(true)}
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 6,
                  padding: '9px 16px',
                  borderRadius: 10,
                  border: 'none',
                  background: '#2563eb',
                  color: '#ffffff',
                  fontWeight: 600,
                  fontSize: 13,
                  cursor: isSubmitting ? 'not-allowed' : 'pointer'
                }}
              >
                <CheckCircle2 size={15} />
                {isSubmitting ? 'Đang lưu...' : 'Tôi đồng ý tham gia nghiên cứu'}
              </button>
            </div>
          </div>
        </div>
      )}
    </>
  );
};
