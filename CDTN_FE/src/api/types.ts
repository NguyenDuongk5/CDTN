// Kiểu dữ liệu khớp với DTO của Backend (CDTN.BLL/Auth/AuthModels.cs, CDTN.BLL/Common/ApiResponse.cs).
// Backend trả JSON camelCase; enum dạng chuỗi UPPER_SNAKE_CASE; thời gian ISO 8601 UTC (hậu tố "Z").

export type UserRole = 'ADMIN' | 'LECTURER' | 'STUDENT'

/** ApiResponse<T> */
export interface ApiResponse<T> {
  success: boolean
  data: T | null
  message: string | null
}

/** ApiResponse (không có data), vd: logout */
export interface ApiMessageResponse {
  success: boolean
  message: string | null
}

/** ErrorResponse: mọi lỗi từ Backend (middleware, JWT challenge, validation, rate limit) */
export interface ErrorResponse {
  success: false
  code: string
  message: string
  errors?: Record<string, string[]> | null
  traceId?: string | null
}

/** UserInfoDto */
export interface UserInfo {
  id: number
  username: string
  fullName: string
  email: string | null
  phone: string | null
  role: UserRole
  mustChangePassword: boolean
  facultyId: number | null
  facultyCode: string | null
  facultyName: string | null
}

/** AuthResponse: refresh token KHÔNG có ở đây, Backend đặt trong cookie HttpOnly. */
export interface AuthResponse {
  accessToken: string
  accessTokenExpiresAt: string
  user: UserInfo
}

/** LoginRequest */
export interface LoginPayload {
  username: string
  password: string
}

/** ChangePasswordRequest */
export interface ChangePasswordPayload {
  currentPassword: string
  newPassword: string
}

export interface UpdateProfilePayload {
  fullName: string
  phone: string | null
}

/** Mã lỗi: phần đầu khớp CDTN.BLL/Common/AppException.cs (ErrorCodes); phần cuối chỉ có ở frontend. */
export const ErrorCodes = {
  VALIDATION_FAILED: 'VALIDATION_FAILED',
  INVALID_CREDENTIALS: 'INVALID_CREDENTIALS',
  ACCOUNT_LOCKED: 'ACCOUNT_LOCKED',
  INVALID_REFRESH_TOKEN: 'INVALID_REFRESH_TOKEN',
  PASSWORD_CHANGE_REQUIRED: 'PASSWORD_CHANGE_REQUIRED',
  INVALID_CURRENT_PASSWORD: 'INVALID_CURRENT_PASSWORD',
  WEAK_PASSWORD: 'WEAK_PASSWORD',
  CSRF_CHECK_FAILED: 'CSRF_CHECK_FAILED',
  UNAUTHENTICATED: 'UNAUTHENTICATED',
  FORBIDDEN: 'FORBIDDEN',
  NOT_FOUND: 'NOT_FOUND',
  DUPLICATE: 'DUPLICATE',
  INVALID_REFERENCE: 'INVALID_REFERENCE',
  IN_USE: 'IN_USE',
  CONSTRAINT_VIOLATED: 'CONSTRAINT_VIOLATED',
  CONCURRENCY_CONFLICT: 'CONCURRENCY_CONFLICT',
  INVALID_STATE: 'INVALID_STATE',
  RESERVATION_EXPIRED: 'RESERVATION_EXPIRED',
  LEADER_TRANSFER_REQUIRED: 'LEADER_TRANSFER_REQUIRED',
  INVALID_MEMBER: 'INVALID_MEMBER',
  ALREADY_IN_GROUP: 'ALREADY_IN_GROUP',
  GROUP_FULL: 'GROUP_FULL',
  TOO_MANY_REQUESTS: 'TOO_MANY_REQUESTS',
  INTERNAL_ERROR: 'INTERNAL_ERROR',

  // Chỉ dùng ở frontend: không nhận được phản hồi hợp lệ từ Backend.
  NETWORK_ERROR: 'NETWORK_ERROR',
  TIMEOUT: 'TIMEOUT',
  SERVER_UNAVAILABLE: 'SERVER_UNAVAILABLE',
  CANCELED: 'CANCELED',
  INVALID_RESPONSE: 'INVALID_RESPONSE',
  UNKNOWN: 'UNKNOWN',
} as const

// ---------- Admin: khớp CDTN.BLL/Admin/*Models.cs ----------

