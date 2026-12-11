import React, { useState, useMemo } from 'react';
import { BarChart2, ChevronDown } from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';
import {
  DashboardOverviewResponseDto,
  DashboardStatisticsResponseDto,
  DashboardAssignmentsResponseDto
} from '../../api';

export interface LineChartWidgetProps {
  mode?: 'LEADERSHIP' | 'LECTURER';
  overview?: DashboardOverviewResponseDto | null;
  statistics?: DashboardStatisticsResponseDto | null;
  assignmentsData?: DashboardAssignmentsResponseDto | null;
}

export const LineChartWidget: React.FC<LineChartWidgetProps> = ({
  mode = 'LEADERSHIP',
  overview,
  statistics,
  assignmentsData
}) => {
  const { logInteraction } = useDashboard();
  const [filterMode, setFilterMode] = useState<'COURSES' | 'SECONDARY'>('COURSES');

  // SVG dimensions preserved from original design
  const width = 540;
  const height = 225;
  const padding = { top: 25, right: 30, bottom: 35, left: 35 };

  const currentAvg10 = overview?.kpis?.averageGpa10
    ? Number(overview.kpis.averageGpa10.toFixed(2))
    : 0;
  const currentPassRate = overview?.kpis?.passRate
    ? Math.round(overview.kpis.passRate)
    : 0;

  const data = useMemo(() => {
    const courseStats = statistics?.courseStatistics ?? [];
    const courseSummaries = overview?.courseSummaries ?? [];
    const classSummaries = overview?.classSummaries ?? [];
    const assignments = assignmentsData?.items ?? [];

    if (mode === 'LECTURER') {
      if (filterMode === 'SECONDARY' && assignments.length > 0) {
        return assignments.slice(0, 8).map((a, idx) => ({
          label: `${a.courseCode}#${idx + 1}`,
          score: Number((a.completionPercent / 10).toFixed(1)),
          rate: Math.round(a.completionPercent)
        }));
      }

      if (courseSummaries.length > 0) {
        return courseSummaries.map(c => ({
          label: c.courseCode,
          score: Number(c.averageScore10.toFixed(1)),
          rate: Math.round(c.gradedRate)
        }));
      }

      return courseStats.map(c => ({
        label: c.courseCode,
        score: Number(c.averageScore10.toFixed(1)),
        rate: Math.round(c.passRate)
      }));
    }

    // LEADERSHIP mode (W03 - Xu hướng kết quả học tập)
    if (filterMode === 'SECONDARY' && classSummaries.length > 0) {
      return classSummaries.map(cls => ({
        label: cls.classCode,
        score: Number(cls.averageGpa10.toFixed(1)),
        rate: Math.round(cls.passRate)
      }));
    }

    if (courseStats.length > 0) {
      return courseStats.map(c => ({
        label: c.courseCode,
        score: Number(c.averageScore10.toFixed(1)),
        rate: Math.round(c.passRate)
      }));
    }

    return courseSummaries.map(c => ({
      label: c.courseCode,
      score: Number(c.averageScore10.toFixed(1)),
      rate: Math.round(c.passRate)
    }));
  }, [mode, filterMode, statistics, overview, assignmentsData]);

  const xStep = data.length > 1 ? (width - padding.left - padding.right) / (data.length - 1) : 0;
  const chartHeight = height - padding.top - padding.bottom;

  // Score scale (0 to 10)
  const getYScore = (score: number) => {
    return height - padding.bottom - (Math.max(0, Math.min(10, score)) / 10) * chartHeight;
  };

  // Rate scale (0% to 100%)
  const getYRate = (rate: number) => {
    const clamped = Math.max(0, Math.min(100, rate));
    return height - padding.bottom - (clamped / 100) * chartHeight;
  };

  const getPointX = (index: number) =>
    data.length === 1 ? (width - padding.left - padding.right) / 2 + padding.left : padding.left + index * xStep;

  const scorePath = data
    .map((d, i) => `${i === 0 ? 'M' : 'L'} ${getPointX(i)} ${getYScore(d.score)}`)
    .join(' ');
  const ratePath = data
    .map((d, i) => `${i === 0 ? 'M' : 'L'} ${getPointX(i)} ${getYRate(d.rate)}`)
    .join(' ');

  const areaScore =
    data.length > 1
      ? `${scorePath} L ${getPointX(data.length - 1)} ${height - padding.bottom} L ${getPointX(0)} ${height - padding.bottom} Z`
      : '';

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '10px' }}>
      {/* Header Row */}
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
            <BarChart2 size={16} />
          </div>
          <h3 style={{ fontSize: '14.5px', fontWeight: 700, color: 'var(--text-heading)', margin: 0 }}>
            {mode === 'LECTURER'
              ? 'Tỷ lệ nộp bài & chấm điểm theo học phần'
              : 'Xu hướng kết quả học tập theo học phần'}
          </h3>
        </div>

        {/* Filter Dropdown */}
        <div style={{ position: 'relative' }}>
          <select
            aria-label="Bộ lọc biểu đồ kết quả"
            value={filterMode}
            onChange={e => {
              const next = e.target.value as 'COURSES' | 'SECONDARY';
              setFilterMode(next);
              logInteraction('FILTER', mode === 'LECTURER' ? 'W06' : 'W03', { filterMode: next });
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
            <option value="SECONDARY">{mode === 'LECTURER' ? 'Theo từng bài tập' : 'Theo lớp quản lý'}</option>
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
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: '8px', fontSize: '12px' }}>
        <span style={{ fontSize: '11.5px', color: 'var(--text-muted)', fontWeight: 600 }}>
          ĐTB hiện tại: <strong style={{ color: '#2563eb' }}>{currentAvg10.toFixed(2)}/10</strong> • Tỷ lệ đạt:{' '}
          <strong style={{ color: '#059669' }}>{currentPassRate}%</strong>
        </span>
        <div style={{ display: 'flex', alignItems: 'center', gap: '16px' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
            <span style={{ width: '8px', height: '8px', borderRadius: '50%', backgroundColor: '#2563eb' }} />
            <span style={{ color: 'var(--text-muted)', fontWeight: 600 }}>Điểm TB (Thang 10)</span>
          </div>
          <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
            <span style={{ width: '8px', height: '8px', borderRadius: '50%', backgroundColor: '#8b5cf6' }} />
            <span style={{ color: 'var(--text-muted)', fontWeight: 600 }}>
              {mode === 'LECTURER' ? 'Tỷ lệ nộp/chấm (%)' : 'Tỷ lệ đạt (%)'}
            </span>
          </div>
        </div>
      </div>

      {/* SVG Chart or Empty State */}
      {data.length === 0 ? (
        <div style={{ padding: '24px 12px', textAlign: 'center', color: 'var(--text-muted)', fontSize: '12px', backgroundColor: 'var(--bg-body)', borderRadius: '10px', border: '1px dashed var(--border-card)' }}>
          Chưa có dữ liệu điểm hoặc tỷ lệ nộp bài trong phạm vi hiển thị.
        </div>
      ) : (
      <div style={{ width: '100%', overflowX: 'auto' }}>
        <svg viewBox={`0 0 ${width} ${height}`} style={{ width: '100%', height: 'auto', display: 'block' }}>
          <defs>
            <linearGradient id={`chartGradient-${mode}`} x1="0" y1="0" x2="0" y2="1">
              <stop offset="0%" stopColor="#2563eb" stopOpacity="0.20" />
              <stop offset="60%" stopColor="#8b5cf6" stopOpacity="0.08" />
              <stop offset="100%" stopColor="#ffffff" stopOpacity="0.0" />
            </linearGradient>
          </defs>

          {/* Horizontal Grid lines */}
          {[10, 8, 6, 4, 2, 0].map(val => {
            const y = getYScore(val);
            return (
              <g key={val}>
                <line x1={padding.left} y1={y} x2={width - padding.right} y2={y} stroke="#e2e8f0" strokeDasharray="3 3" strokeWidth="1" />
                <text x={padding.left - 10} y={y + 4} textAnchor="end" fontSize="11" fill="#94a3b8" fontWeight="600">
                  {val}
                </text>
              </g>
            );
          })}

          {/* Area fill */}
          {areaScore && <path d={areaScore} fill={`url(#chartGradient-${mode})`} />}

          {/* Lines */}
          {data.length > 1 && <path d={ratePath} fill="none" stroke="#8b5cf6" strokeWidth="2.4" strokeLinecap="round" />}
          {data.length > 1 && <path d={scorePath} fill="none" stroke="#2563eb" strokeWidth="2.4" strokeLinecap="round" />}

          {/* Points & Labels */}
          {data.map((d, i) => {
            const x = getPointX(i);
            const yScore = getYScore(d.score);
            const yRate = getYRate(d.rate);

            return (
              <g key={i}>
                {/* X axis labels */}
                <text x={x} y={height - 10} textAnchor="middle" fontSize="11" fill="#64748b" fontWeight="600">
                  {d.label}
                </text>

                {/* Score circle & value */}
                <circle cx={x} cy={yScore} r="4.5" fill="#2563eb" stroke="#ffffff" strokeWidth="2" />
                <text x={x} y={yScore - 8} textAnchor="middle" fontSize="11" fill="#2563eb" fontWeight="800">
                  {d.score.toFixed(1)}
                </text>

                {/* Rate circle & value */}
                <circle cx={x} cy={yRate} r="4.5" fill="#8b5cf6" stroke="#ffffff" strokeWidth="2" />
                <text x={x} y={yRate + 15} textAnchor="middle" fontSize="10.5" fill="#8b5cf6" fontWeight="700">
                  {d.rate}%
                </text>
              </g>
            );
          })}
        </svg>
      </div>
      )}
    </div>
  );
};
