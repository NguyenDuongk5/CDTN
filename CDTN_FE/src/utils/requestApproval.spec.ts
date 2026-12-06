import { describe, expect, it } from 'vitest'
import { buildApproveRequestPayload, canApproveRequest, canRejectRequest, canReviewRequest, proposalFieldName } from './requestApproval'
import type { TopicFormValues } from './topics'

const configured = (): TopicFormValues => ({
  code: '  sv-01 ', title: ' Đề xuất ', description: ' Mô tả ', objective: ' Mục tiêu ',
  requirements: '', expectedOutput: '', technologies: ' Vue ', field: '', difficulty: 'MEDIUM',
  supervisorLecturerId: 21, maxMember: 4,
  registrationStart: null, registrationEnd: new Date('2026-11-30T17:00:00+07:00'), registrationStatus: 'LOCKED',
})

describe('approve request payload', () => {
  it('sends a complete body.topic for proposal with UTC/null preserved', () => {
    const body = buildApproveRequestPayload('PROPOSAL', ' đồng ý ', configured())
    expect(body.reviewNote).toBe('đồng ý')
    expect(body.topic).toMatchObject({
      code: 'SV-01', objective: 'Mục tiêu', supervisorLecturerId: 21, maxMember: 4,
      registrationStart: null, registrationEnd: '2026-11-30T10:00:00.000Z', registrationStatus: 'LOCKED',
    })
  })

  it('keeps existing-topic registration flow topic-free', () => {
    expect(buildApproveRequestPayload('REGISTER', '', configured())).toEqual({ reviewNote: null, topic: null })
  })

  it('maps nested backend validation errors to proposal fields', () => {
    expect(proposalFieldName('topic.maxMember')).toBe('maxMember')
    expect(proposalFieldName('code')).toBe('code')
  })

  it('uses only backend review capability', () => {
    expect(canReviewRequest({ canReview: true })).toBe(true)
    expect(canReviewRequest({ canReview: false })).toBe(false)
    expect(canReviewRequest({} as { canReview: boolean })).toBe(false)
  })

  it('separates approve and reject capabilities for locked or closed classes', () => {
    expect(canApproveRequest({ canApprove: true })).toBe(true)
    expect(canApproveRequest({})).toBe(false)
    expect(canRejectRequest({ canReject: true })).toBe(true)
    expect(canRejectRequest({})).toBe(false)
  })
})
