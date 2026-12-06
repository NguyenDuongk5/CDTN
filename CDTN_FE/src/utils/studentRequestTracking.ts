import type { StudentRequestTrackingDto } from '@/api/types'

export function studentRequestTitle(request: StudentRequestTrackingDto): string {
  if (request.type === 'PROPOSAL') return request.proposedTitle?.trim() || request.topicTitle?.trim() || 'Đề xuất chưa có tên'
  return request.topicTitle?.trim() || 'Chủ đề không còn thông tin'
}

export function legacyProposalValue(value: string | null | undefined): string {
  return value?.trim() || 'Chưa cập nhật'
}
