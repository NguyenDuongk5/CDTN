import { describe, expect, it } from 'vitest'
import { canEditTopicsInGroup, parseOptionalDate, toTopicPayload, validateTopicDates, type TopicFormValues } from './topics'
import type { LecturerGroupDto } from '@/api/types'

const form = (): TopicFormValues => ({
  code: '  cdtn-01 ', title: ' Chủ đề ', description: ' Mô tả ', objective: ' Mục tiêu ',
  requirements: '', expectedOutput: '', technologies: '', field: '', difficulty: 'MEDIUM',
  supervisorLecturerId: 12, maxMember: 4,
  registrationStart: new Date('2026-11-06T01:00:00+07:00'), registrationEnd: null,
  registrationStatus: 'OPEN',
})

describe('topic form contract', () => {
  it('normalizes code, preserves nullable dates, and sends UTC', () => {
    const payload = toTopicPayload(form())
    expect(payload.code).toBe('CDTN-01')
    expect(payload.registrationStart).toBe('2026-11-05T18:00:00.000Z')
    expect(payload.registrationEnd).toBeNull()
  })

  it('keeps legacy null dates empty and accepts one configured endpoint', () => {
    expect(parseOptionalDate(null)).toBeNull()
    expect(validateTopicDates(new Date('2026-11-06'), null)).toBeNull()
    expect(validateTopicDates(null, new Date('2026-11-06'))).toBeNull()
  })

  it('rejects a non-increasing configured interval', () => {
    expect(validateTopicDates(new Date('2026-11-07'), new Date('2026-11-06'))).toContain('kết thúc')
  })

  it('uses backend topic capability and defaults missing capability to denied', () => {
    const group = { isActive: true, canEditTopics: true } as LecturerGroupDto
    expect(canEditTopicsInGroup(group)).toBe(true)
    expect(canEditTopicsInGroup({ ...group, canEditTopics: false })).toBe(false)
    expect(canEditTopicsInGroup({ ...group, isActive: false })).toBe(false)
    expect(canEditTopicsInGroup({ isActive: true } as LecturerGroupDto)).toBe(false)
  })
})