export interface PagedResult<T> {
  items: T[]
  total: number
  page: number
  pageSize: number
}

// ---------- Notifications: CDTN.BLL/Notifications/NotificationModels.cs ----------

export interface NotificationDto {
  id: number
  type: string
  title: string
  content: string
  link: string | null
  isRead: boolean
  readAt: string | null
  createdAt: string
}

export interface NotificationListQuery {
  page: number
  pageSize: number
  isRead?: boolean
}

export interface NotificationUnreadCountDto {
  count: number
}

// ---------- Đợt đăng ký đề tài: khớp CDTN.BLL/TopicPeriods/TopicPeriodModels.cs ----------

export type TopicPeriodStatus = 'OPEN' | 'LOCKED' | 'CLOSED'
export type PeriodMemberStatus = 'JOINED' | 'LEFT'
export type PeriodMemberRole = 'OWNER' | 'LECTURER' | 'STUDENT'

export interface TopicPeriodDto {
  id: number
  name: string
  description: string | null
  ownerId: number
  ownerName: string
  isPublic: boolean
  facultyId: number | null
  facultyCode: string | null
  facultyName: string | null
  maxMember: number
  joinedMemberCount: number
  remainingCapacity: number
  status: TopicPeriodStatus
  isRegistrationOpen: boolean
  allowProposal: boolean
  startDate: string
  endDate: string
  myMembershipStatus: PeriodMemberStatus | null
  isOwner: boolean
  createdAt: string
  updatedAt: string
}

export interface TopicPeriodListQuery {
  page?: number
  pageSize?: number
}

export interface CreateTopicPeriodPayload {
  name: string
  description: string | null
  isPublic: boolean
  maxMember: number
  allowProposal: boolean
  startDate: string
  endDate: string
}

export interface UpdateTopicPeriodPayload {
  name: string
  description: string | null
  maxMember: number
  startDate: string
  endDate: string
}

export interface SetAllowProposalPayload {
  allowProposal: boolean
}

export interface TopicPeriodMutationResult {
  period: TopicPeriodDto
  changed: boolean
}

export interface PeriodMemberDto {
  userId: number
  fullName: string
  memberRole: PeriodMemberRole
  facultyId: number | null
  facultyCode: string | null
  facultyName: string | null
  status: PeriodMemberStatus
  joinDate: string
  leaveDate: string | null
}

export interface PeriodMembershipResult {
  member: PeriodMemberDto
  changed: boolean
}

export interface PeriodMemberListQuery {
  page?: number
  pageSize?: number
  status?: PeriodMemberStatus
}

export interface AccountBase {
  id: number
  username: string
  fullName: string
  email: string | null
  phone: string | null
  isActive: boolean
  mustChangePassword: boolean
  facultyId: number | null
  facultyCode: string | null
  facultyName: string | null
  createdAt: string
}

export interface FacultyDto {
  id: number
  code: string
  name: string
  createdAt: string
  updatedAt: string
}

export interface FacultyPayload {
  code: string
  name: string
}

export interface LecturerDto extends AccountBase {
  lecturerCode: string
  department: string | null
  academicTitle: string | null
}

export interface StudentDto extends AccountBase {
  studentCode: string
  administrativeClass: string | null
  major: string | null
  cohort: string | null
}

/** Mật khẩu tạm chỉ được Backend trả về MỘT lần. */
export interface CreatedAccountResult<T> {
  account: T
  temporaryPassword: string
}

export interface ResetPasswordResult {
  temporaryPassword: string
}

export interface AccountListQuery {
  page?: number
  pageSize?: number
  keyword?: string
  isActive?: boolean
  excludeClassId?: number
}

export interface LecturerPayload {
  username?: string
  fullName: string
  email: string | null
  phone: string | null
  facultyId: number
  lecturerCode: string
  department: string | null
  academicTitle: string | null
}

export interface StudentPayload {
  username?: string
  fullName: string
  email: string | null
  phone: string | null
  facultyId: number
  studentCode: string
  administrativeClass: string | null
  major: string | null
  cohort: string | null
}

export type ClassStatus = 'DRAFT' | 'OPEN' | 'CLOSED' | 'LOCKED'
export type ApprovalPolicy = 'GROUP_LEADER' | 'ANY_GROUP_MEMBER' | 'MAIN_LECTURER_ONLY'

