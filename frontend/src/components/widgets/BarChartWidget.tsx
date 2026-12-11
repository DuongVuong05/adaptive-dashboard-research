import React, { useState, useMemo } from 'react';
import { GraduationCap, ChevronDown } from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';
import {
  DashboardOverviewResponseDto,
  DashboardStatisticsResponseDto
} from '../../api';

export interface BarChartWidgetProps {
  overview?: DashboardOverviewResponseDto | null;
  statistics?: DashboardStatisticsResponseDto | null;
}

export const BarChartWidget: React.FC<BarChartWidgetProps> = ({
  overview,
  statistics
}) => {
  const { logInteraction } = useDashboard();
  const [viewMode, setViewMode] = useState<'COURSES' | 'CLASSES'>('COURSES');

  const letterDist = (statistics?.letterDistribution ?? []).filter(x => x.count > 0);
  const courseStats = statistics?.courseStatistics ?? [];
  const courseSummaries = overview?.courseSummaries ?? [];
  const classSummaries = overview?.classSummaries ?? [];
  const kpis = overview?.kpis;

  const groups = useMemo(() => {
    if (viewMode === 'CLASSES') {
      return classSummaries.slice(0, 5).map(cls => {
        const total = Math.max(1, cls.studentCount);
        const honorPct = Math.round((cls.honorCount / total) * 100);
        const normalPct = Math.round((cls.normalCount / total) * 100);
        return {
          name: cls.classCode,
          tag: `${cls.passRate.toFixed(0)}%`,
          h1: Math.min(100, Math.round(cls.passRate)),
          h2: Math.min(100, Math.round(cls.averageGpa10 * 10)),
          h3: Math.min(100, honorPct),
          h4: Math.min(100, normalPct)
        };
      });
    }

    if (courseStats.length > 0) {
      return courseStats.slice(0, 5).map(c => ({
        name: c.courseCode,
        tag: `${c.passRate.toFixed(0)}%`,
        h1: Math.min(100, Math.round(c.passRate)),
        h2: Math.min(100, Math.round(c.maxScore10 * 10)),
        h3: Math.min(100, Math.round(c.averageScore10 * 10)),
        h4: Math.min(100, Math.round((c.highAchieverCount / Math.max(1, c.studentCount)) * 100))
      }));
    }

    return courseSummaries.slice(0, 5).map(c => ({
      name: c.courseCode,
      tag: `${c.passRate.toFixed(0)}%`,
      h1: Math.min(100, Math.round(c.passRate)),
      h2: Math.min(100, Math.round(c.gradedRate)),
      h3: Math.min(100, Math.round(c.averageScore10 * 10)),
      h4: Math.min(100, Math.round(Math.min(100, c.enrolledCount * 10)))
    }));
  }, [viewMode, courseStats, courseSummaries, classSummaries]);

  const stepX = groups.length > 4 ? 85 : 105;

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '10px', height: '100%' }}>
      {/* Header */}
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: '8px' }}>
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
            <GraduationCap size={16} />
          </div>
          <h3 style={{ fontSize: '14.5px', fontWeight: 700, color: 'var(--text-heading)', margin: 0 }}>
            Phân bố kết quả học tập & Tỷ lệ hoàn thành
          </h3>
        </div>

        <div style={{ position: 'relative' }}>
          <select
            aria-label="Bộ lọc tỷ lệ hoàn thành học phần"
            value={viewMode}
            onChange={e => {
              const next = e.target.value as 'COURSES' | 'CLASSES';
              setViewMode(next);
              logInteraction('FILTER', 'W02', { viewMode: next });
            }}
            style={{
              appearance: 'none',
              padding: '5px 28px 5px 12px',
              borderRadius: '8px',
              border: '1px solid var(--border-card)',
              backgroundColor: 'var(--bg-body)',
              fontSize: '12px',
              color: 'var(--text-heading)',
              fontWeight: 600,
              cursor: 'pointer'
            }}
          >
            <option value="COURSES">Theo học phần</option>
            <option value="CLASSES">Theo lớp quản lý</option>
          </select>
          <ChevronDown
            size={14}
            style={{
              position: 'absolute',
              right: '8px',
              top: '50%',
              transform: 'translateY(-50%)',
              pointerEvents: 'none',
              color: '#64748b'
            }}
          />
        </div>
      </div>

      {/* Sub-Legend Row */}
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: '8px', fontSize: '11px' }}>
        <span style={{ color: '#059669', fontWeight: 700 }}>
          Hoàn thành: {(kpis?.completionRate ?? 0).toFixed(1)}% • Đạt: {(kpis?.passRate ?? 0).toFixed(1)}%
        </span>
        <div style={{ display: 'flex', alignItems: 'center', gap: '12px' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
            <span style={{ width: '7px', height: '7px', borderRadius: '50%', backgroundColor: '#2563eb' }} />
            <span style={{ color: 'var(--text-muted)', fontWeight: 600 }}>Tỷ lệ đạt</span>
          </div>
          <div style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
            <span style={{ width: '7px', height: '7px', borderRadius: '50%', backgroundColor: '#06b6d4' }} />
            <span style={{ color: 'var(--text-muted)', fontWeight: 600 }}>{viewMode === 'CLASSES' ? 'ĐTB (×10)' : 'Cao nhất (×10)'}</span>
          </div>
          <div style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
            <span style={{ width: '7px', height: '7px', borderRadius: '50%', backgroundColor: '#f97316' }} />
            <span style={{ color: 'var(--text-muted)', fontWeight: 600 }}>{viewMode === 'CLASSES' ? 'SV Xuất sắc' : 'ĐTB (×10)'}</span>
          </div>
          <div style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
            <span style={{ width: '7px', height: '7px', borderRadius: '50%', backgroundColor: '#a855f7' }} />
            <span style={{ color: 'var(--text-muted)', fontWeight: 600 }}>{viewMode === 'CLASSES' ? 'SV Khá/Đạt' : 'Điểm >= 8.0'}</span>
          </div>
        </div>
      </div>

      {/* SVG Bar Chart or Empty State */}
      {groups.length === 0 ? (
        <div style={{ padding: '24px 12px', textAlign: 'center', color: 'var(--text-muted)', fontSize: '12px', backgroundColor: 'var(--bg-body)', borderRadius: '10px', border: '1px dashed var(--border-card)' }}>
          Chưa có dữ liệu hoàn thành học phần trong hệ thống.
        </div>
      ) : (
      <div style={{ width: '100%', overflowX: 'auto' }}>
        <svg viewBox="0 0 480 175" style={{ width: '100%', height: 'auto', display: 'block' }}>
          {/* Horizontal Grid lines */}
          {[100, 75, 50, 25, 0].map(pct => {
            const y = 25 + ((100 - pct) / 100) * 112;
            return (
              <g key={pct}>
                <line x1="38" y1={y} x2="465" y2={y} stroke="#e2e8f0" strokeDasharray="3 3" strokeWidth="1" />
                <text x="32" y={y + 4} textAnchor="end" fontSize="10" fill="#94a3b8" fontWeight="600">
                  {pct}%
                </text>
              </g>
            );
          })}

          {/* Groups */}
          {groups.map((f, i) => {
            const groupX = 56 + i * stepX;
            const barW = 11;
            const gap = 3;
            const baseY = 137;

            const h1 = (f.h1 / 100) * 106;
            const h2 = (f.h2 / 100) * 106;
            const h3 = (f.h3 / 100) * 106;
            const h4 = (f.h4 / 100) * 106;

            return (
              <g key={i}>
                {/* Indicator tag above first bar */}
                <rect x={groupX - 4} y={baseY - h1 - 18} width="24" height="13" rx="3" fill="#eff6ff" stroke="#93c5fd" strokeWidth="0.8" />
                <text x={groupX + 8} y={baseY - h1 - 9} textAnchor="middle" fontSize="8.5" fill="#2563eb" fontWeight="800">
                  {f.tag}
                </text>
                <line x1={groupX + 5.5} y1={baseY - h1 - 5} x2={groupX + 5.5} y2={baseY - h1} stroke="#93c5fd" strokeDasharray="2 1" />

                {/* 4 Grouped Bars */}
                <rect x={groupX} y={baseY - h1} width={barW} height={h1} rx="2" fill="#2563eb" />
                <rect x={groupX + barW + gap} y={baseY - h2} width={barW} height={h2} rx="2" fill="#06b6d4" />
                <rect x={groupX + (barW + gap) * 2} y={baseY - h3} width={barW} height={h3} rx="2" fill="#f97316" />
                <rect x={groupX + (barW + gap) * 3} y={baseY - h4} width={barW} height={h4} rx="2" fill="#a855f7" />

                {/* Group Label */}
                <text x={groupX + 26} y="156" textAnchor="middle" fontSize="11" fill="#64748b" fontWeight="700">
                  {f.name}
                </text>
              </g>
            );
          })}
        </svg>
      </div>
      )}

      {/* Real PostgreSQL Letter Grade Distribution Pills */}
      {letterDist.length > 0 && (
        <div style={{ display: 'flex', gap: '6px', flexWrap: 'wrap', paddingTop: '6px', borderTop: '1px dashed var(--border-card)' }}>
          {letterDist.map(l => (
            <span
              key={l.letterGrade}
              style={{
                fontSize: '11px',
                fontWeight: 700,
                padding: '2px 8px',
                borderRadius: '9999px',
                backgroundColor: l.letterGrade.startsWith('A') ? '#ecfdf5' : '#eff6ff',
                color: l.letterGrade.startsWith('A') ? '#059669' : '#1d4ed8'
              }}
            >
              Điểm {l.letterGrade}: {l.count} lượt ({l.percentage}%)
            </span>
          ))}
        </div>
      )}
    </div>
  );
};
