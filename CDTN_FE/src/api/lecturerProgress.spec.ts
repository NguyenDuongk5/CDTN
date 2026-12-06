import { afterEach, describe, expect, it, vi } from 'vitest'
import { apiClient } from './http'
import { lecturerApi } from './lecturer'

afterEach(() => vi.restoreAllMocks())

describe('lecturer progress API', () => {
  it('sends null newStatus for a note-only update', async () => {
    const post = vi.spyOn(apiClient, 'post').mockResolvedValue({
      data: { success: true, data: { id: 1, status: 'IN_PROGRESS', content: 'Nội dung' }, message: null },
    })
    await lecturerApi.addProgress(7, { newStatus: null, content: 'Nội dung' })
    expect(post).toHaveBeenCalledWith('/lecturer/student-groups/7/progress', { newStatus: null, content: 'Nội dung' })
  })

  it('sends expectedCurrentStatus when transitioning', async () => {
    const post = vi.spyOn(apiClient, 'post').mockResolvedValue({
      data: { success: true, data: { id: 2, status: 'SUSPENDED', content: 'Tạm dừng' }, message: null },
    })
    await lecturerApi.addProgress(7, {
      newStatus: 'SUSPENDED', expectedCurrentStatus: 'IN_PROGRESS', content: 'Tạm dừng',
    })
    expect(post).toHaveBeenCalledWith('/lecturer/student-groups/7/progress', {
      newStatus: 'SUSPENDED', expectedCurrentStatus: 'IN_PROGRESS', content: 'Tạm dừng',
    })
  })
})
