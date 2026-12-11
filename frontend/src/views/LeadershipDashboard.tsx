import React, { useState, useEffect, useCallback } from 'react';
import {
  Users,
  BookOpen,
  BarChart3,
  Award
} from 'lucide-react';
import { StatCard } from '../components/widgets/StatCard';
import { DashboardGrid } from '../components/grid/DashboardGrid';
import {
  academicDashboardService,
  DashboardOverviewResponseDto,
  DashboardStatisticsResponseDto
} from '../api';

export const LeadershipDashboard: React.FC = () => {
  const [selectedClass] = useState<string>('');
  const [selectedSemester] = useState<string>('2024-2');
  const [overview, setOverview] = useState<DashboardOverviewResponseDto | null>(null);
  const [statistics, setStatistics] = useState<DashboardStatisticsResponseDto | null>(null);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const loadData = useCallback(async () => {
    setIsLoading(true);
    setErrorMessage(null);
    try {
      const [ov, st] = await Promise.all([
        academicDashboardService.getOverview({
          classCode: selectedClass || undefined,
          semester: selectedSemester || undefined
        }),
        academicDashboardService.getStatistics({
          classCode: selectedClass || undefined,
          semester: selectedSemester || undefined
        })
      ]);
      setOverview(ov);
      setStatistics(st);
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Không thể tải dữ liệu tổng quan từ máy chủ.';
      setErrorMessage(msg);
    } finally {
      setIsLoading(false);
    }
  }, [selectedClass, selectedSemester]);

  useEffect(() => {
    loadData();
  }, [loadData]);

  if (errorMessage) {
    return (
      <div className="ui-card" style={{ padding: '32px', border: '1px solid #fecaca', backgroundColor: '#fef2f2' }}>
        <div style={{ fontWeight: 700, color: '#b91c1c', marginBottom: '8px' }}>Lỗi truy xuất dữ liệu Dashboard Lãnh đạo</div>
        <div style={{ fontSize: '13px', color: '#7f1d1d', marginBottom: '14px' }}>{errorMessage}</div>
        <button
          onClick={loadData}
          style={{
            padding: '8px 16px',
            borderRadius: '8px',
            backgroundColor: '#dc2626',
            color: '#fff',
            fontWeight: 600,
            fontSize: '13px',
            cursor: 'pointer'
          }}
        >
          Thử lại
        </button>
      </div>
    );
  }

  const kpis = overview?.kpis;
  const topStudent = overview?.topStudents?.[0];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
      {/* Row 1: 4 Macro KPI Stat Cards */}
      <div className="dashboard-grid">
        <div className="col-3">
          <StatCard
            title="Tổng số sinh viên theo dõi (W01)"
            value={`${kpis?.totalStudents ?? 0} SV`}
            trend={`${kpis?.totalClasses ?? 0} lớp hành chính • ${kpis?.totalCourses ?? 0} học phần`}
            trendUp={(kpis?.totalStudents ?? 0) > 0}
            icon={Users}
            iconColor="#2563eb"
            iconBgColor="#eff6ff"
          />
        </div>
        <div className="col-3">
          <StatCard
            title="Tỷ lệ hoàn thành học phần (W02)"
            value={`${(kpis?.completionRate ?? 0).toFixed(1)}%`}
            trend={`Đạt: ${(kpis?.passRate ?? 0).toFixed(1)}% • ${kpis?.honorCount ?? 0} SV xuất sắc`}
            trendUp={(kpis?.completionRate ?? 0) >= 50}
            icon={BookOpen}
            iconColor="#8b5cf6"
            iconBgColor="#faf5ff"
          />
        </div>
        <div className="col-3">
          <StatCard
            title="GPA trung bình toàn khóa"
            value={`${(kpis?.averageGpa4 ?? 0).toFixed(2)} / 4.00`}
            trend={`Thang 10: ${(kpis?.averageGpa10 ?? 0).toFixed(2)} / 10`}
            trendUp={(kpis?.averageGpa4 ?? 0) >= 2.5}
            icon={BarChart3}
            iconColor="#10b981"
            iconBgColor="#ecfdf5"
          />
        </div>
        <div className="col-3">
          <StatCard
            title="Sinh viên thành tích cao nhất"
            value={topStudent ? topStudent.fullName : 'Chưa có dữ liệu'}
            trend={
              topStudent
                ? `GPA: ${topStudent.gpa4.toFixed(2)}/4.0 • ${topStudent.gpa10.toFixed(2)}/10`
                : 'Chưa có dữ liệu xếp hạng'
            }
            trendColor="#ea580c"
            trendUp={Boolean(topStudent)}
            icon={Award}
            iconColor="#f97316"
            iconBgColor="#fff7ed"
            isSpecialText={true}
          />
        </div>
      </div>

      {/* Nguồn render danh sách Widget & Biểu đồ từ API Layout (D0 Fixed / D1 Role-based / D2 Adaptive) */}
      <DashboardGrid overview={overview} statistics={statistics} isDataLoading={isLoading} />
    </div>
  );
};
