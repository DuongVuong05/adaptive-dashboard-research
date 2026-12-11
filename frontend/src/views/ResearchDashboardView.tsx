import React, { useState, useEffect, useCallback } from 'react';
import {
  BarChart3,
  Download,
  RefreshCw,
  Users,
  ClipboardList,
  Sparkles,
  Activity,
  ShieldCheck,
  AlertCircle
} from 'lucide-react';
import { experimentService, ExperimentMetricsResponseDto } from '../api';

export const ResearchDashboardView: React.FC = () => {
  const [phaseFilter, setPhaseFilter] = useState<'ALL' | 'PILOT' | 'MAIN'>('ALL');
  const [metrics, setMetrics] = useState<ExperimentMetricsResponseDto | null>(null);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [exportStatus, setExportStatus] = useState<string | null>(null);
  const [isExporting, setIsExporting] = useState<boolean>(false);

  const loadMetrics = useCallback(async () => {
    setIsLoading(true);
    setErrorMessage(null);
    try {
      const data = await experimentService.getMetrics(phaseFilter === 'ALL' ? undefined : phaseFilter);
      setMetrics(data);
    } catch (err: unknown) {
      setErrorMessage(err instanceof Error ? err.message : 'Không thể tải dữ liệu tổng hợp nghiên cứu (M10).');
    } finally {
      setIsLoading(false);
    }
  }, [phaseFilter]);

  useEffect(() => {
    loadMetrics();
  }, [loadMetrics]);

  const handleExport = async (dataset: 'results' | 'surveys' | 'feedbacks') => {
    setIsExporting(true);
    setExportStatus(null);
    setErrorMessage(null);
    try {
      await experimentService.downloadMetricsCsv(dataset, phaseFilter === 'ALL' ? undefined : phaseFilter);
      setExportStatus(`Đã xuất dữ liệu ${dataset.toUpperCase()} (${phaseFilter}) sang CSV thành công.`);
    } catch (err: unknown) {
      setErrorMessage(err instanceof Error ? err.message : 'Lỗi khi xuất file CSV.');
    } finally {
      setIsExporting(false);
    }
  };

  const summary = metrics?.summary;

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
      {/* Header & Controls */}
      <div
        className="ui-card"
        style={{
          padding: '20px 24px',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          flexWrap: 'wrap',
          gap: '14px'
        }}
      >
        <div>
          <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
            <BarChart3 size={20} color="#2563eb" />
            <h2 style={{ margin: 0, fontSize: '18px', fontWeight: 800, color: 'var(--text-heading)' }}>
              Bảng tổng hợp Thực nghiệm Nghiên cứu (M10)
            </h2>
          </div>
          <p style={{ margin: '6px 0 0', fontSize: '12.5px', color: 'var(--text-muted)', display: 'flex', alignItems: 'center', gap: '6px' }}>
            <ShieldCheck size={14} color="#059669" />
            <span>Dữ liệu thực tế 100% từ PostgreSQL • Ẩn danh hoàn toàn theo ParticipantCode (không hiển thị PII)</span>
          </p>
        </div>

        <div style={{ display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
          <select
            aria-label="Lọc giai đoạn thực nghiệm Pilot hoặc Main"
            value={phaseFilter}
            onChange={e => setPhaseFilter(e.target.value as 'ALL' | 'PILOT' | 'MAIN')}
            style={{
              padding: '7px 12px',
              borderRadius: '8px',
              border: '1px solid var(--border-card)',
              backgroundColor: 'var(--bg-body)',
              color: 'var(--text-heading)',
              fontSize: '12.5px',
              fontWeight: 700,
              cursor: 'pointer'
            }}
          >
            <option value="ALL">Tất cả giai đoạn (Pilot + Main)</option>
            <option value="PILOT">Chỉ Pilot Study</option>
            <option value="MAIN">Chỉ Main Study</option>
          </select>

          <button
            onClick={loadMetrics}
            disabled={isLoading}
            style={{
              padding: '7px 12px',
              borderRadius: '8px',
              border: '1px solid var(--border-card)',
              backgroundColor: '#ffffff',
              color: 'var(--text-heading)',
              fontSize: '12.5px',
              fontWeight: 600,
              cursor: 'pointer',
              display: 'inline-flex',
              alignItems: 'center',
              gap: '5px'
            }}
          >
            <RefreshCw size={14} />
            <span>Làm mới</span>
          </button>

          <button
            onClick={() => handleExport('results')}
            disabled={isExporting}
            style={{
              padding: '7px 12px',
              borderRadius: '8px',
              border: 'none',
              backgroundColor: '#2563eb',
              color: '#ffffff',
              fontSize: '12px',
              fontWeight: 700,
              cursor: 'pointer',
              display: 'inline-flex',
              alignItems: 'center',
              gap: '5px'
            }}
          >
            <Download size={13} />
            <span>CSV Tác vụ</span>
          </button>

          <button
            onClick={() => handleExport('surveys')}
            disabled={isExporting}
            style={{
              padding: '7px 12px',
              borderRadius: '8px',
              border: '1px solid #7c3aed',
              backgroundColor: '#f5f3ff',
              color: '#6d28d9',
              fontSize: '12px',
              fontWeight: 700,
              cursor: 'pointer',
              display: 'inline-flex',
              alignItems: 'center',
              gap: '5px'
            }}
          >
            <Download size={13} />
            <span>CSV Khảo sát</span>
          </button>

          <button
            onClick={() => handleExport('feedbacks')}
            disabled={isExporting}
            style={{
              padding: '7px 12px',
              borderRadius: '8px',
              border: '1px solid #059669',
              backgroundColor: '#ecfdf5',
              color: '#047857',
              fontSize: '12px',
              fontWeight: 700,
              cursor: 'pointer',
              display: 'inline-flex',
              alignItems: 'center',
              gap: '5px'
            }}
          >
            <Download size={13} />
            <span>CSV Explanation</span>
          </button>
        </div>
      </div>

      {errorMessage && (
        <div
          className="ui-card"
          style={{
            padding: '14px 18px',
            backgroundColor: '#fef2f2',
            border: '1px solid #fecaca',
            color: '#b91c1c',
            fontSize: '13px',
            fontWeight: 600,
            display: 'flex',
            alignItems: 'center',
            gap: '8px'
          }}
        >
          <AlertCircle size={16} />
          <span>{errorMessage}</span>
        </div>
      )}

      {exportStatus && (
        <div
          className="ui-card"
          style={{
            padding: '12px 18px',
            backgroundColor: '#ecfdf5',
            border: '1px solid #a7f3d0',
            color: '#065f46',
            fontSize: '12.5px',
            fontWeight: 700
          }}
        >
          {exportStatus}
        </div>
      )}

      {isLoading ? (
        <div className="ui-card" style={{ padding: '40px', textAlign: 'center', color: 'var(--text-muted)', fontSize: '13.5px' }}>
          Đang tổng hợp số liệu thực nghiệm từ PostgreSQL...
        </div>
      ) : summary ? (
        <>
          {/* KPI Summary Row */}
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))', gap: '14px' }}>
            <div className="ui-card" style={{ padding: '16px 18px' }}>
              <div style={{ display: 'flex', alignItems: 'center', gap: '8px', color: '#2563eb', fontSize: '12px', fontWeight: 700 }}>
                <Users size={15} />
                <span>Người tham gia (Ẩn danh)</span>
              </div>
              <div style={{ fontSize: '24px', fontWeight: 800, color: 'var(--text-heading)', marginTop: '6px' }}>
                {summary.totalParticipants}
              </div>
              <div style={{ fontSize: '11.5px', color: 'var(--text-muted)', marginTop: '4px' }}>
                Pilot: {summary.pilotSessions} phiên • Main: {summary.mainSessions} phiên
              </div>
            </div>

            <div className="ui-card" style={{ padding: '16px 18px' }}>
              <div style={{ display: 'flex', alignItems: 'center', gap: '8px', color: '#059669', fontSize: '12px', fontWeight: 700 }}>
                <ClipboardList size={15} />
                <span>Tiến độ phiên thực nghiệm</span>
              </div>
              <div style={{ fontSize: '24px', fontWeight: 800, color: 'var(--text-heading)', marginTop: '6px' }}>
                {summary.completedSessions} / {summary.totalSessions}
              </div>
              <div style={{ fontSize: '11.5px', color: 'var(--text-muted)', marginTop: '4px' }}>
                Tỷ lệ hoàn thành: {summary.completionRatePercent}% • RQ4 Explain ON/OFF: {summary.explanationEnabledSessions}/{summary.explanationDisabledSessions}
              </div>
            </div>

            <div className="ui-card" style={{ padding: '16px 18px' }}>
              <div style={{ display: 'flex', alignItems: 'center', gap: '8px', color: '#7c3aed', fontSize: '12px', fontWeight: 700 }}>
                <Sparkles size={15} />
                <span>Chấp nhận đề xuất (Acceptance)</span>
              </div>
              <div style={{ fontSize: '24px', fontWeight: 800, color: 'var(--text-heading)', marginTop: '6px' }}>
                {summary.recommendationStats.decisionAcceptanceRatePercent !== null
                  ? `${summary.recommendationStats.decisionAcceptanceRatePercent}%`
                  : '—'}
              </div>
              <div style={{ fontSize: '11.5px', color: 'var(--text-muted)', marginTop: '4px' }}>
                Accept: {summary.recommendationStats.acceptedCount} • Reject: {summary.recommendationStats.rejectedCount} (Tổng {summary.recommendationStats.totalRecommendations})
              </div>
            </div>

            <div className="ui-card" style={{ padding: '16px 18px' }}>
              <div style={{ display: 'flex', alignItems: 'center', gap: '8px', color: '#ea580c', fontSize: '12px', fontWeight: 700 }}>
                <Activity size={15} />
                <span>Sự kiện hành vi đã ghi nhận</span>
              </div>
              <div style={{ fontSize: '24px', fontWeight: 800, color: 'var(--text-heading)', marginTop: '6px' }}>
                {summary.interactionStats.totalEvents}
              </div>
              <div style={{ fontSize: '11.5px', color: 'var(--text-muted)', marginTop: '4px' }}>
                Bản ghi tác vụ: {metrics?.totalRecords ?? 0} • Khảo sát: {metrics?.totalSurveys ?? 0}
              </div>
            </div>
          </div>

          {/* D0 / D1 / D2 Comparison Table */}
          <div className="ui-card" style={{ padding: '18px 22px' }}>
            <h3 style={{ margin: '0 0 12px', fontSize: '15px', fontWeight: 800, color: 'var(--text-heading)' }}>
              So sánh kết quả thực nghiệm theo điều kiện D0 / D1 / D2
            </h3>
            <div style={{ overflowX: 'auto' }}>
              <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: '12.5px' }}>
                <thead>
                  <tr style={{ borderBottom: '1px solid var(--border-card)', textAlign: 'left', color: 'var(--text-muted)' }}>
                    <th style={{ padding: '8px 6px' }}>Điều kiện</th>
                    <th style={{ padding: '8px 6px' }}>Số lượt tác vụ</th>
                    <th style={{ padding: '8px 6px' }}>Tỷ lệ đúng (%)</th>
                    <th style={{ padding: '8px 6px' }}>Thời gian TB (ms)</th>
                    <th style={{ padding: '8px 6px' }}>Click TB</th>
                    <th style={{ padding: '8px 6px' }}>Phiếu khảo sát</th>
                    <th style={{ padding: '8px 6px' }}>SUS TB (0–100)</th>
                    <th style={{ padding: '8px 6px' }}>NASA-TLX TB</th>
                    <th style={{ padding: '8px 6px' }}>Trust TB (1–5)</th>
                  </tr>
                </thead>
                <tbody>
                  {summary.byCondition.map(row => (
                    <tr key={row.condition} style={{ borderBottom: '1px solid var(--border-card)' }}>
                      <td style={{ padding: '9px 6px', fontWeight: 800, color: '#2563eb' }}>{row.condition}</td>
                      <td style={{ padding: '9px 6px' }}>{row.taskResultCount}</td>
                      <td style={{ padding: '9px 6px' }}>{row.successRatePercent !== null ? `${row.successRatePercent}%` : '—'}</td>
                      <td style={{ padding: '9px 6px' }}>{row.avgDurationMs !== null ? `${row.avgDurationMs} ms` : '—'}</td>
                      <td style={{ padding: '9px 6px' }}>{row.avgClickCount !== null ? row.avgClickCount : '—'}</td>
                      <td style={{ padding: '9px 6px' }}>{row.surveyCount}</td>
                      <td style={{ padding: '9px 6px', fontWeight: 700 }}>{row.avgSusScore !== null ? row.avgSusScore : '—'}</td>
                      <td style={{ padding: '9px 6px' }}>{row.avgNasaTlxScore !== null ? row.avgNasaTlxScore : '—'}</td>
                      <td style={{ padding: '9px 6px', fontWeight: 700 }}>{row.avgTrustScore !== null ? row.avgTrustScore : '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          {/* Two-column Breakdown: Recommendations by Algorithm & Top Interacted Widgets */}
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(320px, 1fr))', gap: '16px' }}>
            <div className="ui-card" style={{ padding: '18px 22px' }}>
              <h3 style={{ margin: '0 0 12px', fontSize: '14.5px', fontWeight: 800, color: 'var(--text-heading)' }}>
                Thống kê Recommendation theo cấu hình thuật toán
              </h3>
              {summary.recommendationStats.byAlgorithm.length === 0 ? (
                <div style={{ fontSize: '12.5px', color: 'var(--text-muted)', padding: '16px 0' }}>
                  Chưa có batch đề xuất nào trong cơ sở dữ liệu.
                </div>
              ) : (
                <div style={{ overflowX: 'auto' }}>
                  <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: '12px' }}>
                    <thead>
                      <tr style={{ borderBottom: '1px solid var(--border-card)', textAlign: 'left', color: 'var(--text-muted)' }}>
                        <th style={{ padding: '6px 4px' }}>Version</th>
                        <th style={{ padding: '6px 4px' }}>Model</th>
                        <th style={{ padding: '6px 4px' }}>Tổng</th>
                        <th style={{ padding: '6px 4px' }}>Accept/Reject</th>
                        <th style={{ padding: '6px 4px' }}>Điểm TB</th>
                      </tr>
                    </thead>
                    <tbody>
                      {summary.recommendationStats.byAlgorithm.map(alg => (
                        <tr key={alg.algorithmVersion} style={{ borderBottom: '1px solid var(--border-card)' }}>
                          <td style={{ padding: '7px 4px', fontWeight: 700, color: '#6d28d9' }}>{alg.algorithmVersion}</td>
                          <td style={{ padding: '7px 4px', color: 'var(--text-muted)' }}>{alg.modelName}</td>
                          <td style={{ padding: '7px 4px' }}>{alg.totalCount}</td>
                          <td style={{ padding: '7px 4px' }}>
                            {alg.acceptedCount} / {alg.rejectedCount}
                            {alg.decisionAcceptanceRatePercent !== null ? ` (${alg.decisionAcceptanceRatePercent}%)` : ''}
                          </td>
                          <td style={{ padding: '7px 4px', fontWeight: 700 }}>{alg.avgScore.toFixed(3)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </div>

            <div className="ui-card" style={{ padding: '18px 22px' }}>
              <h3 style={{ margin: '0 0 12px', fontSize: '14.5px', fontWeight: 800, color: 'var(--text-heading)' }}>
                Thống kê tương tác Widget nhiều nhất
              </h3>
              {summary.interactionStats.topWidgets.length === 0 ? (
                <div style={{ fontSize: '12.5px', color: 'var(--text-muted)', padding: '16px 0' }}>
                  Chưa có sự kiện tương tác Widget nào được ghi nhận.
                </div>
              ) : (
                <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
                  {summary.interactionStats.topWidgets.map(w => (
                    <div
                      key={w.widgetCode}
                      style={{
                        display: 'flex',
                        justifyContent: 'space-between',
                        alignItems: 'center',
                        padding: '8px 10px',
                        borderRadius: '8px',
                        backgroundColor: 'var(--bg-body)',
                        border: '1px solid var(--border-card)',
                        fontSize: '12px'
                      }}
                    >
                      <div>
                        <strong style={{ color: '#2563eb', marginRight: '6px' }}>{w.widgetCode}</strong>
                        <span style={{ color: 'var(--text-heading)', fontWeight: 600 }}>{w.widgetName}</span>
                      </div>
                      <span style={{ fontWeight: 800, color: '#059669' }}>{w.count} lượt</span>
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>
        </>
      ) : null}
    </div>
  );
};
