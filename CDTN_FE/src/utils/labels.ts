import type {
  ApprovalPolicy,
  ClassStatus,
  LecturerGroupRole,
  ProgressStatus,
  RequestClosedReason,
  RequestStatus,
  RequestType,
  TopicDifficulty,
  TopicRegistrationStatus,
  TopicStatus,
} from '@/api/types'

export const CLASS_STATUS_LABELS: Record<ClassStatus, string> = {
  DRAFT: 'Nháp',
  OPEN: 'Đang mở',
  LOCKED: 'Đã khóa',
  CLOSED: 'Đã đóng',
}

export const CLASS_STATUS_TAG: Record<ClassStatus, 'info' | 'success' | 'warning'> = {
  DRAFT: 'info',
  OPEN: 'success',
  LOCKED: 'warning',
  CLOSED: 'warning',
}

export const APPROVAL_POLICY_LABELS: Record<ApprovalPolicy, string> = {
  GROUP_LEADER: 'Trưởng nhóm giảng viên hoặc giảng viên phụ trách chính',
  ANY_GROUP_MEMBER: 'Mọi giảng viên trong nhóm',
  MAIN_LECTURER_ONLY: 'Chỉ giảng viên phụ trách chính',
}

const dateTime = new Intl.DateTimeFormat('vi-VN', { dateStyle: 'short', timeStyle: 'short' })

/** Hiển thị thời điểm UTC từ Backend theo múi giờ của trình duyệt. */
export function formatDateTime(iso: string | null | undefined): string {
  if (!iso) return '—'
  const d = new Date(iso)
  return Number.isNaN(d.getTime()) ? '—' : dateTime.format(d)
}

// ---------- Giảng viên ----------
type Tag = 'info' | 'success' | 'warning' | 'danger' | 'primary'

export const GROUP_ROLE_LABELS: Record<LecturerGroupRole, string> = { LEADER: 'Trưởng nhóm', SUPPORT: 'Giảng viên hỗ trợ' }
export const DIFFICULTY_LABELS: Record<TopicDifficulty, string> = { EASY: 'Dễ', MEDIUM: 'Trung bình', HARD: 'Khó' }
export const TOPIC_STATUS_LABELS: Record<TopicStatus, string> = { DRAFT: 'Nháp', PUBLISHED: 'Đã công bố', HIDDEN: 'Đã ẩn' }
export const TOPIC_STATUS_TAG: Record<TopicStatus, Tag> = { DRAFT: 'info', PUBLISHED: 'success', HIDDEN: 'warning' }
export const TOPIC_REGISTRATION_STATUS_LABELS: Record<TopicRegistrationStatus, string> = { OPEN: 'Mở đăng ký', LOCKED: 'Khóa đăng ký' }
export const TOPIC_REGISTRATION_STATUS_TAG: Record<TopicRegistrationStatus, Tag> = { OPEN: 'success', LOCKED: 'warning' }
export const REQUEST_TYPE_LABELS: Record<RequestType, string> = { REGISTER: 'Đăng ký chủ đề', PROPOSAL: 'Đề xuất chủ đề mới' }
export const REQUEST_STATUS_LABELS: Record<RequestStatus, string> = {
  PENDING: 'Chờ duyệt', APPROVED: 'Đã duyệt', REJECTED: 'Từ chối', CANCELLED: 'Đã hủy',
}
export const REQUEST_STATUS_TAG: Record<RequestStatus, Tag> = {
  PENDING: 'warning', APPROVED: 'success', REJECTED: 'danger', CANCELLED: 'info',
}
export const CLOSED_REASON_LABELS: Record<RequestClosedReason, string> = {
  REVIEWED: 'Giảng viên xét duyệt',
  STUDENT_CANCELLED: 'Sinh viên tự hủy',
  TOPIC_TAKEN: 'Chủ đề đã giao cho nhóm khác',
  TOPIC_HIDDEN: 'Chủ đề bị ẩn',
  CLASS_CLOSED: 'Lớp đã đóng',
  GROUP_DISBANDED: 'Nhóm sinh viên đã giải tán',
}
export const PROGRESS_LABELS: Record<ProgressStatus, string> = {
  NOT_STARTED: 'Chưa bắt đầu', IN_PROGRESS: 'Đang thực hiện', COMPLETED: 'Hoàn thành', SUSPENDED: 'Tạm dừng',
}
export const PROGRESS_TAG: Record<ProgressStatus, Tag> = {
  NOT_STARTED: 'info', IN_PROGRESS: 'primary', COMPLETED: 'success', SUSPENDED: 'warning',
}
