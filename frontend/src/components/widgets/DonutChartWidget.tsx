import React, { useState, useMemo } from 'react';
import { PieChart, ChevronDown } from 'lucide-react';
import { useDashboard } from '../../context/DashboardContext';
import {
  DashboardOverviewResponseDto,
  DashboardStatisticsResponseDto
} from '../../api';

export interface DonutChartWidgetProps {
  overview?: DashboardOverviewResponseDto | null;
  statistics?: DashboardStatisticsResponseDto | null;
}

export const DonutChartWidget: React.FC<DonutChartWidgetProps> = ({
  overview,
  statistics
}) => {
  const { logInteraction } = useDashboard();
  const [selectedFilter, setSelectedFilter] = useState<'CLASS_DEPT' | 'ACADEMIC_STATUS' | 'LETTER_GRADE'>('CLASS_DEPT');

  const classSummaries = overview?.classSummaries ?? [];
  const letterDist = (statistics?.letterDistribution ?? []).filter(x => x.count > 0);
  const totalStudents = overview?.kpis?.totalStudents ?? 0;
  const totalEnrollments = statistics?.totalEnrollments ?? 0;

  const chartData = useMemo(() => {
    const palette = ['#2563eb', '#10b981', '#f97316', '#8b5cf6', '#06b6d4'];

    if (selectedFilter === 'LETTER_GRADE') {
      if (letterDist.length === 0) {
        return { centerValue: '0', centerLabel: 'Lượt học phần', segments: [] };
      }
      const total = Math.max(1, letterDist.reduce((s, x) => s + x.count, 0));
      return {
        centerValue: `${totalEnrollments}`,
        centerLabel: 'Lượt học phần',
        segments: letterDist.slice(0, 5).map((l, idx) => ({
          name: `Điểm ${l.letterGrade} (${l.count})`,
          percent: Number(((l.count / total) * 100).toFixed(1)),
          color: palette[idx % palette.length]
        }))
      };
    }

    if (selectedFilter === 'ACADEMIC_STATUS') {
      if (totalStudents === 0) {
        return { centerValue: '0 SV', centerLabel: 'Chưa có SV', segments: [] };
      }
      const honor = overview?.kpis?.honorCount ?? 0;
      const normal = overview?.kpis?.normalCount ?? 0;
      const warning = overview?.kpis?.warningCount ?? 0;
      const segments = [
        { name: `Xuất sắc (${honor} SV)`, percent: Number(((honor / totalStudents) * 100).toFixed(1)), color: '#2563eb' },
        { name: `Khá / Đạt (${normal} SV)`, percent: Number(((normal / totalStudents) * 100).toFixed(1)), color: '#10b981' },
        { name: `Cảnh báo (${warning} SV)`, percent: Number(((warning / totalStudents) * 100).toFixed(1)), color: '#f97316' }
      ].filter(seg => seg.percent > 0);
      return {
        centerValue: `${totalStudents} SV`,
        centerLabel: 'Xếp loại học lực',
        segments
      };
    }

    // Default: real department / class distribution from PostgreSQL classSummaries
    const populatedClasses = classSummaries.filter(c => c.studentCount > 0);
    if (populatedClasses.length === 0) {
      return { centerValue: `${totalStudents} SV`, centerLabel: 'Chưa có lớp có SV', segments: [] };
    }
    const classTotal = Math.max(1, populatedClasses.reduce((s, c) => s + c.studentCount, 0));
    return {
      centerValue: `${classTotal} SV`,
      centerLabel: `${classSummaries.length} lớp quản lý`,
      segments: populatedClasses.map((cls, idx) => ({
        name: `${cls.className} (${cls.studentCount} SV)`,
        percent: Number(((cls.studentCount / classTotal) * 100).toFixed(1)),
        color: palette[idx % palette.length]
      }))
    };
  }, [selectedFilter, letterDist, totalEnrollments, totalStudents, overview, classSummaries]);

  const size = 152;
  const strokeWidth = 22;
  const radius = (size - strokeWidth) / 2;
  const circumference = 2 * Math.PI * radius;

  let accumulatedOffset = 0;

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '12px' }}>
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
            <PieChart size={16} />
          </div>
          <h3 style={{ fontSize: '14.5px', fontWeight: 700, color: 'var(--text-heading)', margin: 0 }}>
            Thống kê theo khoa & lớp quản lý
          </h3>
        </div>

        {/* Filter */}
        <div style={{ position: 'relative' }}>
          <select
            aria-label="Bộ lọc thống kê theo khoa và lớp"
            value={selectedFilter}
            onChange={e => {
              const next = e.target.value as 'CLASS_DEPT' | 'ACADEMIC_STATUS' | 'LETTER_GRADE';
              setSelectedFilter(next);
              logInteraction('FILTER', 'W04', { filter: next });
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
            <option value="CLASS_DEPT">Theo lớp / khoa</option>
            <option value="ACADEMIC_STATUS">Theo xếp loại học lực</option>
            <option value="LETTER_GRADE">Theo phân bố điểm chữ</option>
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

      {/* Donut Chart & Legend Row or Empty State */}
      {chartData.segments.length === 0 ? (
        <div style={{ padding: '22px 12px', textAlign: 'center', color: 'var(--text-muted)', fontSize: '12px', backgroundColor: 'var(--bg-body)', borderRadius: '10px', border: '1px dashed var(--border-card)' }}>
          Chưa có dữ liệu thống kê khoa/lớp để hiển thị biểu đồ.
        </div>
      ) : (
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: '14px', marginTop: '2px' }}>
        {/* Donut Circle */}
        <div style={{ position: 'relative', width: `${size}px`, height: `${size}px`, flexShrink: 0 }}>
          <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`} style={{ transform: 'rotate(-90deg)' }}>
            {chartData.segments.map((f, i) => {
              const arcLength = (f.percent / 100) * circumference;
              const strokeDasharray = `${arcLength} ${circumference}`;
              const strokeDashoffset = -accumulatedOffset;
              accumulatedOffset += arcLength;

              return (
                <circle
                  key={i}
                  cx={size / 2}
                  cy={size / 2}
                  r={radius}
                  fill="transparent"
                  stroke={f.color}
                  strokeWidth={strokeWidth}
                  strokeDasharray={strokeDasharray}
                  strokeDashoffset={strokeDashoffset}
                />
              );
            })}
          </svg>

          {/* Center Label */}
          <div
            style={{
              position: 'absolute',
              inset: 0,
              display: 'flex',
              flexDirection: 'column',
              alignItems: 'center',
              justifyContent: 'center',
              textAlign: 'center',
              lineHeight: 1.15
            }}
          >
            <span style={{ fontSize: '17px', fontWeight: 800, color: 'var(--text-heading)' }}>
              {chartData.centerValue}
            </span>
            <span style={{ fontSize: '10.5px', color: 'var(--text-muted)', fontWeight: 600 }}>
              {chartData.centerLabel}
            </span>
          </div>
        </div>

        {/* Legend List */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: '9px', flex: 1 }}>
          {chartData.segments.map((f, i) => (
            <div key={i} style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', fontSize: '12px' }}>
              <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
                <span style={{ width: '8px', height: '8px', borderRadius: '50%', backgroundColor: f.color, flexShrink: 0 }} />
                <span style={{ color: 'var(--text-muted)', fontWeight: 600 }}>{f.name}</span>
              </div>
              <span style={{ fontWeight: 800, color: 'var(--text-heading)' }}>{f.percent}%</span>
            </div>
          ))}
        </div>
      </div>
      )}

      {/* Real PostgreSQL Class Summaries Footer */}
      {classSummaries.length > 0 && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '6px', paddingTop: '8px', borderTop: '1px dashed var(--border-card)' }}>
          {classSummaries.map(cls => (
            <div
              key={cls.classCode}
              style={{
                display: 'flex',
                justifyContent: 'space-between',
                alignItems: 'center',
                padding: '6px 10px',
                borderRadius: '8px',
                backgroundColor: 'var(--bg-body)',
                border: '1px solid var(--border-card)',
                fontSize: '11.5px'
              }}
            >
              <div>
                <strong style={{ color: 'var(--text-heading)' }}>{cls.className}</strong>{' '}
                <span style={{ color: 'var(--text-muted)' }}>({cls.classCode}) • CVHT: {cls.advisorName}</span>
              </div>
              <span style={{ fontWeight: 800, color: '#2563eb' }}>
                {cls.studentCount} SV • GPA {cls.averageGpa4.toFixed(2)}/4.0
              </span>
            </div>
          ))}
        </div>
      )}
    </div>
  );
};
