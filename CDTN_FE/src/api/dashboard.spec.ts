import { beforeEach, describe, expect, it, vi } from 'vitest'
import { apiClient } from './http'
import { dashboardApi } from './dashboard'

vi.mock('./http', async (importOriginal) => {
  const actual = await importOriginal<typeof import('./http')>()
  return {
    ...actual,
    apiClient: { get: vi.fn() },
    unwrap: <T>(body: { data: T }) => body.data,
  }
})

describe('dashboardApi', () => {
  beforeEach(() => vi.clearAllMocks())

  it('loads all accessible statistics without a class filter', async () => {
    vi.mocked(apiClient.get).mockResolvedValue({ data: { data: { topicCount: 3 } } })
    expect((await dashboardApi.statistics()).topicCount).toBe(3)
    expect(apiClient.get).toHaveBeenCalledWith('/dashboard/statistics', { params: {} })
  })

  it('passes the selected class id', async () => {
    vi.mocked(apiClient.get).mockResolvedValue({ data: { data: { topicCount: 1 } } })
    await dashboardApi.statistics(12)
    expect(apiClient.get).toHaveBeenCalledWith('/dashboard/statistics', { params: { classId: 12 } })
  })
})
