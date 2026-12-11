import { UserProfile, RecommendationItem, WidgetDefinition } from '../types';

export const CANONICAL_WIDGET_TITLES: Record<string, string> = {
  W01: 'Tổng số sinh viên',
  W02: 'Tỷ lệ hoàn thành học phần',
  W03: 'Xu hướng kết quả học tập',
  W04: 'Thống kê theo khoa/lớp',
  W05: 'Tiến độ bài tập',
  W06: 'Tỷ lệ nộp bài',
  W07: 'Phân bố điểm lớp',
  W08: 'Sinh viên có nguy cơ',
  W09: 'Lịch giảng dạy',
  W10: 'Điểm học tập cá nhân',
  W11: 'Bài tập sắp đến hạn',
  W12: 'Tiến độ học tập cá nhân',
  W13: 'Lịch học',
  W14: 'Thông báo',
  W15: 'Công việc ưu tiên'
};

export const CANONICAL_WIDGET_DESCRIPTIONS: Record<string, string> = {
  W01: 'Thống kê tổng số sinh viên theo hệ đào tạo, khóa học và trạng thái học vụ.',
  W02: 'Tỷ lệ sinh viên hoàn thành đúng hạn các học phần trong học kỳ hiện tại.',
  W03: 'Biểu đồ xu hướng kết quả học tập, điểm TB và biến động qua các học kỳ/học phần.',
  W04: 'Chỉ số so sánh hiệu quả đào tạo giữa các khoa và lớp hành chính.',
  W05: 'Tiến độ nộp bài, tỷ lệ chấm bài và hạn chót chấm điểm bài tập học phần.',
  W06: 'Tỷ lệ nộp bài tập và hoàn thành chấm điểm theo từng học phần phụ trách.',
  W07: 'Phổ điểm quá trình, điểm thi và tỷ lệ đạt chuẩn theo thang A/B/C/D/F.',
  W08: 'Cảnh báo sinh viên vắng nhiều, điểm quá trình thấp có nguy cơ rớt môn.',
  W09: 'Thời khóa biểu lịch dạy trong tuần, phòng học và ca giảng dạy của giảng viên.',
  W10: 'Bảng điểm các học phần đang học, điểm quá trình, điểm thành phần và điểm TB.',
  W11: 'Danh sách bài tập sắp đến hạn, trạng thái chấm điểm và điểm số cá nhân.',
  W12: 'Tiến độ tích lũy tín chỉ, tỷ lệ hoàn thành học phần và GPA cá nhân.',
  W13: 'Thời khóa biểu các lớp học phần, phòng học và ca học trong tuần.',
  W14: 'Bảng tin thông báo học vụ chung từ nhà trường và khoa theo quyền của vai trò.',
  W15: 'Danh sách công việc ưu tiên cần xử lý ngay theo vai trò.'
};

export const USER_PROFILES: Record<string, UserProfile> = {
  LEADERSHIP: {
    id: '20000000-0000-0000-0000-000000000002',
    name: 'TS. Nguyễn Văn Minh',
    title: 'TS. Nguyễn Văn Minh',
    role: 'LEADERSHIP',
    roleLabel: 'Lãnh đạo',
    department: 'Ban Giám hiệu / Ban Chủ nhiệm Khoa CNTT',
    avatarUrl: 'https://images.unsplash.com/photo-1534528741775-53994a69daeb?auto=format&fit=crop&w=150&q=80'
  },
  LECTURER: {
    id: '20000000-0000-0000-0000-000000000003',
    name: 'Thầy Nguyễn Văn Minh',
    title: 'Thầy Nguyễn Văn Minh',
    role: 'LECTURER',
    roleLabel: 'Giảng viên',
    department: 'Bộ môn Kỹ thuật Phần mềm',
    avatarUrl: 'https://images.unsplash.com/photo-1507003211169-0a1dd7228f2d?auto=format&fit=crop&w=150&q=80'
  },
  STUDENT: {
    id: '20000000-0000-0000-0000-000000000005',
    name: 'Trần Thị Mai Anh',
    title: 'Mai Anh',
    role: 'STUDENT',
    roleLabel: 'Sinh viên',
    department: 'K23 - Kỹ thuật Phần mềm',
    avatarUrl: 'https://images.unsplash.com/photo-1494790108377-be9c29b29330?auto=format&fit=crop&w=150&q=80'
  }
};

