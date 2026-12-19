import { afterEach, describe, expect, it, vi } from 'vitest'
import { apiClient } from './http'
import { aiApi } from './ai'

afterEach(() => vi.restoreAllMocks())

describe('topic suggestion API', () => {
  it('uses the scoped endpoint and unwraps the response envelope', async () => {
    const payload = {
      field: 'Web', technologies: 'Vue', difficulty: 'MEDIUM' as const,
      initialIdea: null, problemStatement: 'Theo dõi tiến độ', additionalRequirements: null,
    }
    const response = { suggestions: [], generatedAt: '2026-12-14T00:00:00Z', correlationId: 'test' }
    const post = vi.spyOn(apiClient, 'post').mockResolvedValue({ data: { success: true, data: response, message: null } })

    await expect(aiApi.suggestTopics(3, 4, payload)).resolves.toEqual(response)
    expect(post).toHaveBeenCalledWith('/student/classes/3/lecturer-groups/4/ai/topic-suggestions', payload)
  })
})
