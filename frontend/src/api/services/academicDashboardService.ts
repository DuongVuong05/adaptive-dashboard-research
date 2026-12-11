import { apiClient } from '../client';

export interface DashboardKpisDto {
  totalStudents: number;
  totalClasses: number;
  totalCourses: number;
  averageGpa4: number;
  averageGpa10: number;
  passRate: number;
  completionRate: number;
  honorCount: number;
  normalCount: number;
  warningCount: number;
  followUpCount: number;
}

export interface ClassSummaryDto {
  classId: string;
  classCode: string;
  className: string;
  department: string;
  cohortYear: number;
  advisorName: string;
  studentCount: number;
  averageGpa4: number;
  averageGpa10: number;
  honorCount: number;
  normalCount: number;
  warningCount: number;
  passRate: number;
}

export interface CourseSummaryDto {
  courseId: string;
  courseCode: string;
  courseName: string;
  credits: number;
  semester: string;
  department: string;
  lecturerName: string;
  scheduleInfo: string;
  enrolledCount: number;
  averageScore10: number;
  passRate: number;
  assignmentCount: number;
  gradedRate: number;
}

export interface TopStudentDto {
  rank: number;
  studentCode: string;
  fullName: string;
  dateOfBirth: string;
  gender: string;
  classCode: string;
  gpa4: number;
  gpa10: number;
  totalCredits: number;
  academicStatus: string;
}

export interface FollowUpStudentDto {
  studentCode: string;
  fullName: string;
  classCode: string;
  gpa4: number;
  gpa10: number;
  academicStatus: string;
  attendanceRate: number;
  lowestCourseCode?: string;
  lowestCourseName?: string;
  lowestCourseScore?: number;
  note: string;
}

export interface StudentCourseGradeDto {
  courseCode: string;
  courseName: string;
  credits: number;
  midtermScore: number | null;
  finalScore: number | null;
  totalScore: number | null;
  gradePoint4: number | null;
  classAverageScore: number | null;
  letterGrade: string | null;
  attendanceRate: number;
  isPassed: boolean | null;
}

export interface StudentProfileSummaryDto {
  studentId: string;
  studentCode: string;
  fullName: string;
  dateOfBirth: string;
  gender: string;
  classCode: string;
  className: string;
  department: string;
  currentGpa: number;
  gpa10: number;
  totalCredits: number;
  targetCredits: number;
  academicStatus: string;
  attendanceRate: number;
  classRank: number;
  classSize: number;
  courses: StudentCourseGradeDto[];
}

export interface ScheduleItemDto {
  scheduleId: string;
  dayOfWeekCode: string;
  dayOrder: number;
  sessionPeriod: string;
  sessionTitle: string;
  courseCode: string;
  courseName: string;
  classCode: string;
  className: string;
  lecturerName: string;
  startTime: string;
  endTime: string;
  room: string;
  semester: string;
}

export interface NotificationItemDto {
  notificationId: string;
  title: string;
  content: string;
  category: string;
  targetClassCode?: string;
  createdAt: string;
}

export interface DashboardOverviewResponseDto {
  role: string;
  semester: string;
  kpis: DashboardKpisDto;
  classSummaries: ClassSummaryDto[];
  courseSummaries: CourseSummaryDto[];
  topStudents: TopStudentDto[];
  followUpStudents: FollowUpStudentDto[];
  studentProfile: StudentProfileSummaryDto | null;
  schedules: ScheduleItemDto[];
  notifications: NotificationItemDto[];
}

export interface LetterDistributionItemDto {
  letterGrade: string;
  count: number;
  percentage: number;
}

export interface CourseStatisticItemDto {
  courseCode: string;
  courseName: string;
  credits: number;
  studentCount: number;
  averageScore10: number;
  minScore10: number;
  maxScore10: number;
  passRate: number;
  highAchieverCount: number;
}

export interface DashboardStatisticsResponseDto {
  totalEnrollments: number;
  letterDistribution: LetterDistributionItemDto[];
  courseStatistics: CourseStatisticItemDto[];
  studentRanking: TopStudentDto[];
}

export interface DashboardAssignmentItemDto {
  assignmentId: string;
  courseId: string;
  courseCode: string;
  courseName: string;
  title: string;
  dueDate: string;
  maxScore: number;
  weightPercent: number;
  totalSubmissions: number;
  gradedCount: number;
  pendingCount: number;
  completionPercent: number;
  myStatus: string;
  myScore: number | null;
}

export interface DashboardAssignmentsResponseDto {
  role: string;
  totalCount: number;
  items: DashboardAssignmentItemDto[];
}

export interface DashboardGradeItemDto {
  enrollmentId: string;
  studentCode: string;
  studentName: string;
  classCode: string;
  courseCode: string;
  courseName: string;
  credits: number;
  semester: string;
  midtermScore: number | null;
  finalScore: number | null;
  totalScore: number | null;
  gradePoint4: number | null;
  letterGrade: string | null;
  classAverageScore: number | null;
  isPassed: boolean | null;
}

export interface DashboardGradesResponseDto {
  totalCount: number;
  classAverages: Record<string, number>;
  items: DashboardGradeItemDto[];
}

const buildQuery = (params: Record<string, string | undefined>): string => {
  const entries = Object.entries(params).filter(([, v]) => v !== undefined && v !== '');
  if (entries.length === 0) return '';
  const usp = new URLSearchParams(entries as [string, string][]);
  return `?${usp.toString()}`;
};

export const academicDashboardService = {
  async getOverview(params?: { classCode?: string; courseCode?: string; semester?: string }): Promise<DashboardOverviewResponseDto> {
    const q = buildQuery({
      classCode: params?.classCode,
      courseCode: params?.courseCode,
      semester: params?.semester
    });
    return apiClient.get<DashboardOverviewResponseDto>(`/dashboard/overview${q}`);
  },

  async getStatistics(params?: { classCode?: string; semester?: string }): Promise<DashboardStatisticsResponseDto> {
    const q = buildQuery({
      classCode: params?.classCode,
      semester: params?.semester
    });
    return apiClient.get<DashboardStatisticsResponseDto>(`/dashboard/statistics${q}`);
  },

  async getAssignments(params?: { classCode?: string; courseCode?: string }): Promise<DashboardAssignmentsResponseDto> {
    const q = buildQuery({
      classCode: params?.classCode,
      courseCode: params?.courseCode
    });
    return apiClient.get<DashboardAssignmentsResponseDto>(`/dashboard/assignments${q}`);
  },

  async getGrades(params?: { studentCode?: string; classCode?: string; courseCode?: string }): Promise<DashboardGradesResponseDto> {
    const q = buildQuery({
      studentCode: params?.studentCode,
      classCode: params?.classCode,
      courseCode: params?.courseCode
    });
    return apiClient.get<DashboardGradesResponseDto>(`/dashboard/grades${q}`);
  },

  async getMySchedule(): Promise<{ role: string; totalCount: number; items: ScheduleItemDto[] }> {
    return apiClient.get<{ role: string; totalCount: number; items: ScheduleItemDto[] }>('/schedules/my');
  }
};