export const ALL_WIDGET_DEFINITIONS: WidgetDefinition[] = [
  // LÃNH ĐẠO (W01 - W04)
  {
    id: '30000000-0000-0000-0000-000000000001',
    code: 'W01',
    title: 'Tổng số sinh viên',
    subtitle: 'Quy mô đào tạo toàn trường theo khóa',
    category: 'Analytics',
    allowedRoles: ['LEADERSHIP'],
    defaultGridSpan: { cols: 4 },
    isMandatoryForRole: { LEADERSHIP: true },
    isDefaultForRole: { LEADERSHIP: true }
  },
  {
    id: '30000000-0000-0000-0000-000000000002',
    code: 'W02',
    title: 'Tỷ lệ hoàn thành học phần',
    subtitle: 'Chỉ số tiến độ học tập các khoa',
    category: 'Academic',
    allowedRoles: ['LEADERSHIP'],
    defaultGridSpan: { cols: 4 },
    isMandatoryForRole: { LEADERSHIP: true },
    isDefaultForRole: { LEADERSHIP: true }
  },
  {
    id: '30000000-0000-0000-0000-000000000003',
    code: 'W03',
    title: 'Xu hướng kết quả học tập',
    subtitle: 'Theo dõi biến động điểm qua các học kỳ',
    category: 'Analytics',
    allowedRoles: ['LEADERSHIP'],
    defaultGridSpan: { cols: 6 },
    isDefaultForRole: { LEADERSHIP: true }
  },
  {
    id: '30000000-0000-0000-0000-000000000004',
    code: 'W04',
    title: 'Thống kê theo khoa/lớp',
    subtitle: 'So sánh chỉ số đào tạo giữa các ngành',
    category: 'Analytics',
    allowedRoles: ['LEADERSHIP'],
    defaultGridSpan: { cols: 6 },
    isDefaultForRole: { LEADERSHIP: true }
  },

  // GIẢNG VIÊN (W05 - W09)
  {
    id: '30000000-0000-0000-0000-000000000005',
    code: 'W05',
    title: 'Tiến độ bài tập',
    subtitle: 'Danh sách bài tập và tiến độ nộp bài',
    category: 'Academic',
    allowedRoles: ['LECTURER'],
    defaultGridSpan: { cols: 6 },
    isMandatoryForRole: { LECTURER: true },
    isDefaultForRole: { LECTURER: true }
  },
  {
    id: '30000000-0000-0000-0000-000000000006',
    code: 'W06',
    title: 'Tỷ lệ nộp bài',
    subtitle: 'Tỷ lệ sinh viên nộp đúng hạn / muộn theo lớp',
    category: 'Analytics',
    allowedRoles: ['LECTURER'],
    defaultGridSpan: { cols: 6 },
    isDefaultForRole: { LECTURER: true }
  },
  {
    id: '30000000-0000-0000-0000-000000000007',
    code: 'W07',
    title: 'Phân bố điểm lớp',
    subtitle: 'Phổ điểm quá trình thang A/B/C/D/F',
    category: 'Analytics',
    allowedRoles: ['LECTURER'],
    defaultGridSpan: { cols: 6 },
    isDefaultForRole: { LECTURER: true }
  },
  {
    id: '30000000-0000-0000-0000-000000000008',
    code: 'W08',
    title: 'Sinh viên có nguy cơ',
    subtitle: 'Cảnh báo sinh viên vắng nhiều hoặc điểm kém',
    category: 'Academic',
    allowedRoles: ['LECTURER'],
    defaultGridSpan: { cols: 6 },
    isMandatoryForRole: { LECTURER: true },
    isDefaultForRole: { LECTURER: true }
  },
  {
    id: '30000000-0000-0000-0000-000000000009',
    code: 'W09',
    title: 'Lịch giảng dạy',
    subtitle: 'Thời khóa biểu giảng dạy trong tuần',
    category: 'Schedule',
    allowedRoles: ['LECTURER'],
    defaultGridSpan: { cols: 6 },
    isMandatoryForRole: { LECTURER: true },
    isDefaultForRole: { LECTURER: true }
  },

  // SINH VIÊN (W10 - W13)
  {
    id: '30000000-0000-0000-0000-000000000010',
    code: 'W10',
    title: 'Điểm học tập cá nhân',
    subtitle: 'Bảng điểm các học phần đang học',
    category: 'Academic',
    allowedRoles: ['STUDENT'],
    defaultGridSpan: { cols: 6 },
    isMandatoryForRole: { STUDENT: true },
    isDefaultForRole: { STUDENT: true }
  },
  {
    id: '30000000-0000-0000-0000-000000000011',
    code: 'W11',
    title: 'Bài tập sắp đến hạn',
    subtitle: 'Hạn nộp và nút nộp bài trực tuyến',
    category: 'Schedule',
    allowedRoles: ['STUDENT'],
    defaultGridSpan: { cols: 6 },
    isMandatoryForRole: { STUDENT: true },
    isDefaultForRole: { STUDENT: true }
  },
  {
    id: '30000000-0000-0000-0000-000000000012',
    code: 'W12',
    title: 'Tiến độ học tập cá nhân',
    subtitle: 'Tích lũy tín chỉ và đồ thị GPA',
    category: 'Academic',
    allowedRoles: ['STUDENT'],
    defaultGridSpan: { cols: 6 },
    isDefaultForRole: { STUDENT: true }
  },
  {
    id: '30000000-0000-0000-0000-000000000013',
    code: 'W13',
    title: 'Lịch học',
    subtitle: 'Thời khóa biểu phòng học và ca học',
    category: 'Schedule',
    allowedRoles: ['STUDENT'],
    defaultGridSpan: { cols: 6 },
    isMandatoryForRole: { STUDENT: true },
    isDefaultForRole: { STUDENT: true }
  },

  // DÙNG CHUNG (W14 - W15)
  {
    id: '30000000-0000-0000-0000-000000000014',
    code: 'W14',
    title: 'Thông báo',
    subtitle: 'Bản tin thông báo mới từ Nhà trường và Khoa',
    category: 'Notification',
    allowedRoles: ['LEADERSHIP', 'LECTURER', 'STUDENT'],
    defaultGridSpan: { cols: 4 },
    isMandatoryForRole: { LEADERSHIP: true, LECTURER: true, STUDENT: true },
    isDefaultForRole: { LEADERSHIP: true, LECTURER: true, STUDENT: true }
  },
  {
    id: '30000000-0000-0000-0000-000000000015',
    code: 'W15',
    title: 'Công việc ưu tiên',
    subtitle: 'Danh sách tác vụ cần xử lý ngay',
    category: 'Academic',
    allowedRoles: ['LEADERSHIP', 'LECTURER', 'STUDENT'],
    defaultGridSpan: { cols: 4 },
    isDefaultForRole: { LEADERSHIP: true, LECTURER: true, STUDENT: true }
  }
];

