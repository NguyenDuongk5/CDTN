import type { RequestDto, RequestType, TopicPayload } from '@/api/types'
import { toTopicPayload, type TopicFormValues } from './topics'

export interface ApproveRequestPayload {
  reviewNote: string | null
  topic: TopicPayload | null
}

export function buildApproveRequestPayload(type: RequestType, reviewNote: string, form: TopicFormValues): ApproveRequestPayload {
  return {
    reviewNote: reviewNote.trim() || null,
    topic: type === 'PROPOSAL' ? toTopicPayload(form) : null,
  }
}

/** Backend có thể trả cả `maxMember` và `topic.maxMember` tùy tầng validation. */
export function proposalFieldName(field: string): string {
  return field.startsWith('topic.') ? field.slice('topic.'.length) : field
}

/** Không suy quyền từ vai trò nhóm; chỉ tin capability ApprovalPolicy do backend trả về. */
export function canReviewRequest(request: Pick<RequestDto, 'canReview'>): boolean {
  return request.canReview === true
}

export function canApproveRequest(request: Pick<RequestDto, 'canApprove'>): boolean {
  return request.canApprove === true
}

export function canRejectRequest(request: Pick<RequestDto, 'canReject'>): boolean {
  return request.canReject === true
}
