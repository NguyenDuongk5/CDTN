import type { PeriodMemberRole, TopicPeriodDto, TopicPeriodStatus, UserInfo, UserRole } from '@/api/types'

export type TopicPeriodPhase = 'UPCOMING' | 'REGISTRATION_OPEN' | 'LOCKED' | 'CLOSED'

export const TOPIC_PERIOD_STATUS_LABELS: Record<TopicPeriodStatus, string> = {
  OPEN: 'Mở',
  LOCKED: 'Đã khóa',
  CLOSED: 'Đã đóng',
}

export const TOPIC_PERIOD_PHASE_LABELS: Record<TopicPeriodPhase, string> = {
  UPCOMING: 'Chưa bắt đầu',
  REGISTRATION_OPEN: 'Đang nhận đăng ký',
  LOCKED: 'Đã khóa',
  CLOSED: 'Đã đóng',
}

export const TOPIC_PERIOD_PHASE_TAG: Record<TopicPeriodPhase, 'info' | 'success' | 'warning'> = {
  UPCOMING: 'info',
  REGISTRATION_OPEN: 'success',
  LOCKED: 'warning',
  CLOSED: 'info',
}

export function topicPeriodPhase(period: Pick<TopicPeriodDto, 'status' | 'isRegistrationOpen' | 'startDate'>, now = new Date()): TopicPeriodPhase {
  if (period.status === 'CLOSED') return 'CLOSED'
  if (period.status === 'LOCKED') return 'LOCKED'
  if (period.isRegistrationOpen) return 'REGISTRATION_OPEN'
  return now.getTime() < new Date(period.startDate).getTime() ? 'UPCOMING' : 'CLOSED'
}

/** Date của date-picker biểu diễn giờ địa phương; ISO chuyển chính xác thời điểm đó sang UTC. */
export function localDateToUtcIso(value: Date): string {
  return value.toISOString()
}

export interface TopicPeriodFormValues {
  name: string
  description: string
  maxMember: number
  period: [Date, Date] | null
}

export function validateTopicPeriodForm(values: TopicPeriodFormValues, now = new Date()): Record<string, string> {
  const errors: Record<string, string> = {}
  const name = values.name.trim()
  if (!name) errors.name = 'Vui lòng nhập tên đợt đăng ký đề tài.'
  else if (name.length > 200) errors.name = 'Tên đợt tối đa 200 ký tự.'
  if (values.description.trim().length > 2000) errors.description = 'Mô tả tối đa 2000 ký tự.'
  if (!Number.isInteger(values.maxMember) || values.maxMember < 1)
    errors.maxMember = 'Số thành viên tối đa phải từ 1 trở lên.'
  if (!values.period) errors.period = 'Vui lòng chọn thời gian bắt đầu và kết thúc.'
  else {
    const [start, end] = values.period
    if (start.getTime() >= end.getTime()) errors.period = 'Thời điểm kết thúc phải sau thời điểm bắt đầu.'
    else if (end.getTime() <= now.getTime()) errors.period = 'Thời điểm kết thúc phải ở tương lai.'
  }
  return errors
}

export function membershipLabel(period: Pick<TopicPeriodDto, 'isOwner' | 'myMembershipStatus'>): string {
  if (period.isOwner) return 'Owner'
  if (period.myMembershipStatus === 'JOINED') return 'Đang tham gia'
  if (period.myMembershipStatus === 'LEFT') return 'Đã rời đợt'
  return 'Chưa tham gia'
}

export function canCreateTopicPeriod(role: UserRole | null | undefined): boolean {
  return role === 'LECTURER'
}

export interface JoinAvailability {
  visible: boolean
  allowed: boolean
  reason: string | null
}

export function joinAvailability(period: TopicPeriodDto, user: UserInfo | null): JoinAvailability {
  const participant = user?.role === 'LECTURER' || user?.role === 'STUDENT'
  if (!participant || period.isOwner || period.myMembershipStatus === 'JOINED')
    return { visible: false, allowed: false, reason: null }
  if (!period.isRegistrationOpen)
    return { visible: true, allowed: false, reason: 'Đợt hiện không nhận đăng ký hoặc chưa đến thời gian đăng ký.' }
  if (period.remainingCapacity <= 0)
    return { visible: true, allowed: false, reason: 'Đợt đã đủ số lượng thành viên.' }
  if (!period.isPublic && (user.facultyId === null || user.facultyId !== period.facultyId))
    return { visible: true, allowed: false, reason: 'Bạn cần thuộc đúng khoa của đợt để tham gia.' }
  return { visible: true, allowed: true, reason: null }
}

