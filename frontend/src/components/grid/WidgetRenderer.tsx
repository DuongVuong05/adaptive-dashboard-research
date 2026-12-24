import React, { useState } from 'react';
import {
  AlertTriangle,
  Trophy,
  Mail,
  UserCheck,
  ArrowRight,
  BookMarked,
  PieChart,
  CheckSquare,
  Clock
} from 'lucide-react';
import {
  DashboardOverviewResponseDto,
  DashboardStatisticsResponseDto,
  DashboardAssignmentsResponseDto
} from '../../api';
import { LineChartWidget } from '../widgets/LineChartWidget';
import { DonutChartWidget } from '../widgets/DonutChartWidget';
import { BarChartWidget } from '../widgets/BarChartWidget';
import { AnnouncementWidget } from '../widgets/AnnouncementWidget';
import { useDashboard } from '../../context/DashboardContext';

export interface WidgetRendererProps {
  widgetCode: string;
  overview: DashboardOverviewResponseDto | null;
  statistics?: DashboardStatisticsResponseDto | null;
  assignmentsData?: DashboardAssignmentsResponseDto | null;
}

export const WidgetRenderer: React.FC<WidgetRendererProps> = ({
  widgetCode,
  overview,
  statistics,
  assignmentsData
}) => {
  const { logInteraction, currentRole } = useDashboard();
  const [studentTab, setStudentTab] = useState<'Subjects' | 'Comparison'>('Subjects');

  const kpis = overview?.kpis;
  const courseSummaries = overview?.courseSummaries ?? [];
  const topStudents = overview?.topStudents ?? [];
  const followUpStudents = overview?.followUpStudents ?? [];
  const schedules = overview?.schedules ?? [];
  const notifications = overview?.notifications ?? [];
  const profile = overview?.studentProfile;
  const studentCourses = profile?.courses ?? [];
  const letterDist = (statistics?.letterDistribution ?? []).filter(x => x.count > 0);
  const courseStats = statistics?.courseStatistics ?? [];
  const assignments = assignmentsData?.items ?? [];

  switch (widgetCode) {
    // =========================================================================
    // LEADERSHIP WIDGETS: W01, W02, W03, W04
    // =========================================================================
    case 'W01':
      return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '12px' }}>
          {/* 3 Macro KPI Summary Boxes */}
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: '10px' }}>
            <div style={{ padding: '10px 12px', borderRadius: '10px', backgroundColor: '#eff6ff', border: '1px solid #bfdbfe' }}>
              <div style={{ fontSize: '11px', color: '#1e40af', fontWeight: 700 }}>Tổng sinh viên</div>
              <div style={{ fontSize: '19px', fontWeight: 800, color: '#1d4ed8', marginTop: '2px' }}>
                {kpis?.totalStudents ?? 0} SV
              </div>
            </div>
            <div style={{ padding: '10px 12px', borderRadius: '10px', backgroundColor: '#ecfdf5', border: '1px solid #a7f3d0' }}>
              <div style={{ fontSize: '11px', color: '#065f46', fontWeight: 700 }}>Sinh viên Xuất sắc</div>
              <div style={{ fontSize: '19px', fontWeight: 800, color: '#059669', marginTop: '2px' }}>
                {kpis?.honorCount ?? 0} SV
              </div>
            </div>
            <div style={{ padding: '10px 12px', borderRadius: '10px', backgroundColor: '#faf5ff', border: '1px solid #e9d5ff' }}>
              <div style={{ fontSize: '11px', color: '#6b21a8', fontWeight: 700 }}>Cần theo dõi</div>
              <div style={{ fontSize: '19px', fontWeight: 800, color: '#7c3aed', marginTop: '2px' }}>
                {kpis?.followUpCount ?? followUpStudents.length} SV
              </div>
            </div>
          </div>

          {/* Bảng xếp hạng kết quả học tập lớp CNTT K23M */}
          <div style={{ display: 'flex', flexDirection: 'column', gap: '6px' }}>
            <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
              <span style={{ fontSize: '12px', fontWeight: 800, color: 'var(--text-heading)', display: 'flex', alignItems: 'center', gap: '6px' }}>
                <Trophy size={14} color="#2563eb" />
                Xếp hạng kết quả học tập lớp CNTT K23M
              </span>
              <span style={{ fontSize: '11px', fontWeight: 700, color: '#2563eb', backgroundColor: '#eff6ff', padding: '1px 8px', borderRadius: '9999px' }}>
                {topStudents.length} sinh viên
              </span>
            </div>

            {topStudents.length === 0 ? (
              <div style={{ padding: '14px', textAlign: 'center', color: 'var(--text-muted)', fontSize: '12px' }}>
                Không có sinh viên nào trong lớp được chọn.
              </div>
            ) : (
              <div style={{ overflowX: 'auto' }}>
                <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: '11.5px' }}>
                  <thead>
                    <tr style={{ borderBottom: '1px solid var(--border-card)', color: 'var(--text-muted)', textAlign: 'left' }}>
                      <th style={{ padding: '5px 4px' }}>#</th>
                      <th style={{ padding: '5px 4px' }}>Mã SV</th>
                      <th style={{ padding: '5px 4px' }}>Họ và tên</th>
                      <th style={{ padding: '5px 4px' }}>Ngày sinh</th>
                      <th style={{ padding: '5px 4px' }}>ĐTB (10)</th>
                      <th style={{ padding: '5px 4px' }}>GPA (4)</th>
                    </tr>
                  </thead>
                  <tbody>
                    {topStudents.map(st => (
                      <tr
                        key={st.studentCode}
                        style={{
                          borderBottom: '1px solid var(--border-card)',
                          backgroundColor: st.rank === 1 ? 'rgba(37, 99, 235, 0.06)' : 'transparent'
                        }}
                      >
                        <td style={{ padding: '6px 4px', fontWeight: 800, color: st.rank === 1 ? '#d97706' : 'var(--text-heading)' }}>
                          #{st.rank}
                        </td>
                        <td style={{ padding: '6px 4px', fontFamily: 'monospace', fontWeight: 700, color: '#2563eb' }}>
                          {st.studentCode}
                        </td>
                        <td style={{ padding: '6px 4px', fontWeight: st.rank === 1 ? 800 : 600, color: 'var(--text-heading)' }}>
                          {st.fullName}
                        </td>
                        <td style={{ padding: '6px 4px', color: 'var(--text-muted)' }}>{st.dateOfBirth}</td>
                        <td style={{ padding: '6px 4px', fontWeight: 800, color: '#059669' }}>{st.gpa10.toFixed(2)}</td>
                        <td style={{ padding: '6px 4px', fontWeight: 800, color: '#2563eb' }}>{st.gpa4.toFixed(2)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>

          {/* Cảnh báo sinh viên cần theo dõi học tập */}
          {followUpStudents.length > 0 && (
            <div style={{ display: 'flex', flexDirection: 'column', gap: '6px', paddingTop: '6px', borderTop: '1px dashed var(--border-card)' }}>
              <span style={{ fontSize: '11.5px', fontWeight: 800, color: '#b45309', display: 'flex', alignItems: 'center', gap: '5px' }}>
                <AlertTriangle size={13} color="#d97706" />
                Sinh viên cần theo dõi học tập ({followUpStudents.length} SV)
              </span>
              {followUpStudents.map(st => (
                <div
                  key={st.studentCode}
                  style={{
                    padding: '7px 10px',
                    borderRadius: '8px',
                    backgroundColor: '#fffbeb',
                    border: '1px solid #fde68a',
                    display: 'flex',
                    justifyContent: 'space-between',
                    alignItems: 'center',
                    fontSize: '11.5px'
                  }}
                >
                  <div>
                    <strong style={{ color: '#92400e' }}>{st.fullName} ({st.studentCode})</strong>
                    <span style={{ color: '#78350f', marginLeft: '6px' }}>• {st.note}</span>
                  </div>
                  <span style={{ fontWeight: 800, color: '#b45309', whiteSpace: 'nowrap' }}>
                    GPA {st.gpa4.toFixed(2)} ({st.gpa10.toFixed(2)}/10)
                  </span>
                </div>
              ))}
            </div>
          )}
        </div>
      );

    case 'W02':
      // Biểu đồ cột nhóm SVG: Phân bố kết quả học tập & Tỷ lệ hoàn thành học phần
      return <BarChartWidget overview={overview} statistics={statistics} />;

    case 'W03':
      // Biểu đồ đường kép & miền SVG: Xu hướng kết quả học tập theo học kỳ & học phần
      return <LineChartWidget mode="LEADERSHIP" overview={overview} statistics={statistics} />;

    case 'W04':
      // Biểu đồ tròn rỗng SVG: Thống kê theo khoa/lớp + Điểm TB 5 học phần nền tảng (IT001-IT005)
      return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '12px' }}>
          <DonutChartWidget overview={overview} statistics={statistics} />

          {courseStats.length > 0 && (
            <div style={{ display: 'flex', flexDirection: 'column', gap: '7px', paddingTop: '8px', borderTop: '1px dashed var(--border-card)' }}>
              <div style={{ fontSize: '12px', fontWeight: 800, color: 'var(--text-heading)' }}>
                Điểm trung bình 5 học phần nền tảng (IT001–IT005)
              </div>
              {courseStats.map(c => (
                <div key={c.courseCode} style={{ display: 'flex', flexDirection: 'column', gap: '3px' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '11.5px' }}>
                    <span style={{ fontWeight: 700, color: 'var(--text-heading)' }}>
                      {c.courseCode} – {c.courseName}
                    </span>
                    <span style={{ fontWeight: 800, color: '#2563eb' }}>
                      TB: {c.averageScore10.toFixed(2)}/10 (Min {c.minScore10} – Max {c.maxScore10})
                    </span>
                  </div>
                  <div style={{ height: '6px', backgroundColor: '#e2e8f0', borderRadius: '9999px', overflow: 'hidden' }}>
                    <div
                      style={{
                        width: `${Math.min(100, c.averageScore10 * 10)}%`,
                        height: '100%',
                        backgroundColor: '#2563eb',
                        borderRadius: '9999px'
                      }}
                    />
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      );

    // =========================================================================
    // LECTURER WIDGETS: W05, W06, W07, W08, W09
    // =========================================================================
    case 'W05':
      return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '9px' }}>
          {assignments.length === 0 ? (
            <div style={{ padding: '16px', textAlign: 'center', color: 'var(--text-muted)', fontSize: '12.5px' }}>
              Chưa có bài tập nào cho bộ lọc hiện tại.
            </div>
          ) : (
            <>
              {assignments.map(asg => (
                <div
                  key={asg.assignmentId}
                  style={{
                    padding: '10px 12px',
                    borderRadius: '10px',
                    backgroundColor: 'var(--bg-body)',
                    border: '1px solid var(--border-card)',
                    display: 'flex',
                    flexDirection: 'column',
                    gap: '5px'
                  }}
                >
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '8px' }}>
                    <span style={{ fontSize: '12px', fontWeight: 700, color: 'var(--text-heading)' }}>{asg.title}</span>
                    <span style={{ fontSize: '11px', fontWeight: 800, color: '#059669', whiteSpace: 'nowrap' }}>
                      {asg.gradedCount}/{asg.totalSubmissions} đã chấm
                    </span>
                  </div>
                  <div style={{ height: '6px', backgroundColor: '#e2e8f0', borderRadius: '9999px', overflow: 'hidden' }}>
                    <div
                      style={{
                        width: `${asg.completionPercent}%`,
                        height: '100%',
                        backgroundColor: '#10b981',
                        borderRadius: '9999px'
                      }}
                    />
                  </div>
                  <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '11px', color: 'var(--text-muted)' }}>
                    <span>Trọng số: {asg.weightPercent}% • Hoàn tất {asg.completionPercent}%</span>
                    <span>Hạn: {new Date(asg.dueDate).toLocaleDateString('vi-VN')}</span>
                  </div>
                </div>
              ))}

              <button
                onClick={() => logInteraction('CLICK', 'W05', { action: 'OPEN_GRADEBOOK' })}
                style={{
                  marginTop: '4px',
                  padding: '8px 14px',
                  borderRadius: '9px',
                  backgroundColor: 'var(--bg-card)',
                  border: '1px solid var(--border-card)',
                  color: '#2563eb',
                  fontSize: '12px',
                  fontWeight: 700,
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  gap: '6px',
                  cursor: 'pointer'
                }}
              >
                <span>Vào sổ điểm chi tiết học kỳ</span>
                <ArrowRight size={13} />
              </button>
            </>
          )}
        </div>
      );

    case 'W06':
      return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '12px' }}>
          <LineChartWidget
            mode="LECTURER"
            overview={overview}
            statistics={statistics}
            assignmentsData={assignmentsData}
          />

          <div style={{ display: 'flex', flexDirection: 'column', gap: '8px', paddingTop: '6px', borderTop: '1px dashed var(--border-card)' }}>
            {courseSummaries.map(c => (
              <div
                key={c.courseCode}
                style={{
                  padding: '9px 12px',
                  borderRadius: '10px',
                  backgroundColor: 'var(--bg-body)',
                  border: '1px solid var(--border-card)',
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'center',
                  fontSize: '12px'
                }}
              >
                <div>
                  <div style={{ fontWeight: 700, color: 'var(--text-heading)' }}>
                    [{c.courseCode}] {c.courseName}
                  </div>
                  <div style={{ fontSize: '11px', color: 'var(--text-muted)', marginTop: '2px' }}>
                    Sĩ số: {c.enrolledCount} SV • Số bài tập: {c.assignmentCount}
                  </div>
                </div>
                <div style={{ textAlign: 'right' }}>
                  <div style={{ fontWeight: 800, color: '#059669' }}>Nộp & chấm: {c.gradedRate}%</div>
                  <div style={{ fontSize: '11px', color: '#2563eb', fontWeight: 600 }}>ĐTB: {c.averageScore10.toFixed(2)}/10</div>
                </div>
              </div>
            ))}
          </div>
        </div>
      );

    case 'W07':
      return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '12px' }}>
          {/* Phổ điểm theo học phần */}
          <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
            {courseStats.map(cs => (
              <div key={cs.courseCode} style={{ display: 'flex', flexDirection: 'column', gap: '4px' }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '12px' }}>
                  <span style={{ fontWeight: 700, color: 'var(--text-heading)' }}>
                    {cs.courseCode} – {cs.courseName}
                  </span>
                  <span style={{ fontWeight: 800, color: '#2563eb' }}>
                    TB: {cs.averageScore10.toFixed(2)}/10 ({cs.highAchieverCount}/{cs.studentCount} SV ≥ 8.0)
                  </span>
                </div>
                <div style={{ height: '7px', backgroundColor: '#e2e8f0', borderRadius: '9999px', overflow: 'hidden' }}>
                  <div
                    style={{
                      width: `${Math.min(100, cs.averageScore10 * 10)}%`,
                      height: '100%',
                      backgroundColor: '#2563eb',
                      borderRadius: '9999px'
                    }}
                  />
                </div>
              </div>
            ))}
          </div>

          {/* Phân bố xếp loại điểm chữ */}
          {letterDist.length > 0 && (
            <div style={{ display: 'flex', flexDirection: 'column', gap: '7px', paddingTop: '8px', borderTop: '1px dashed var(--border-card)' }}>
              <div style={{ fontSize: '11.5px', fontWeight: 800, color: 'var(--text-heading)' }}>
                Phổ điểm chữ lớp phụ trách ({statistics?.totalEnrollments ?? 30} lượt học phần)
              </div>
              {letterDist.map(item => (
                <div key={item.letterGrade} style={{ display: 'flex', alignItems: 'center', gap: '10px', fontSize: '11.5px' }}>
                  <span style={{ width: '58px', fontWeight: 700, color: 'var(--text-heading)' }}>Loại {item.letterGrade}</span>
                  <div style={{ flex: 1, height: '7px', borderRadius: '9999px', backgroundColor: '#e2e8f0', overflow: 'hidden' }}>
                    <div
                      style={{
                        width: `${Math.min(100, item.percentage)}%`,
                        height: '100%',
                        backgroundColor: item.letterGrade.startsWith('A')
                          ? '#10b981'
                          : item.letterGrade.startsWith('B')
                          ? '#2563eb'
                          : '#f59e0b',
                        borderRadius: '9999px'
                      }}
                    />
                  </div>
                  <span style={{ width: '85px', textAlign: 'right', fontWeight: 700, color: 'var(--text-muted)' }}>
                    {item.count} lượt ({item.percentage}%)
                  </span>
                </div>
              ))}
            </div>
          )}
        </div>
      );

    case 'W08':
      return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '9px' }}>
          {followUpStudents.length === 0 ? (
            <div style={{ padding: '16px', textAlign: 'center', color: 'var(--text-muted)', fontSize: '12.5px' }}>
              Không có sinh viên nào thuộc diện cảnh báo.
            </div>
          ) : (
            followUpStudents.map(st => (
              <div
                key={st.studentCode}
                style={{
                  padding: '10px 12px',
                  borderRadius: '10px',
                  backgroundColor: '#fffbeb',
                  border: '1px solid #fde68a',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'space-between',
                  gap: '10px'
                }}
              >
                <div style={{ display: 'flex', flexDirection: 'column', gap: '3px' }}>
                  <span style={{ fontWeight: 700, fontSize: '12.5px', color: '#92400e', display: 'flex', alignItems: 'center', gap: '5px' }}>
                    <AlertTriangle size={14} color="#d97706" />
                    {st.fullName} ({st.studentCode})
                  </span>
                  <div style={{ fontSize: '11.5px', color: '#78350f' }}>
                    {st.note} • Chuyên cần: {st.attendanceRate}% • GPA: <strong>{st.gpa4.toFixed(2)}</strong> ({st.gpa10.toFixed(2)}/10)
                  </div>
                </div>
                <button
                  onClick={() => logInteraction('CLICK', 'W08', { studentCode: st.studentCode, action: 'NOTIFY_STUDENT' })}
                  style={{
                    padding: '5px 10px',
                    borderRadius: '7px',
                    backgroundColor: '#ffffff',
                    border: '1px solid #fcd34d',
                    color: '#b45309',
                    fontSize: '11px',
                    fontWeight: 700,
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: '4px',
                    cursor: 'pointer',
                    whiteSpace: 'nowrap',
                    flexShrink: 0
                  }}
                >
                  <Mail size={12} />
                  <span>Gửi nhắc nhở</span>
                </button>
              </div>
            ))
          )}
        </div>
      );

    case 'W09':
    case 'W13':
      return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
          {schedules.length === 0 ? (
            <div style={{ padding: '16px', textAlign: 'center', color: 'var(--text-muted)', fontSize: '12.5px' }}>
              Chưa có lịch học/giảng dạy trong tuần.
            </div>
          ) : (
            schedules.map((sch, idx) => (
              <div
                key={sch.scheduleId}
                onClick={e => {
                  // ĐỢT A (A4): tránh đếm trùng với CLICK tổng quát trên card widget.
                  e.stopPropagation();
                  logInteraction('CLICK', widgetCode, { courseCode: sch.courseCode, day: sch.dayOfWeekCode });
                }}
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'space-between',
                  padding: '10px 12px',
                  borderRadius: '10px',
                  backgroundColor: idx === 0 ? 'rgba(37, 99, 235, 0.06)' : 'var(--bg-body)',
                  border: idx === 0 ? '1px solid #bfdbfe' : '1px solid var(--border-card)',
                  cursor: 'pointer',
                  gap: '10px'
                }}
              >
                <div style={{ display: 'flex', alignItems: 'center', gap: '10px', minWidth: 0 }}>
                  <span
                    style={{
                      minWidth: '58px',
                      textAlign: 'center',
                      padding: '5px 8px',
                      borderRadius: '8px',
                      backgroundColor: '#2563eb',
                      color: '#ffffff',
                      fontWeight: 800,
                      fontSize: '11.5px',
                      flexShrink: 0
                    }}
                  >
                    {sch.dayOfWeekCode} • {sch.sessionPeriod}
                  </span>
                  <div style={{ minWidth: 0 }}>
                    <div style={{ fontSize: '12.5px', fontWeight: 700, color: 'var(--text-heading)' }}>
                      [{sch.courseCode}] {sch.sessionTitle}
                    </div>
                    <div style={{ fontSize: '11.5px', color: 'var(--text-muted)', marginTop: '2px' }}>
                      {sch.startTime} – {sch.endTime} • <strong style={{ color: '#2563eb' }}>{sch.room}</strong> • {sch.lecturerName}
                    </div>
                  </div>
                </div>

                {widgetCode === 'W09' ? (
                  <button
                    onClick={e => {
                      e.stopPropagation();
                      logInteraction('CLICK', 'W09', { courseCode: sch.courseCode, action: 'ATTENDANCE' });
                    }}
                    style={{
                      padding: '5px 10px',
                      borderRadius: '7px',
                      backgroundColor: idx === 0 ? '#2563eb' : 'var(--bg-card)',
                      color: idx === 0 ? '#ffffff' : 'var(--text-heading)',
                      border: idx === 0 ? 'none' : '1px solid var(--border-card)',
                      fontSize: '11px',
                      fontWeight: 700,
                      display: 'inline-flex',
                      alignItems: 'center',
                      gap: '4px',
                      cursor: 'pointer',
                      whiteSpace: 'nowrap',
                      flexShrink: 0
                    }}
                  >
                    <UserCheck size={12} />
                    <span>{idx === 0 ? 'Điểm danh' : sch.classCode}</span>
                  </button>
                ) : (
                  <button
                    onClick={e => {
                      e.stopPropagation();
                      logInteraction('CLICK', 'W13', { courseCode: sch.courseCode, action: 'VIEW_MATERIALS' });
                    }}
                    style={{
                      padding: '5px 10px',
                      borderRadius: '7px',
                      backgroundColor: 'var(--bg-card)',
                      color: '#2563eb',
                      border: '1px solid #bfdbfe',
                      fontSize: '11px',
                      fontWeight: 700,
                      display: 'inline-flex',
                      alignItems: 'center',
                      gap: '4px',
                      cursor: 'pointer',
                      whiteSpace: 'nowrap',
                      flexShrink: 0
                    }}
                  >
                    <BookMarked size={12} />
                    <span>Tài liệu</span>
                  </button>
                )}
              </div>
            ))
          )}
        </div>
      );

    // =========================================================================
    // STUDENT WIDGETS: W10, W11, W12
    // =========================================================================
    case 'W10':
      return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '12px' }}>
          {/* Interactive Tab Switcher: Bảng điểm vs Biểu đồ so sánh ĐTB lớp */}
          <div style={{ display: 'flex', alignItems: 'center', gap: '8px', borderBottom: '1px solid var(--border-card)', paddingBottom: '8px' }}>
            <button
              onClick={() => {
                setStudentTab('Subjects');
                logInteraction('CLICK', 'W10', { tab: 'Subjects' });
              }}
              style={{
                padding: '5px 12px',
                borderRadius: '8px',
                fontSize: '12px',
                fontWeight: studentTab === 'Subjects' ? 700 : 500,
                color: studentTab === 'Subjects' ? '#2563eb' : 'var(--text-muted)',
                backgroundColor: studentTab === 'Subjects' ? '#eff6ff' : 'transparent',
                border: studentTab === 'Subjects' ? '1px solid #bfdbfe' : '1px solid transparent',
                cursor: 'pointer'
              }}
            >
              Bảng điểm 5 học phần ({studentCourses.length})
            </button>
            <button
              onClick={() => {
                setStudentTab('Comparison');
                logInteraction('CLICK', 'W10', { tab: 'Comparison' });
              }}
              style={{
                padding: '5px 12px',
                borderRadius: '8px',
                fontSize: '12px',
                fontWeight: studentTab === 'Comparison' ? 700 : 500,
                color: studentTab === 'Comparison' ? '#2563eb' : 'var(--text-muted)',
                backgroundColor: studentTab === 'Comparison' ? '#eff6ff' : 'transparent',
                border: studentTab === 'Comparison' ? '1px solid #bfdbfe' : '1px solid transparent',
                cursor: 'pointer'
              }}
            >
              Biểu đồ so sánh với ĐTB lớp
            </button>
          </div>

          {studentTab === 'Subjects' ? (
            <div style={{ overflowX: 'auto' }}>
              <table style={{ width: '100%', borderCollapse: 'collapse', fontSize: '12px' }}>
                <thead>
                  <tr style={{ borderBottom: '1px solid var(--border-card)', color: 'var(--text-muted)', textAlign: 'left' }}>
                    <th style={{ padding: '6px' }}>Mã HP</th>
                    <th style={{ padding: '6px' }}>Tên học phần</th>
                    <th style={{ padding: '6px' }}>TC</th>
                    <th style={{ padding: '6px' }}>Hệ 10</th>
                    <th style={{ padding: '6px' }}>Hệ 4</th>
                    <th style={{ padding: '6px' }}>Chữ</th>
                    <th style={{ padding: '6px' }}>ĐTB Lớp</th>
                  </tr>
                </thead>
                <tbody>
                  {studentCourses.map(c => (
                    <tr key={c.courseCode} style={{ borderBottom: '1px solid var(--border-card)' }}>
                      <td style={{ padding: '8px 6px', fontFamily: 'monospace', fontWeight: 700, color: '#2563eb' }}>
                        {c.courseCode}
                      </td>
                      <td style={{ padding: '8px 6px', fontWeight: 600, color: 'var(--text-heading)' }}>{c.courseName}</td>
                      <td style={{ padding: '8px 6px', color: 'var(--text-muted)' }}>{c.credits}</td>
                      <td style={{ padding: '8px 6px', fontWeight: 800, color: '#059669' }}>
                        {c.totalScore !== null ? c.totalScore.toFixed(1) : 'N/A'}
                      </td>
                      <td style={{ padding: '8px 6px', fontWeight: 700, color: '#2563eb' }}>
                        {c.gradePoint4 !== null ? c.gradePoint4.toFixed(2) : 'N/A'}
                      </td>
                      <td style={{ padding: '8px 6px' }}>
                        <span
                          style={{
                            padding: '2px 7px',
                            borderRadius: '9999px',
                            fontWeight: 800,
                            fontSize: '11px',
                            backgroundColor: '#ecfdf5',
                            color: '#059669'
                          }}
                        >
                          {c.letterGrade}
                        </span>
                      </td>
                      <td style={{ padding: '8px 6px', color: 'var(--text-muted)', fontWeight: 600 }}>
                        {c.classAverageScore !== null ? c.classAverageScore.toFixed(2) : 'N/A'}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : (
            <div style={{ display: 'flex', flexDirection: 'column', gap: '10px' }}>
              {studentCourses.map(c => {
                const myScore = c.totalScore ?? 0;
                const classAvg = c.classAverageScore ?? 0;
                const diff = Math.round((myScore - classAvg) * 100) / 100;
                return (
                  <div key={c.courseCode} style={{ display: 'flex', flexDirection: 'column', gap: '4px' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '12px' }}>
                      <span style={{ fontWeight: 700, color: 'var(--text-heading)' }}>
                        {c.courseCode} – {c.courseName}
                      </span>
                      <span style={{ fontWeight: 700, color: diff >= 0 ? '#059669' : '#d97706' }}>
                        Cá nhân: {myScore.toFixed(1)} vs Lớp: {classAvg.toFixed(2)} ({diff >= 0 ? `+${diff.toFixed(2)}` : diff.toFixed(2)})
                      </span>
                    </div>
                    <div style={{ height: '7px', backgroundColor: '#e2e8f0', borderRadius: '9999px', overflow: 'hidden' }}>
                      <div
                        style={{
                          width: `${Math.min(100, myScore * 10)}%`,
                          height: '100%',
                          backgroundColor: diff >= 0 ? '#10b981' : '#f59e0b',
                          borderRadius: '9999px'
                        }}
                      />
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </div>
      );

    case 'W11':
      return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
          {assignments.map(asg => (
            <div
              key={asg.assignmentId}
              style={{
                padding: '9px 12px',
                borderRadius: '10px',
                backgroundColor: 'var(--bg-body)',
                border: '1px solid var(--border-card)',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'space-between',
                gap: '8px'
              }}
            >
              <div>
                <div style={{ fontSize: '12px', fontWeight: 700, color: 'var(--text-heading)' }}>{asg.title}</div>
                <div style={{ fontSize: '11px', color: 'var(--text-muted)', marginTop: '2px' }}>
                  Trọng số: {asg.weightPercent}% • Hạn: {new Date(asg.dueDate).toLocaleDateString('vi-VN')}
                </div>
              </div>
              <div style={{ textAlign: 'right', flexShrink: 0 }}>
                <div style={{ fontSize: '12.5px', fontWeight: 800, color: '#059669' }}>
                  {asg.myScore !== null ? `${asg.myScore.toFixed(1)}/${asg.maxScore}` : 'Chưa chấm'}
                </div>
                <span
                  style={{
                    fontSize: '10px',
                    fontWeight: 700,
                    color: '#059669',
                    backgroundColor: '#ecfdf5',
                    padding: '1px 7px',
                    borderRadius: '9999px'
                  }}
                >
                  {asg.myStatus}
                </span>
              </div>
            </div>
          ))}
        </div>
      );

    case 'W12': {
      // Tiến độ học tập cá nhân: 100% tính từ dữ liệu thật (studentProfile & courses)
      if (!profile) {
        return (
          <div style={{ padding: '20px', textAlign: 'center', color: 'var(--text-muted)', fontSize: '12px' }}>
            Chưa có dữ liệu tiến độ học tập cá nhân.
          </div>
        );
      }

      const targetCredits = Math.max(1, profile.targetCredits || 15);
      const passedCourses = studentCourses.filter(c => c.isPassed === true);
      const failedCourses = studentCourses.filter(c => c.isPassed === false);
      const pendingCourses = studentCourses.filter(c => c.isPassed === null || c.isPassed === undefined);

      const passedCredits = passedCourses.reduce((sum, c) => sum + c.credits, 0);
      const pendingCredits = pendingCourses.reduce((sum, c) => sum + c.credits, 0);
      const failedCredits = failedCourses.reduce((sum, c) => sum + c.credits, 0);
      const remainingCredits = Math.max(0, targetCredits - passedCredits - pendingCredits - failedCredits);

      const creditSegments = [
        { name: `Đã hoàn thành (${passedCourses.length} môn)`, credits: passedCredits, color: '#10b981' },
        { name: `Đang học (${pendingCourses.length} môn)`, credits: pendingCredits, color: '#2563eb' },
        { name: `Cần cải thiện (${failedCourses.length} môn)`, credits: failedCredits, color: '#ef4444' },
        { name: 'Chưa đăng ký', credits: remainingCredits, color: '#cbd5e1' }
      ].filter(seg => seg.credits > 0);

      const totalSegmentCredits = Math.max(1, creditSegments.reduce((sum, s) => sum + s.credits, 0));
      const completionPct = Math.round((passedCredits / targetCredits) * 100);

      const donutSize = 128;
      const strokeW = 18;
      const radius = (donutSize - strokeW) / 2;
      const circ = 2 * Math.PI * radius;
      let offset = 0;

      return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '12px', fontSize: '12.5px' }}>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(2, 1fr)', gap: '10px' }}>
            <div style={{ padding: '10px 12px', borderRadius: '10px', backgroundColor: '#eff6ff', border: '1px solid #bfdbfe' }}>
              <div style={{ fontSize: '11px', color: '#1e40af', fontWeight: 700 }}>GPA Hệ 4.0</div>
              <div style={{ fontSize: '19px', fontWeight: 800, color: '#2563eb' }}>
                {profile.currentGpa.toFixed(2)} / 4.00
              </div>
            </div>
            <div style={{ padding: '10px 12px', borderRadius: '10px', backgroundColor: '#ecfdf5', border: '1px solid #a7f3d0' }}>
              <div style={{ fontSize: '11px', color: '#065f46', fontWeight: 700 }}>ĐTB Hệ 10.0</div>
              <div style={{ fontSize: '19px', fontWeight: 800, color: '#059669' }}>
                {profile.gpa10.toFixed(2)} / 10.0
              </div>
            </div>
          </div>

          {/* SVG Donut Chart tiến độ tín chỉ thật từ PostgreSQL */}
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: '14px' }}>
            <div style={{ position: 'relative', width: `${donutSize}px`, height: `${donutSize}px`, flexShrink: 0 }}>
              <svg width={donutSize} height={donutSize} viewBox={`0 0 ${donutSize} ${donutSize}`} style={{ transform: 'rotate(-90deg)' }}>
                {creditSegments.map((seg, i) => {
                  const arc = (seg.credits / totalSegmentCredits) * circ;
                  const strokeDasharray = `${arc} ${circ}`;
                  const strokeDashoffset = -offset;
                  offset += arc;
                  return (
                    <circle
                      key={i}
                      cx={donutSize / 2}
                      cy={donutSize / 2}
                      r={radius}
                      fill="transparent"
                      stroke={seg.color}
                      strokeWidth={strokeW}
                      strokeDasharray={strokeDasharray}
                      strokeDashoffset={strokeDashoffset}
                    />
                  );
                })}
              </svg>
              <div style={{ position: 'absolute', inset: 0, display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', textAlign: 'center', lineHeight: 1.15 }}>
                <span style={{ fontSize: '15px', fontWeight: 800, color: 'var(--text-heading)' }}>
                  {passedCredits}/{targetCredits}
                </span>
                <span style={{ fontSize: '10.5px', color: 'var(--text-muted)', fontWeight: 600 }}>Tín chỉ ({completionPct}%)</span>
              </div>
            </div>

            <div style={{ display: 'flex', flexDirection: 'column', gap: '7px', flex: 1 }}>
              <div style={{ fontSize: '12px', fontWeight: 800, color: 'var(--text-heading)', display: 'flex', alignItems: 'center', gap: '5px' }}>
                <PieChart size={14} color="#2563eb" />
                Tiến độ tích lũy học phần ({studentCourses.length} môn)
              </div>
              {creditSegments.map((seg, i) => (
                <div key={i} style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', fontSize: '11.5px' }}>
                  <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
                    <span style={{ width: '7px', height: '7px', borderRadius: '50%', backgroundColor: seg.color, flexShrink: 0 }} />
                    <span style={{ color: 'var(--text-muted)', fontWeight: 600 }}>{seg.name}</span>
                  </div>
                  <span style={{ fontWeight: 700, color: 'var(--text-heading)' }}>{seg.credits} TC</span>
                </div>
              ))}
            </div>
          </div>

          <div
            style={{
              padding: '8px 12px',
              borderRadius: '10px',
              backgroundColor: 'var(--bg-body)',
              border: '1px solid var(--border-card)',
              display: 'flex',
              justifyContent: 'space-between',
              alignItems: 'center',
              fontSize: '11.5px'
            }}
          >
            <span>Lớp {profile.classCode} • Chuyên cần: {profile.attendanceRate.toFixed(1)}%</span>
            <strong style={{ color: profile.academicStatus === 'WARNING' ? '#dc2626' : '#059669' }}>
              Trạng thái: {profile.academicStatus === 'HONORS' ? 'Xuất sắc' : profile.academicStatus === 'WARNING' ? 'Cảnh báo học vụ' : 'Bình thường'}
            </strong>
          </div>
        </div>
      );
    }

    // =========================================================================
    // SHARED CROSS-ROLE WIDGETS: W14 (Thông báo) & W15 (Công việc ưu tiên)
    // =========================================================================
    case 'W14':
      return <AnnouncementWidget notifications={notifications} />;

    case 'W15':
    default: {
      // W15 – Công việc ưu tiên: xây dựng hoàn toàn từ dữ liệu thật theo từng vai trò
      type PriorityTaskItem = {
        id: string;
        title: string;
        detail: string;
        badge: string;
        badgeBg: string;
        badgeColor: string;
      };

      const priorityTasks: PriorityTaskItem[] = [];

      if (currentRole === 'LEADERSHIP') {
        followUpStudents.slice(0, 3).forEach(st => {
          priorityTasks.push({
            id: `lead-followup-${st.studentCode}`,
            title: `Rà soát học vụ: ${st.fullName} (${st.studentCode})`,
            detail: `${st.note} • GPA ${st.gpa4.toFixed(2)}/4.0`,
            badge: st.academicStatus === 'WARNING' ? 'Cảnh báo' : 'Cần theo dõi',
            badgeBg: '#fef2f2',
            badgeColor: '#dc2626'
          });
        });

        courseSummaries
          .filter(c => c.gradedRate < 100)
          .slice(0, 2)
          .forEach(c => {
            priorityTasks.push({
              id: `lead-course-${c.courseCode}`,
              title: `Đôn đốc hoàn tất chấm điểm ${c.courseCode}`,
              detail: `${c.courseName} • Tiến độ chấm: ${c.gradedRate}%`,
              badge: 'Chấm điểm',
              badgeBg: '#fffbeb',
              badgeColor: '#b45309'
            });
          });

        notifications.slice(0, 2).forEach(n => {
          priorityTasks.push({
            id: `lead-notif-${n.notificationId}`,
            title: n.title,
            detail: n.content,
            badge: n.category || 'Thông báo',
            badgeBg: '#eff6ff',
            badgeColor: '#2563eb'
          });
        });
      } else if (currentRole === 'LECTURER') {
        assignments
          .filter(a => a.pendingCount > 0)
          .slice(0, 3)
          .forEach(a => {
            priorityTasks.push({
              id: `lec-asg-${a.assignmentId}`,
              title: `Chấm bài: ${a.title} (${a.courseCode})`,
              detail: `Còn ${a.pendingCount}/${a.totalSubmissions} bài chờ chấm • Hạn: ${new Date(a.dueDate).toLocaleDateString('vi-VN')}`,
              badge: 'Chờ chấm',
              badgeBg: '#fffbeb',
              badgeColor: '#b45309'
            });
          });

        followUpStudents.slice(0, 2).forEach(st => {
          priorityTasks.push({
            id: `lec-risk-${st.studentCode}`,
            title: `Hỗ trợ sinh viên: ${st.fullName}`,
            detail: `${st.note} • Chuyên cần ${st.attendanceRate}%`,
            badge: 'Cần hỗ trợ',
            badgeBg: '#fef2f2',
            badgeColor: '#dc2626'
          });
        });

        schedules.slice(0, 2).forEach(sch => {
          priorityTasks.push({
            id: `lec-sch-${sch.scheduleId}`,
            title: `Lịch dạy ${sch.dayOfWeekCode} (${sch.sessionPeriod}): ${sch.courseCode}`,
            detail: `${sch.sessionTitle} • Phòng ${sch.room} (${sch.startTime}–${sch.endTime})`,
            badge: 'Lịch dạy',
            badgeBg: '#eff6ff',
            badgeColor: '#2563eb'
          });
        });
      } else {
        // STUDENT
        assignments.slice(0, 3).forEach(a => {
          const isGraded = a.myStatus === 'GRADED';
          priorityTasks.push({
            id: `stu-asg-${a.assignmentId}`,
            title: `${a.courseCode}: ${a.title}`,
            detail: `Hạn nộp: ${new Date(a.dueDate).toLocaleDateString('vi-VN')} • Trọng số ${a.weightPercent}%`,
            badge: isGraded ? `Đã chấm (${a.myScore ?? '-'})` : a.myStatus,
            badgeBg: isGraded ? '#ecfdf5' : '#fffbeb',
            badgeColor: isGraded ? '#059669' : '#b45309'
          });
        });

        schedules.slice(0, 2).forEach(sch => {
          priorityTasks.push({
            id: `stu-sch-${sch.scheduleId}`,
            title: `Lịch học ${sch.dayOfWeekCode} (${sch.sessionPeriod}): ${sch.courseCode}`,
            detail: `${sch.sessionTitle} • Phòng ${sch.room} (${sch.startTime}–${sch.endTime})`,
            badge: 'Lịch học',
            badgeBg: '#eff6ff',
            badgeColor: '#2563eb'
          });
        });

        studentCourses
          .filter(c => c.totalScore !== null && c.totalScore < 7.0)
          .slice(0, 2)
          .forEach(c => {
            priorityTasks.push({
              id: `stu-review-${c.courseCode}`,
              title: `Ôn tập cải thiện: ${c.courseCode} – ${c.courseName}`,
              detail: `Điểm hiện tại: ${c.totalScore?.toFixed(1)}/10 • Chuyên cần ${c.attendanceRate}%`,
              badge: 'Cần ôn tập',
              badgeBg: '#fef2f2',
              badgeColor: '#dc2626'
            });
          });
      }

      const displayTasks = priorityTasks.slice(0, 5);

      return (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '10px' }}>
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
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
                <CheckSquare size={15} />
              </div>
              <h3 style={{ fontSize: '14px', fontWeight: 700, color: 'var(--text-heading)', margin: 0 }}>
                Công việc ưu tiên ({displayTasks.length})
              </h3>
            </div>
          </div>

          {displayTasks.length === 0 ? (
            <div
              style={{
                padding: '18px 12px',
                textAlign: 'center',
                color: 'var(--text-muted)',
                fontSize: '12px',
                backgroundColor: 'var(--bg-body)',
                borderRadius: '10px',
                border: '1px dashed var(--border-card)'
              }}
            >
              Hiện chưa có công việc ưu tiên cần xử lý ngay.
            </div>
          ) : (
            <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
              {displayTasks.map(task => (
                <div
                  key={task.id}
                  onClick={e => {
                    // ĐỢT A (A4): tránh đếm trùng với CLICK tổng quát trên card widget.
                    e.stopPropagation();
                    logInteraction('CLICK', 'W15', { taskId: task.id });
                  }}
                  style={{
                    padding: '9px 12px',
                    borderRadius: '10px',
                    backgroundColor: 'var(--bg-body)',
                    border: '1px solid var(--border-card)',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'space-between',
                    gap: '10px',
                    cursor: 'pointer'
                  }}
                >
                  <div style={{ minWidth: 0 }}>
                    <div style={{ fontSize: '12.5px', fontWeight: 700, color: 'var(--text-heading)' }}>
                      {task.title}
                    </div>
                    <div style={{ fontSize: '11px', color: 'var(--text-muted)', marginTop: '2px', display: 'flex', alignItems: 'center', gap: '4px' }}>
                      <Clock size={11} />
                      <span>{task.detail}</span>
                    </div>
                  </div>
                  <span
                    style={{
                      fontSize: '10.5px',
                      fontWeight: 700,
                      padding: '2px 8px',
                      borderRadius: '9999px',
                      backgroundColor: task.badgeBg,
                      color: task.badgeColor,
                      whiteSpace: 'nowrap',
                      flexShrink: 0
                    }}
                  >
                    {task.badge}
                  </span>
                </div>
              ))}
            </div>
          )}
        </div>
      );
    }
  }
};
