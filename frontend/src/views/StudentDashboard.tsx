import React, { useState, useEffect, useCallback } from 'react';
import {
  Award,
  BookOpen,
  CheckCircle2,
  Trophy
} from 'lucide-react';
import { StatCard } from '../components/widgets/StatCard';
import { TipsBanner } from '../components/widgets/TipsBanner';
import { DashboardGrid } from '../components/grid/DashboardGrid';
import {
  academicDashboardService,
  DashboardOverviewResponseDto,
  DashboardAssignmentsResponseDto
} from '../api';

export const StudentDashboard: React.FC = () => {
  const [overview, setOverview] = useState<DashboardOverviewResponseDto | null>(null);
  const [assignmentsData, setAssignmentsData] = useState<DashboardAssignmentsResponseDto | null>(null);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const loadStudentData = useCallback(async () => {
    setIsLoading(true);
    setErrorMessage(null);
    try {
      const [ov, asg] = await Promise.all([
        academicDashboardService.getOverview(),
        academicDashboardService.getAssignments()
      ]);
      setOverview(ov);
      setAssignmentsData(asg);
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Không thể tải dữ liệu học tập cá nhân từ máy chủ.';
      setErrorMessage(msg);
    } finally {
      setIsLoading(false);
    }
  }, []);

  useEffect(() => {
    loadStudentData();
  }, [loadStudentData]);

  if (errorMessage) {
    return (
      <div className="ui-card" style={{ padding: '32px', border: '1px solid #fecaca', backgroundColor: '#fef2f2' }}>
        <div style={{ fontWeight: 700, color: '#b91c1c', marginBottom: '8px' }}>Lỗi truy xuất dữ liệu Dashboard Sinh viên</div>
        <div style={{ fontSize: '13px', color: '#7f1d1d', marginBottom: '14px' }}>{errorMessage}</div>
        <button
          onClick={loadStudentData}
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

  const profile = overview?.studentProfile;
  const courses = profile?.courses ?? [];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '20px' }}>
      {/* Row 1: 4 Student Academic Stat Cards */}
      <div className="dashboard-grid">
        <div className="col-3">
          <StatCard
            title="Điểm trung bình tích lũy (GPA - W10)"
            value={`${(profile?.currentGpa ?? 0).toFixed(2)} / 4.00`}
            trend={`Hệ 10: ${(profile?.gpa10 ?? 0).toFixed(2)} / 10.0 • Lớp ${profile?.classCode ?? '—'}`}
            trendUp={(profile?.currentGpa ?? 0) >= 3.2}
            icon={Award}
            iconColor="#2563eb"
            iconBgColor="#eff6ff"
          />
        </div>
        <div className="col-3">
          <StatCard
            title="Số tín chỉ học kỳ đã tích lũy"
            value={`${profile?.totalCredits ?? 0} / ${profile?.targetCredits ?? 0} TC`}
            trend={`${courses.length} học phần đã đăng ký`}
            trendUp={(profile?.totalCredits ?? 0) > 0}
            icon={BookOpen}
            iconColor="#8b5cf6"
            iconBgColor="#faf5ff"
          />
        </div>
        <div className="col-3">
          <StatCard
            title="Tỷ lệ hoàn thành học phần (W12)"
            value={
              courses.length > 0
                ? `${((courses.filter(c => c.isPassed).length / courses.length) * 100).toFixed(1)}%`
                : '0.0%'
            }
            trend={`Đạt ${courses.filter(c => c.isPassed).length}/${courses.length} học phần`}
            trendUp={courses.length > 0}
            icon={CheckCircle2}
            iconColor="#10b981"
            iconBgColor="#ecfdf5"
          />
        </div>
        <div className="col-3">
          <StatCard
            title="Xếp loại học lực & Chuyên cần"
            value={profile?.academicStatus === 'HONORS' ? 'Xuất sắc' : profile?.academicStatus === 'WARNING' ? 'Cảnh báo' : 'Khá / Đạt'}
            trend={`Chuyên cần TB: ${(profile?.attendanceRate ?? 0).toFixed(1)}%`}
            trendUp={profile?.academicStatus !== 'WARNING'}
            icon={Trophy}
            iconColor="#f97316"
            iconBgColor="#fff7ed"
          />
        </div>
      </div>

      {/* Nguồn render danh sách Widget duy nhất từ API Layout (D0 Fixed / D1 Role-based / D2 Adaptive) */}
      <DashboardGrid
        overview={overview}
        assignmentsData={assignmentsData}
        isDataLoading={isLoading}
      />

      {/* Independent Student Study Tips Banner */}
      <TipsBanner />
    </div>
  );
};