export const ROLE_RECOMMENDATIONS: Record<string, RecommendationItem[]> = {
  LEADERSHIP: [
    {
      id: 'rec-lead-01',
      widgetId: '30000000-0000-0000-0000-000000000003',
      widgetCode: 'W03',
      title: 'Xu hướng kết quả học tập',
      category: 'Analytics',
      matchScore: 94,
      reason: 'Được gợi ý dựa trên tần suất lọc báo cáo học kỳ của bạn (+2.0/lần).',
      source: 'HybridWeightedRanking'
    }
  ],
  LECTURER: [
    {
      id: 'rec-lec-01',
      widgetId: '30000000-0000-0000-0000-000000000006',
      widgetCode: 'W06',
      title: 'Tỷ lệ nộp bài theo lớp',
      category: 'Analytics',
      matchScore: 96,
      reason: 'Ưu tiên do bạn thường xuyên theo dõi các đợt nộp bài tập sắp đến hạn.',
      source: 'HybridWeightedRanking'
    },
    {
      id: 'rec-lec-02',
      widgetId: '30000000-0000-0000-0000-000000000008',
      widgetCode: 'W08',
      title: 'Cảnh báo sinh viên có nguy cơ',
      category: 'Academic',
      matchScore: 91,
      reason: 'Được đẩy lên vị trí thuận tiện để hỗ trợ can thiệp sớm cho sinh viên.',
      source: 'WeightedRanking'
    }
  ],
  STUDENT: [
    {
      id: 'rec-stu-01',
      widgetId: '30000000-0000-0000-0000-000000000011',
      widgetCode: 'W11',
      title: 'Bài tập sắp đến hạn',
      category: 'Schedule',
      matchScore: 98,
      reason: 'Có 2 bài tập cần nộp trong vòng 48 giờ tới.',
      source: 'HybridWeightedRanking'
    }
  ]
};