export interface ClassDto {
  id: number
  code: string
  name: string
  semester: string
  academicYear: string
  description: string | null
  facultyId: number | null
  facultyCode: string | null
  facultyName: string | null
  status: ClassStatus
  mainLecturerId: number | null
  mainLecturerName: string | null
  registrationStart: string | null
  registrationEnd: string | null
  reservationDurationHours: number | null
  minGroupSize: number
  maxGroupSize: number
  allowProposal: boolean
  approvalPolicy: ApprovalPolicy
  studentCount: number
  closedAt: string | null
  createdAt: string
}

export interface ChangeClassStatusResult { class: ClassDto; changed: boolean }

export interface ClassPayload {
  code: string
  name: string
  semester: string
  academicYear: string
  description: string | null
  facultyId: number
  registrationStart: string | null
  registrationEnd: string | null
  reservationDurationHours: number | null
  minGroupSize: number
  maxGroupSize: number
  allowProposal: boolean
  approvalPolicy: ApprovalPolicy
  mainLecturerId?: number | null
}

export interface ClassListQuery {
  page?: number
  pageSize?: number
  keyword?: string
  status?: ClassStatus
}

export interface ClassStudentDto {
    studentId: number
    username: string
    fullName: string
    studentCode: string
    administrativeClass: string | null
    major: string | null
    cohort: string | null
    isActive: boolean
    addedAt: string
    inGroup: boolean
    groupId: number | null
    groupName: string | null
    groupStatus: string | null
    leaderStudentId: number | null
    leaderName: string | null
    isLeader: boolean
}

export interface AddStudentsResult {
  added: number
  restored: number
  alreadyInClass: number
}

export interface CloseClassResult {
  class: ClassDto
  cancelledRequests: number
  cancelledInvitations: number
}

// ---------- Giảng viên: khớp CDTN.BLL/Lecturer/*Models.cs (namespace CDTN.BLL.Teaching) ----------

export type LecturerGroupRole = 'LEADER' | 'SUPPORT'
export type TopicDifficulty = 'EASY' | 'MEDIUM' | 'HARD'
export type TopicSource = 'LECTURER' | 'PROPOSAL'
export type TopicStatus = 'DRAFT' | 'PUBLISHED' | 'HIDDEN'
export type TopicRegistrationStatus = 'OPEN' | 'LOCKED'
export type RequestType = 'REGISTER' | 'PROPOSAL'
export type RequestStatus = 'PENDING' | 'APPROVED' | 'REJECTED' | 'CANCELLED'
export type RequestClosedReason =
  | 'REVIEWED' | 'STUDENT_CANCELLED' | 'TOPIC_TAKEN' | 'TOPIC_HIDDEN' | 'CLASS_CLOSED' | 'GROUP_DISBANDED'
export type ProgressStatus = 'NOT_STARTED' | 'IN_PROGRESS' | 'COMPLETED' | 'SUSPENDED'
export type StudentGroupStatus = 'ACTIVE' | 'DISBANDED'

export interface MyGroup {
  groupId: number
  name: string
  role: LecturerGroupRole
}

export interface LecturerClassDto {
  id: number
  code: string
  name: string
  semester: string
  academicYear: string
  description: string | null
  facultyId: number | null
  facultyCode: string | null
  facultyName: string | null
  status: ClassStatus
  mainLecturerName: string | null
  isMainLecturer: boolean
  canManageGroups: boolean
  registrationStart: string | null
  registrationEnd: string | null
  reservationDurationHours: number | null
  minGroupSize: number
  maxGroupSize: number
  allowProposal: boolean
  approvalPolicy: ApprovalPolicy
  studentCount: number
  groupCount: number
  topicCount: number
  myGroups: MyGroup[]
}

export interface StudentClassDto {
  id: number
  code: string
  name: string
  semester: string
  academicYear: string
  description: string | null
  facultyId: number | null
  facultyCode: string | null
  facultyName: string | null
  status: ClassStatus
  mainLecturerId: number | null
  mainLecturerName: string | null
  registrationStart: string | null
  registrationEnd: string | null
  reservationDurationHours: number | null
  minGroupSize: number
  maxGroupSize: number
  allowProposal: boolean
  approvalPolicy: ApprovalPolicy
  addedAt: string
}

export interface StudentClassListQuery extends ClassListQuery {}

export interface StudentLecturerGroupDto {
  id: number
  classId: number
  name: string
  description: string | null
  publishedTopicCount: number
  lecturers: StudentLecturerGroupMemberDto[]
}

