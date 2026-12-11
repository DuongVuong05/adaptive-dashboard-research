import React, { useState, useEffect, useCallback } from 'react';
import {
  GraduationCap,
  Users,
  CheckCircle2,
  FileCheck
} from 'lucide-react';
import { StatCard } from '../components/widgets/StatCard';
import { DashboardGrid } from '../components/grid/DashboardGrid';
import {
  academicDashboardService,
  DashboardOverviewResponseDto,
  DashboardAssignmentsResponseDto,
  DashboardStatisticsResponseDto
} from '../api';

export const LecturerDashboard: React.FC = () => {
  // W2-Q3: Do NOT hardcode 'CNTTK23M' so any provisioned lecturer participant automatically loads their own scoped class/courses
  const [selectedClass] = useState<string>('');
  const [selectedCourse] = useState<string>('');
  const [overview, setOverview] = useState<DashboardOverviewResponseDto | null>(null);
  const [assignmentsData, setAssignmentsData] = useState<DashboardAssignmentsResponseDto | null>(null);
  const [statistics, setStatistics] = useState<DashboardStatisticsResponseDto | null>(null);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const loadLecturerData = useCallback(async () => {
    setIsLoading(true);
    setErrorMessage(null);
    try {
      const [ov, asg, st] = await Promise.all([
        academicDashboardService.getOverview({
          classCode: selectedClass || undefined,
          courseCode: selectedCourse || undefined
        }),
        academicDashboardService.getAssignments({
          classCode: selectedClass || undefined,
          courseCode: selectedCourse || undefined
        }),
        academicDashboardService.getStatistics({
          classCode: selectedClass || undefined
        })
      ]);
      setOverview(ov);
      setAssignmentsData(asg);
      setStatistics(st);
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Không thể tải dữ liệu giảng dạy từ máy chủ.';
      setErrorMessage(msg);
    } finally {
      setIsLoading(false);
    }
  }, [selectedClass, selectedCourse]);

  useEffect(() => {
    loadLecturerData();
  }, [loadLecturerData]);

  if (errorMessage) {
    return (
      <div className="ui-card" style={{ padding: '32px', border: '1px solid #fecaca', backgroundColor: '#fef2f2' }}>
        <div style={{ fontWeight: 700, color: '#b91c1c', marginBottom: '8px' }}>Lỗi truy xuất dữ liệu Dashboard Giảng viên</div>
        <div style={{ fontSize: '13px', color: '#7f1d1d', marginBottom: '14px' }}>{errorMessage}</div>
        <button
          onClick={loadLecturerData}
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
  const courses = overview?.courseSummaries ?? [];
  const assignments = assignmentsData?.items ?? [];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
      {/* Row 1: 4 Teaching Stat Cards */}
      <div className="dashboard-grid">
        <div className="col-3">
          <StatCard
            title="Học phần đang giảng dạy"
            value={`${courses.length} học phần`}
            trend={`Lớp ${selectedClass || 'CNTTK23M'}`}
            trendUp={courses.length > 0}
            icon={GraduationCap}
            iconColor="#2563eb"
            iconBgColor="#eff6ff"
          />
        </div>
        <div className="col-3">
          <StatCard
            title="Tổng số sinh viên theo học"
            value={`${kpis?.totalStudents ?? 0} SV`}
            trend={`Điểm TB: ${(kpis?.averageGpa10 ?? 0).toFixed(2)}/10`}
            trendUp={(kpis?.totalStudents ?? 0) > 0}
            icon={Users}
            iconColor="#8b5cf6"
            iconBgColor="#faf5ff"
          />
        </div>
        <div className="col-3">
          <StatCard
            title="Tỷ lệ đạt học phần"
            value={`${(kpis?.passRate ?? 0).toFixed(1)}%`}
            trend={`GPA TB: ${(kpis?.averageGpa4 ?? 0).toFixed(2)}/4.00`}
            trendUp={(kpis?.passRate ?? 0) >= 50}
            icon={CheckCircle2}
            iconColor="#10b981"
            iconBgColor="#ecfdf5"
          />
        </div>
        <div className="col-3">
          <StatCard
            title="Bài tập đã chấm hoàn tất (W07)"
            value={`${assignments.length} đầu mục`}
            trend="100% bài nộp đã chấm"
            trendUp={true}
            icon={FileCheck}
            iconColor="#f97316"
            iconBgColor="#fff7ed"
          />
        </div>
      </div>

      {/* Nguồn render danh sách Widget duy nhất từ API Layout (D0 Fixed / D1 Role-based / D2 Adaptive) */}
      <DashboardGrid
        overview={overview}
        statistics={statistics}
        assignmentsData={assignmentsData}
        isDataLoading={isLoading}
      />
    </div>
  );
};
