import { describe, expect, it } from 'vitest'
import { hasSuggestionCriteria, suggestionToProposal, toSuggestionRequest } from './topicSuggestions'

describe('topic suggestion mapping', () => {
  it('sends optional criteria as null and trims values', () => {
    const values = { field: ' Web ', technologies: ' ', difficulty: '' as const, initialIdea: '', problemStatement: ' Need ', additionalRequirements: ' ' }
    expect(hasSuggestionCriteria(values)).toBe(true)
    expect(toSuggestionRequest(values))
      .toEqual({ field: 'Web', technologies: null, difficulty: null, initialIdea: null, problemStatement: 'Need', additionalRequirements: null })
  })

  it('rejects a criteria form with no meaningful input', () => {
    expect(hasSuggestionCriteria({ field: ' ', technologies: '', difficulty: '', initialIdea: ' ', problemStatement: '', additionalRequirements: '' })).toBe(false)
  })

  it('keeps scope and expected functions editable in the proposal description', () => {
    const result = suggestionToProposal({
      title: ' T ', description: ' Mô tả ', objective: ' Mục tiêu ',
      expectedFunctions: ['Đăng nhập', 'Báo cáo'], technologies: ['Vue', 'API'], scope: 'Phạm vi MVP', difficulty: 'EASY',
    }, 'Web')
    expect(result).toMatchObject({ title: 'T', objective: 'Mục tiêu', technologies: 'Vue, API', field: 'Web', difficulty: 'EASY' })
    expect(result.description).toContain('Phạm vi:')
    expect(result.description).toContain('- Đăng nhập')
  })
})