export interface StudentLecturerGroupMemberDto {
  lecturerId: number
  fullName: string
  role: LecturerGroupRole
}

export interface StudentLecturerGroupListQuery {
  page?: number
  pageSize?: number
  keyword?: string
}

export interface StudentTopicDto {
  id: number
  classId: number
  lecturerGroupId: number
  lecturerGroupName: string
  code: string | null
  title: string
  description: string
  objective: string | null
  requirements: string | null
  expectedOutput: string | null
  technologies: string | null
  field: string | null
  difficulty: TopicDifficulty
  source: TopicSource
  status: TopicStatus
  supervisorLecturerId: number | null
  supervisorLecturerName: string | null
  maxMember: number | null
  registrationStart: string | null
  registrationEnd: string | null
  registrationStatus: TopicRegistrationStatus | null
  requiresCompletion: boolean
  currentAssignment: StudentTopicAssignmentDto | null
}

export interface StudentTopicAssignmentMemberDto {
  studentId: number
  fullName: string
  studentCode: string
  isLeader: boolean
}

export interface StudentTopicAssignmentDto {
  assignmentId: number
  studentGroupId: number
  studentGroupName: string
  leaderStudentId: number
  leaderName: string
  leaderStudentCode: string
  progressStatus: ProgressStatus
  assignedAt: string
  members: StudentTopicAssignmentMemberDto[]
}

export interface StudentTopicListQuery {
  page?: number
  pageSize?: number
  keyword?: string
  difficulty?: TopicDifficulty
}

export interface SubmitTopicRegistrationPayload {
  studentNote: string | null
}

export interface SubmitTopicProposalPayload {
  title: string
  description: string
  objective: string
  technologies: string | null
  field: string | null
  difficulty: TopicDifficulty | null
  studentNote: string | null
}

// ---------- AI gợi ý chủ đề: khớp CDTN.BLL/AI/TopicSuggestionModels.cs ----------
export interface TopicSuggestionRequest {
  field: string | null
  technologies: string | null
  difficulty: TopicDifficulty | null
  initialIdea: string | null
  problemStatement: string | null
  additionalRequirements: string | null
}

export interface TopicSuggestion {
  title: string
  description: string
  objective: string
  expectedFunctions: string[]
  technologies: string[]
  scope: string
  difficulty: TopicDifficulty
}

export interface TopicSuggestionResponse {
  suggestions: TopicSuggestion[]
  generatedAt: string
  correlationId: string
}

export interface StudentTopicRequestDto {
  id: number
  classId: number
  lecturerGroupId: number
  type: RequestType
  status: RequestStatus
  topicId: number | null
  studentGroupId: number | null
  submittedById: number
  proposedTitle: string | null
  proposedDescription: string | null
  proposedObjective: string | null
  createdAt: string
}

export interface StudentRequestListQuery {
  page?: number
  pageSize?: number
}

export interface StudentRequestTrackingDto {
  id: number
  classId: number
  lecturerGroupId: number
  lecturerGroupName: string
  type: RequestType
  status: RequestStatus
  createdAt: string
  closedAt: string | null
  closedReason: RequestClosedReason | null
  reviewNote: string | null
  studentNote: string | null
  topicId: number | null
  topicCode: string | null
  topicTitle: string | null
  proposedTitle: string | null
  proposedDescription: string | null
  proposedObjective: string | null
  proposedTechnologies: string | null
  proposedField: string | null
  proposedDifficulty: TopicDifficulty | null
  studentGroupId: number | null
  studentGroupName: string | null
  activeMemberCount: number | null
  assignmentId: number | null
  progressStatus: ProgressStatus | null
  assignedAt: string | null
  isAssignmentActive: boolean
  isAwaitingMembers: boolean
  assignmentReleasedAt: string | null
  assignmentReleaseReason: string | null
  reservationExpiresAt: string | null
  isReservationExpired: boolean
  assignmentReleaseType: 'MANUAL' | 'EXPIRED' | null
}

