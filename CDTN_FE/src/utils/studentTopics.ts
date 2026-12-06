import type { TopicRegistrationStatus } from '@/api/types'
import { formatDateTime } from './labels'

export function studentTopicRegistrationLabel(status: TopicRegistrationStatus | null): string {
  if (status === 'LOCKED') return 'Đăng ký đã khóa'
  if (status === 'OPEN') return 'Cấu hình đăng ký: Mở'
  return 'Chưa cập nhật'
}

export function studentTopicTimeLabel(value: string | null): string {
  return value ? formatDateTime(value) : 'Theo lịch lớp'
}

export function legacyTopicValue(value: string | null): string {
  return value?.trim() || 'Chưa cập nhật'
}
