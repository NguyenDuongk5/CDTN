import { describe, expect, it } from 'vitest'
import { optionalText, toProposalPayload } from './studentRequests'

describe('student request payloads', () => {
  it('keeps required proposal fields trimmed and sends empty optional fields as null', () => {
    expect(toProposalPayload({
      title: '  Chủ đề mới ', description: ' Mô tả ', objective: ' Mục tiêu ',
      technologies: '  ', field: '', difficulty: '', studentNote: ' ',
    })).toEqual({
      title: 'Chủ đề mới', description: 'Mô tả', objective: 'Mục tiêu',
      technologies: null, field: null, difficulty: null, studentNote: null,
    })
  })

  it('preserves selected difficulty and optional values', () => {
    const payload = toProposalPayload({
      title: 'A', description: 'B', objective: 'C', technologies: ' Vue ',
      field: ' Web ', difficulty: 'MEDIUM', studentNote: ' Xem giúp em ',
    })
    expect(payload).toMatchObject({ technologies: 'Vue', field: 'Web', difficulty: 'MEDIUM', studentNote: 'Xem giúp em' })
    expect(optionalText('   ')).toBeNull()
  })
})