export type InvitationStatus = 'PENDING' | 'ACCEPTED' | 'DECLINED' | 'CANCELLED'
export interface StudentCurrentGroupMemberDto { studentId: number; studentCode: string; fullName: string; isLeader: boolean; joinedAt: string }
export interface StudentCurrentGroupDto {
  id: number; classId: number; name: string; status: 'ACTIVE' | 'DISBANDED'
  leaderStudentId: number; leaderStudentCode: string; leaderName: string; isLeader: boolean
  createdAt: string; members: StudentCurrentGroupMemberDto[]
  assignmentId: number | null; topicId: number | null; topicCode: string | null; topicTitle: string | null
  progressStatus: ProgressStatus | null; activeMemberCount: number; minGroupSize: number
  effectiveMaxMember: number | null; isAwaitingMembers: boolean
  reservationExpiresAt: string | null; isReservationExpired: boolean; canStart: boolean; canInvite?: boolean
  canLeave: boolean; canTransferLeader: boolean
}
export interface StudentProgressUpdateDto {
  id: number
  status: ProgressStatus
  content: string
  createdByName: string
  createdAt: string
}
export interface StartAssignmentResult {
  groupId: number; assignmentId: number; progressStatus: ProgressStatus
  startedAt: string; startedById: number; activeMemberCount: number; isAwaitingMembers: boolean
}
export interface LeaveStudentGroupResult {
  groupId: number; studentId: number; leftAt: string
  activeMemberCount: number; isAwaitingMembers: boolean; canStart: boolean
}
export interface TransferStudentGroupLeaderPayload { newLeaderStudentId: number }
export interface TransferStudentGroupLeaderResult {
  groupId: number; previousLeaderStudentId: number; leaderStudentId: number
  changed: boolean; changedAt: string | null
}
export interface InvitationCandidateDto { studentId: number; studentCode: string; fullName: string }
export interface StudentInvitationDto {
  id: number; classId: number; className: string; groupId: number; groupName: string
  invitedStudentId: number; invitedStudentCode: string; invitedStudentName: string
  invitedById: number; invitedByName: string; status: InvitationStatus
  topicId: number; topicCode: string | null; topicTitle: string
  createdAt: string; respondedAt: string | null
  canAccept?: boolean; canDecline?: boolean; canCancel?: boolean
}
export interface InvitationCandidateQuery { page?: number; pageSize?: number; keyword?: string }
export interface StudentInvitationListQuery { page?: number; pageSize?: number; status?: InvitationStatus }

export type ReportReviewResult = 'PASS' | 'NOT_PASS'
export interface ReportReviewDto {
  id: number
  reportVersionId: number
  reviewerId: number
  reviewerName: string
  result: ReportReviewResult
  comment: string
  reviewedAt: string
}
export interface ReportVersionDto {
  id: number
  version: number
  uploaderId: number
  uploadedAt: string
  originalFileName: string
  fileSize: number
  contentType: string
  sha256: string
  reviews: ReportReviewDto[]
}
export interface ReportDto {
  id: number
  classId: number
  studentGroupId: number
  latestVersion: ReportVersionDto | null
  versions: ReportVersionDto[]
}
export interface ReportReviewPayload {
  result: ReportReviewResult
  comment: string
}

export interface GroupMemberDto {
  lecturerId: number
  fullName: string
  lecturerCode: string
  department: string | null
  role: LecturerGroupRole
}

export interface LecturerGroupDto {
  id: number
  classId: number
  name: string
  description: string | null
  isActive: boolean
  topicCount: number
  members: GroupMemberDto[]
  myRole: LecturerGroupRole | null
  canEditTopics: boolean
}

export interface LecturerLookupDto {
  id: number
  fullName: string
  lecturerCode: string
  department: string | null
}

export interface UpdateGroupPayload {
  name: string
  description: string | null
}

export interface CreateGroupPayload extends UpdateGroupPayload {
  /** ID User của hồ sơ Lecturer mà backend dùng làm LecturerId. */
  leaderLecturerId: number
}

export interface TopicDto {
  id: number
  classId: number
  lecturerGroupId: number
  lecturerGroupName: string
  code: string | null
  title: string
  description: string
  objective: string | null
  requirements: string | null
  expectedOutput: string | null
  technologies: string | null
  field: string | null
  difficulty: TopicDifficulty
  source: TopicSource
  status: TopicStatus
  supervisorLecturerId: number | null
  supervisorLecturerName: string | null
  maxMember: number | null
  registrationStart: string | null
  registrationEnd: string | null
  registrationStatus: TopicRegistrationStatus | null
  createdByName: string
  createdAt: string
  updatedAt: string
  pendingRequestCount: number
  activeStudentGroupId: number | null
  activeStudentGroupName: string | null
  canEdit: boolean
  requiresCompletion: boolean
}

