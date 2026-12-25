import React, { useState, useEffect, useCallback } from 'react';
import { X, Activity, Download, Database, Sliders, RefreshCw, RotateCcw } from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';
import {
  interactionService,
  preferenceService,
  MyInteractionRecordDto,
  UserPreferenceDto
} from '../../api';

type DrawerTab = 'SESSION' | 'DB_HISTORY' | 'PREFERENCES';

export const InteractionDrawer: React.FC = () => {
  const { isLoggerOpen, setIsLoggerOpen, interactionLogs, hasActiveExperimentSession, showExplanations } = useDashboard();
  const isPreferencesTabHidden = hasActiveExperimentSession && !showExplanations;
  const [activeTab, setActiveTab] = useState<DrawerTab>('SESSION');

  // DB History state
  const [dbEvents, setDbEvents] = useState<MyInteractionRecordDto[]>([]);
  const [dbTotalCount, setDbTotalCount] = useState<number>(0);
  const [dbActionFilter, setDbActionFilter] = useState<string>('');
  const [isLoadingDb, setIsLoadingDb] = useState<boolean>(false);
  const [dbError, setDbError] = useState<string | null>(null);

  // M5 Preference Profile state
  const [preferences, setPreferences] = useState<UserPreferenceDto[]>([]);
  const [isLoadingPrefs, setIsLoadingPrefs] = useState<boolean>(false);
  const [isResettingPrefs, setIsResettingPrefs] = useState<boolean>(false);
  const [prefError, setPrefError] = useState<string | null>(null);

  const loadDbHistory = useCallback(async () => {
    setIsLoadingDb(true);
    setDbError(null);
    try {
      const res = await interactionService.getMyInteractions({
        actionType: dbActionFilter || undefined,
        page: 1,
        pageSize: 50
      });
      setDbEvents(res.items || []);
      setDbTotalCount(res.totalCount || 0);
    } catch (err: unknown) {
      setDbError(err instanceof Error ? err.message : 'Không thể tải lịch sử tương tác từ máy chủ.');
    } finally {
      setIsLoadingDb(false);
    }
  }, [dbActionFilter]);

  const loadPreferences = useCallback(async () => {
    setIsLoadingPrefs(true);
    setPrefError(null);
    try {
      const items = await preferenceService.getPreferences();
      setPreferences(items || []);
    } catch (err: unknown) {
      setPrefError(err instanceof Error ? err.message : 'Không thể tải hồ sơ sở thích từ máy chủ.');
    } finally {
      setIsLoadingPrefs(false);
    }
  }, []);

  useEffect(() => {
    if (isPreferencesTabHidden && activeTab === 'PREFERENCES') {
      setActiveTab('SESSION');
    }
  }, [isPreferencesTabHidden, activeTab]);

  useEffect(() => {
    if (!isLoggerOpen) return;
    if (activeTab === 'DB_HISTORY') {
      loadDbHistory();
    } else if (activeTab === 'PREFERENCES' && !isPreferencesTabHidden) {
      loadPreferences();
    }
  }, [isLoggerOpen, activeTab, isPreferencesTabHidden, loadDbHistory, loadPreferences]);

  if (!isLoggerOpen) return null;

  const handleResetPreferences = async () => {
    setIsResettingPrefs(true);
    setPrefError(null);
    try {
      await preferenceService.resetPreferences();
      await loadPreferences();
    } catch (err: unknown) {
      setPrefError(err instanceof Error ? err.message : 'Không thể đặt lại hồ sơ sở thích.');
    } finally {
      setIsResettingPrefs(false);
    }
  };

  const exportCsv = () => {
    const headers = ['SequenceNumber', 'ClientSequence', 'SessionId', 'UserId', 'Role', 'WidgetCode', 'ActionType', 'DwellTimeMs', 'OccurredAt', 'DashboardMode'];
    const rows = interactionLogs.map(l => [
      l.sequenceNumber,
      l.clientSequence,
      l.sessionId || '',
      l.userId,
      l.role,
      l.widgetCode || 'GLOBAL',
      l.actionType,
      l.dwellTimeMs ?? 0,
      l.occurredAt,
      l.dashboardMode
    ]);

    const csvContent = 'data:text/csv;charset=utf-8,' + [headers.join(','), ...rows.map(e => e.join(','))].join('\n');
    const encodedUri = encodeURI(csvContent);
    const link = document.createElement('a');
    link.setAttribute('href', encodedUri);
    link.setAttribute('download', `adaptive_interactions_${Date.now()}.csv`);
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
  };

  const getBadgeColors = (actionType: string) => {
    if (actionType === 'PIN') return { bg: '#dbeafe', color: '#1d4ed8' };
    if (actionType === 'LIKE') return { bg: '#dcfce7', color: '#15803d' };
    if (actionType === 'DISLIKE' || actionType === 'HIDE') return { bg: '#fee2e2', color: '#b91c1c' };
    if (actionType === 'FILTER' || actionType === 'SEARCH') return { bg: '#fef3c7', color: '#b45309' };
    return { bg: '#f1f5f9', color: '#475569' };
  };

  return (
    <div
      style={{
        position: 'fixed',
        right: '24px',
        bottom: '24px',
        width: '500px',
        maxWidth: 'calc(100vw - 32px)',
        maxHeight: '560px',
        backgroundColor: '#ffffff',
        border: '1px solid #cbd5e1',
        borderRadius: '18px',
        boxShadow: '0 20px 40px rgba(15, 23, 42, 0.2)',
        display: 'flex',
        flexDirection: 'column',
        zIndex: 100,
        overflow: 'hidden'
      }}
    >
      {/* Header */}
      <div
        style={{
          padding: '14px 18px',
          backgroundColor: '#0f172a',
          color: '#ffffff',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between'
        }}
      >
        <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
          <Activity size={18} color="#38bdf8" />
          <span style={{ fontWeight: 700, fontSize: '14px' }}>Hành vi tương tác & Hồ sơ sở thích (M5)</span>
        </div>
        <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
          {activeTab === 'SESSION' && (
            <button
              onClick={exportCsv}
              style={{ color: '#94a3b8', padding: '4px', cursor: 'pointer', background: 'transparent', border: 'none' }}
              title="Xuất CSV chuỗi sự kiện phiên hiện tại"
            >
              <Download size={16} />
            </button>
          )}
          <button
            onClick={() => setIsLoggerOpen(false)}
            style={{ color: '#94a3b8', padding: '4px', cursor: 'pointer', background: 'transparent', border: 'none' }}
            aria-label="Đóng ngăn kéo"
          >
            <X size={18} />
          </button>
        </div>
      </div>

      {/* Tabs */}
      <div
        style={{
          display: 'flex',
          gap: '4px',
          padding: '8px 12px',
          backgroundColor: '#f8fafc',
          borderBottom: '1px solid #e2e8f0'
        }}
      >
        <button
          onClick={() => setActiveTab('SESSION')}
          style={{
            flex: 1,
            padding: '6px 8px',
            borderRadius: '8px',
            border: activeTab === 'SESSION' ? '1px solid #2563eb' : '1px solid transparent',
            backgroundColor: activeTab === 'SESSION' ? '#eff6ff' : 'transparent',
            color: activeTab === 'SESSION' ? '#1d4ed8' : '#475569',
            fontSize: '11.5px',
            fontWeight: 700,
            cursor: 'pointer',
            display: 'inline-flex',
            alignItems: 'center',
            justifyContent: 'center',
            gap: '5px'
          }}
        >
          <Activity size={13} />
          <span>Phiên ({interactionLogs.length})</span>
        </button>

        <button
          onClick={() => setActiveTab('DB_HISTORY')}
          style={{
            flex: 1,
            padding: '6px 8px',
            borderRadius: '8px',
            border: activeTab === 'DB_HISTORY' ? '1px solid #2563eb' : '1px solid transparent',
            backgroundColor: activeTab === 'DB_HISTORY' ? '#eff6ff' : 'transparent',
            color: activeTab === 'DB_HISTORY' ? '#1d4ed8' : '#475569',
            fontSize: '11.5px',
            fontWeight: 700,
            cursor: 'pointer',
            display: 'inline-flex',
            alignItems: 'center',
            justifyContent: 'center',
            gap: '5px'
          }}
        >
          <Database size={13} />
          <span>Lịch sử DB</span>
        </button>

        {!isPreferencesTabHidden && (
        <button
          onClick={() => setActiveTab('PREFERENCES')}
          style={{
            flex: 1,
            padding: '6px 8px',
            borderRadius: '8px',
            border: activeTab === 'PREFERENCES' ? '1px solid #7c3aed' : '1px solid transparent',
            backgroundColor: activeTab === 'PREFERENCES' ? '#f5f3ff' : 'transparent',
            color: activeTab === 'PREFERENCES' ? '#6d28d9' : '#475569',
            fontSize: '11.5px',
            fontWeight: 700,
            cursor: 'pointer',
            display: 'inline-flex',
            alignItems: 'center',
            justifyContent: 'center',
            gap: '5px'
          }}
        >
          <Sliders size={13} />
          <span>Sở thích (M5)</span>
        </button>
        )}
      </div>

      {/* Tab 1: Current Session Stream (Preserved) */}
      {activeTab === 'SESSION' && (
        <>
          <div style={{ padding: '10px 16px', backgroundColor: '#eff6ff', borderBottom: '1px solid #dbeafe', fontSize: '12px', color: '#1e40af' }}>
            Chuỗi: <strong>(UserId, RoleId, WidgetId, ActionType, OccurredAt)</strong> phục vụ cập nhật hồ sơ sở thích và thuật toán xếp hạng thích ứng.
          </div>

          <div style={{ flex: 1, overflowY: 'auto', padding: '12px 16px', display: 'flex', flexDirection: 'column', gap: '8px' }}>
            {interactionLogs.length === 0 ? (
              <div style={{ textAlign: 'center', padding: '24px', color: '#94a3b8', fontSize: '13px' }}>
                Chưa có sự kiện nào. Hãy click, lọc hoặc ghim widget trên dashboard!
              </div>
            ) : (
              interactionLogs.map(evt => {
                const badge = getBadgeColors(evt.actionType);
                return (
                  <div
                    key={evt.id}
                    style={{
                      padding: '8px 12px',
                      borderRadius: '8px',
                      backgroundColor: '#f8fafc',
                      border: '1px solid #e2e8f0',
                      fontSize: '12px',
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      gap: '8px'
                    }}
                  >
                    <div>
                      <span
                        style={{
                          display: 'inline-block',
                          padding: '1px 6px',
                          borderRadius: '4px',
                          backgroundColor: badge.bg,
                          color: badge.color,
                          fontWeight: 700,
                          marginRight: '6px'
                        }}
                      >
                        {evt.actionType}
                      </span>
                      <strong style={{ color: '#0f172a' }}>{evt.widgetCode || 'Dashboard'}</strong>
                    </div>
                    <div style={{ color: '#94a3b8', fontSize: '11px', textAlign: 'right' }}>
                      <div>#{evt.sequenceNumber} • {evt.dashboardMode}</div>
                      <div>{new Date(evt.occurredAt).toLocaleTimeString()}</div>
                    </div>
                  </div>
                );
              })
            )}
          </div>
        </>
      )}

      {/* Tab 2: Persisted DB History (GET /api/interactions/me) */}
      {activeTab === 'DB_HISTORY' && (
        <>
          <div
            style={{
              padding: '8px 14px',
              backgroundColor: '#f8fafc',
              borderBottom: '1px solid #e2e8f0',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'space-between',
              gap: '8px'
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
              <select
                aria-label="Lọc loại hành vi DB"
                value={dbActionFilter}
                onChange={e => setDbActionFilter(e.target.value)}
                style={{
                  padding: '4px 8px',
                  borderRadius: '6px',
                  border: '1px solid #cbd5e1',
                  fontSize: '11.5px',
                  fontWeight: 600,
                  backgroundColor: '#ffffff'
                }}
              >
                <option value="">Tất cả hành vi ({dbTotalCount})</option>
                <option value="CLICK">CLICK</option>
                <option value="FILTER">FILTER</option>
                <option value="PIN">PIN</option>
                <option value="MOVE">MOVE</option>
                <option value="RESIZE">RESIZE</option>
                <option value="HIDE">HIDE</option>
                <option value="LIKE">LIKE</option>
                <option value="DISLIKE">DISLIKE</option>
                <option value="VIEW">VIEW</option>
              </select>
            </div>
            <button
              onClick={loadDbHistory}
              disabled={isLoadingDb}
              style={{
                padding: '4px 8px',
                borderRadius: '6px',
                border: '1px solid #cbd5e1',
                backgroundColor: '#ffffff',
                fontSize: '11.5px',
                fontWeight: 600,
                cursor: 'pointer',
                display: 'inline-flex',
                alignItems: 'center',
                gap: '4px'
              }}
            >
              <RefreshCw size={12} />
              <span>Làm mới</span>
            </button>
          </div>

          <div style={{ flex: 1, overflowY: 'auto', padding: '12px 16px', display: 'flex', flexDirection: 'column', gap: '8px' }}>
            {dbError ? (
              <div style={{ padding: '12px', borderRadius: '8px', backgroundColor: '#fef2f2', color: '#b91c1c', fontSize: '12px' }}>
                {dbError}
              </div>
            ) : isLoadingDb ? (
              <div style={{ textAlign: 'center', padding: '24px', color: '#64748b', fontSize: '12.5px' }}>
                Đang tải lịch sử tương tác từ PostgreSQL...
              </div>
            ) : dbEvents.length === 0 ? (
              <div style={{ textAlign: 'center', padding: '24px', color: '#94a3b8', fontSize: '12.5px' }}>
                Chưa có bản ghi lịch sử nào trong PostgreSQL khớp bộ lọc.
              </div>
            ) : (
              dbEvents.map(evt => {
                const badge = getBadgeColors(evt.actionType);
                return (
                  <div
                    key={evt.id}
                    style={{
                      padding: '8px 12px',
                      borderRadius: '8px',
                      backgroundColor: '#f8fafc',
                      border: '1px solid #e2e8f0',
                      fontSize: '12px',
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between',
                      gap: '8px'
                    }}
                  >
                    <div style={{ minWidth: 0 }}>
                      <span
                        style={{
                          display: 'inline-block',
                          padding: '1px 6px',
                          borderRadius: '4px',
                          backgroundColor: badge.bg,
                          color: badge.color,
                          fontWeight: 700,
                          marginRight: '6px'
                        }}
                      >
                        {evt.actionType}
                      </span>
                      <strong style={{ color: '#0f172a' }}>{evt.widgetCode}</strong>
                      <span style={{ color: '#64748b', marginLeft: '5px', fontSize: '11px' }}>{evt.widgetName}</span>
                    </div>
                    <div style={{ color: '#94a3b8', fontSize: '11px', textAlign: 'right', flexShrink: 0 }}>
                      <div>{evt.dashboardMode} {evt.dwellTimeMs ? `• ${evt.dwellTimeMs}ms` : ''}</div>
                      <div>{new Date(evt.occurredAt).toLocaleString('vi-VN')}</div>
                    </div>
                  </div>
                );
              })
            )}
          </div>
        </>
      )}

      {/* Tab 3: M5 Preference Profile (GET /api/preferences/me) */}
      {activeTab === 'PREFERENCES' && (
        <>
          <div
            style={{
              padding: '8px 14px',
              backgroundColor: '#f5f3ff',
              borderBottom: '1px solid #ddd6fe',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'space-between',
              gap: '8px',
              fontSize: '11.5px',
              color: '#5b21b6'
            }}
          >
            <span>Hồ sơ sở thích cá nhân từ PostgreSQL (R, I, E chuẩn hóa [0..1])</span>
            <div style={{ display: 'flex', gap: '6px' }}>
              <button
                onClick={loadPreferences}
                disabled={isLoadingPrefs}
                style={{
                  padding: '3px 7px',
                  borderRadius: '6px',
                  border: '1px solid #c4b5fd',
                  backgroundColor: '#ffffff',
                  color: '#5b21b6',
                  fontSize: '11px',
                  fontWeight: 700,
                  cursor: 'pointer',
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '3px'
                }}
              >
                <RefreshCw size={11} />
                <span>Tải lại</span>
              </button>
              <button
                onClick={handleResetPreferences}
                disabled={isResettingPrefs}
                style={{
                  padding: '3px 7px',
                  borderRadius: '6px',
                  border: '1px solid #fecaca',
                  backgroundColor: '#fef2f2',
                  color: '#b91c1c',
                  fontSize: '11px',
                  fontWeight: 700,
                  cursor: 'pointer',
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '3px'
                }}
              >
                <RotateCcw size={11} />
                <span>Đặt lại</span>
              </button>
            </div>
          </div>

          <div style={{ flex: 1, overflowY: 'auto', padding: '12px 16px', display: 'flex', flexDirection: 'column', gap: '8px' }}>
            {prefError ? (
              <div style={{ padding: '12px', borderRadius: '8px', backgroundColor: '#fef2f2', color: '#b91c1c', fontSize: '12px' }}>
                {prefError}
              </div>
            ) : isLoadingPrefs ? (
              <div style={{ textAlign: 'center', padding: '24px', color: '#64748b', fontSize: '12.5px' }}>
                Đang tải hồ sơ sở thích từ PostgreSQL...
              </div>
            ) : preferences.length === 0 ? (
              <div style={{ textAlign: 'center', padding: '24px', color: '#94a3b8', fontSize: '12.5px' }}>
                Chưa có dữ liệu hồ sơ sở thích cho vai trò hiện tại.
              </div>
            ) : (
              preferences.map(pref => (
                <div
                  key={pref.widgetId}
                  style={{
                    padding: '9px 12px',
                    borderRadius: '9px',
                    backgroundColor: '#f8fafc',
                    border: '1px solid #e2e8f0',
                    display: 'flex',
                    flexDirection: 'column',
                    gap: '5px',
                    fontSize: '12px'
                  }}
                >
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <div>
                      <strong style={{ color: '#2563eb', marginRight: '6px' }}>{pref.widgetCode}</strong>
                      <span style={{ fontWeight: 700, color: '#0f172a' }}>{pref.widgetName || pref.widgetCode}</span>
                    </div>
                    <span
                      style={{
                        fontSize: '11px',
                        fontWeight: 800,
                        padding: '2px 7px',
                        borderRadius: '9999px',
                        backgroundColor: '#ede9fe',
                        color: '#6d28d9'
                      }}
                    >
                      P = {pref.preferenceScore.toFixed(2)}
                    </span>
                  </div>
                  <div style={{ display: 'flex', gap: '10px', flexWrap: 'wrap', fontSize: '11px', color: '#475569' }}>
                    <span>R: <strong>{(pref.roleScore ?? 0).toFixed(2)}</strong></span>
                    <span>I: <strong>{(pref.implicitScoreNormalized ?? 0).toFixed(2)}</strong> (raw {pref.implicitScore.toFixed(1)})</span>
                    <span>
                      E: <strong>{(pref.explicitScoreNormalized ?? 0.5).toFixed(2)}</strong>{' '}
                      ({pref.explicitScore === null || pref.explicitScore === undefined ? 'trung lập' : `raw ${pref.explicitScore.toFixed(1)}`})
                    </span>
                    <span>Thao tác: <strong>{pref.meaningfulInteractionCount ?? 0}</strong></span>
                  </div>
                </div>
              ))
            )}
          </div>
        </>
      )}
    </div>
  );
};