export function canLeaveTopicPeriod(period: TopicPeriodDto, user: UserInfo | null): boolean {
  return (user?.role === 'LECTURER' || user?.role === 'STUDENT')
    && !period.isOwner
    && period.myMembershipStatus === 'JOINED'
}

export function canViewPeriodMembers(period: TopicPeriodDto, role: UserRole | null | undefined): boolean {
  return role === 'ADMIN' || period.myMembershipStatus === 'JOINED'
}

export function canFilterLeftMembers(period: TopicPeriodDto, role: UserRole | null | undefined): boolean {
  return role === 'ADMIN' || period.isOwner
}

export const PERIOD_MEMBER_ROLE_LABELS: Record<PeriodMemberRole, string> = {
  OWNER: 'Owner',
  LECTURER: 'Giảng viên',
  STUDENT: 'Sinh viên',
}

export interface OwnerPeriodActions {
  visible: boolean
  canEdit: boolean
  canLock: boolean
  canOpen: boolean
  canClose: boolean
  canChangeAllowProposal: boolean
  canDelete: boolean
}

export function ownerPeriodActions(
  period: TopicPeriodDto,
  role: UserRole | null | undefined,
): OwnerPeriodActions {
  const visible = role === 'LECTURER' && period.isOwner
  const active = visible && period.status !== 'CLOSED'
  return {
    visible,
    canEdit: active,
    canLock: active && period.status === 'OPEN',
    canOpen: active && period.status === 'LOCKED',
    canClose: active && (period.status === 'OPEN' || period.status === 'LOCKED'),
    canChangeAllowProposal: active,
    // Endpoint xóa kiểm tra lịch sử thành viên riêng và không cấm theo trạng thái.
    canDelete: visible,
  }
}

export interface TopicPeriodUpdateValues {
  name: string
  description: string
  maxMember: number
  startDate: Date | null
  endDate: Date | null
}

export function validateTopicPeriodUpdate(
  values: TopicPeriodUpdateValues,
  joinedMemberCount: number,
  originalStartDate: string,
  now = new Date(),
): Record<string, string> {
  const errors: Record<string, string> = {}
  const name = values.name.trim()
  if (!name) errors.name = 'Vui lòng nhập tên đợt đăng ký đề tài.'
  else if (name.length > 200) errors.name = 'Tên đợt tối đa 200 ký tự.'
  if (values.description.trim().length > 2000) errors.description = 'Mô tả tối đa 2000 ký tự.'
  if (!Number.isInteger(values.maxMember) || values.maxMember < joinedMemberCount)
    errors.maxMember = `Sức chứa không được thấp hơn ${joinedMemberCount} thành viên đang tham gia.`
  if (!values.startDate) errors.startDate = 'Vui lòng chọn thời điểm bắt đầu.'
  if (!values.endDate) errors.endDate = 'Vui lòng chọn thời điểm kết thúc.'
  if (values.startDate && values.endDate) {
    if (values.startDate.getTime() >= values.endDate.getTime())
      errors.endDate = 'Thời điểm kết thúc phải sau thời điểm bắt đầu.'
    else if (values.endDate.getTime() <= now.getTime())
      errors.endDate = 'Thời điểm kết thúc phải ở tương lai.'
  }
  const originalStart = new Date(originalStartDate)
  if (now.getTime() >= originalStart.getTime() && values.startDate
    && values.startDate.getTime() !== originalStart.getTime())
    errors.startDate = 'Không thể đổi thời điểm bắt đầu sau khi đợt đã bắt đầu.'
  return errors
}

export function isCurrentPeriodResponse(targetId: number, currentId: number): boolean {
  return targetId === currentId
}

export async function confirmBeforeMutation(
  confirm: () => Promise<unknown>,
  mutate: () => Promise<unknown>,
): Promise<boolean> {
  try { await confirm() } catch { return false }
  await mutate()
  return true
}