export interface TopicPayload {
  code: string
  title: string
  description: string
  objective: string
  requirements: string | null
  expectedOutput: string | null
  technologies: string | null
  field: string | null
  difficulty: TopicDifficulty
  supervisorLecturerId: number
  maxMember: number
  registrationStart: string | null
  registrationEnd: string | null
  registrationStatus: TopicRegistrationStatus
}

export interface HideTopicResult {
  topic: TopicDto
  rejectedRequests: number
}

export interface TopicListQuery {
  page?: number
  pageSize?: number
  keyword?: string
  groupId?: number
  status?: TopicStatus
  difficulty?: TopicDifficulty
}

export interface StudentMemberDto {
  studentId: number
  fullName: string
  studentCode: string
  isLeader: boolean
}

export interface RequestDto {
  id: number
  classId: number
  type: RequestType
  status: RequestStatus
  closedReason: RequestClosedReason | null
  studentGroupId: number
  studentGroupName: string
  lecturerGroupId: number
  lecturerGroupName: string
  topicId: number | null
  topicTitle: string | null
  proposedTitle: string | null
  proposedDescription: string | null
  proposedTechnologies: string | null
  proposedField: string | null
  proposedDifficulty: TopicDifficulty | null
  studentNote: string | null
  submittedByName: string
  reviewedByName: string | null
  reviewNote: string | null
  createdAt: string
  closedAt: string | null
  members: StudentMemberDto[]
  canReview: boolean
  canApprove?: boolean
  canReject?: boolean
}

export interface RequestListQuery {
  page?: number
  pageSize?: number
  keyword?: string
  groupId?: number
  type?: RequestType
  status?: RequestStatus
}

export interface ApproveResult {
  request: RequestDto
  topicId: number
  autoRejectedRequests: number
}

export interface CurrentTopicDto {
  assignmentId: number
  topicId: number
  topicTitle: string
  lecturerGroupId: number
  lecturerGroupName: string
  progressStatus: ProgressStatus
  assignedAt: string
  reservationExpiresAt: string | null
  isReservationExpired: boolean
}

export interface StudentGroupDto {
  id: number
  classId: number
  name: string
  status: StudentGroupStatus
  pendingRequestCount: number
  createdAt: string
  members: StudentMemberDto[]
  topic: CurrentTopicDto | null
  canUpdateProgress: boolean
  canAddProgressUpdate: boolean
  allowedProgressTransitions: ProgressStatus[]
  canUnassign: boolean
}

export interface AssignmentHistoryDto {
  assignmentId: number
  topicId: number
  topicTitle: string
  progressStatus: ProgressStatus
  assignedAt: string
  reservationExpiresAt: string | null
  isReservationExpired: boolean
  unassignedAt: string | null
  unassignedByName: string | null
  unassignReason: string | null
  releaseType: 'MANUAL' | 'EXPIRED' | null
}

export interface ProgressUpdateDto {
  id: number
  status: ProgressStatus
  content: string
  createdByName: string
  createdAt: string
}

export interface AddProgressPayload {
  newStatus: ProgressStatus | null
  expectedCurrentStatus?: ProgressStatus | null
  content: string
}

export interface StudentGroupDetailDto {
  group: StudentGroupDto
  history: AssignmentHistoryDto[]
  progress: ProgressUpdateDto[]
}

export interface ExtendReservationResult {
  assignmentId: number
  previousExpiresAt: string
  reservationExpiresAt: string
  reason: string
}

export interface StudentGroupListQuery {
  page?: number
  pageSize?: number
  keyword?: string
  hasTopic?: boolean
  progress?: ProgressStatus
}

export interface DashboardClassOption {
  id: number
  code: string
  name: string
  status: ClassStatus
}

export interface ClassStatusStatistics {
  total: number
  draft: number
  open: number
  locked: number
  closed: number
}

export interface AssignmentProgressStatistics {
  total: number
  notStarted: number
  inProgress: number
  suspended: number
  completed: number
}

export interface DashboardStatistics {
  appliedClassId: number | null
  classes: DashboardClassOption[]
  classCounts: ClassStatusStatistics
  topicCount: number
  pendingRequestCount: number
  activeStudentGroupCount: number
  assignmentCounts: AssignmentProgressStatistics
}
