import { describe, expect, it } from 'vitest'
import { ApiError } from '@/api/errors'
import type { TopicPeriodDto } from '@/api/types'
import { useTopicPeriodList } from './useTopicPeriodList'

const sample = { id: 1, name: 'Đợt 1' } as TopicPeriodDto

describe('useTopicPeriodList', () => {
  it('thể hiện loading rồi nhận dữ liệu phân trang', async () => {
    let resolve!: (value: { items: TopicPeriodDto[]; total: number; page: number; pageSize: number }) => void
    const pending = new Promise<{ items: TopicPeriodDto[]; total: number; page: number; pageSize: number }>((done) => { resolve = done })
    const state = useTopicPeriodList(() => pending)
    const loading = state.load()
    expect(state.loading.value).toBe(true)
    resolve({ items: [sample], total: 1, page: 1, pageSize: 10 })
    await loading
    expect(state.loading.value).toBe(false)
    expect(state.rows.value).toEqual([sample])
    expect(state.total.value).toBe(1)
    expect(state.isEmpty.value).toBe(false)
  })

  it('phân biệt empty và error, đồng thời cho retry', async () => {
    let attempt = 0
    const state = useTopicPeriodList(async () => {
      attempt++
      if (attempt === 1) throw new ApiError(503, 'SERVER_UNAVAILABLE', 'Không kết nối được máy chủ.')
      return { items: [], total: 0, page: 1, pageSize: 10 }
    })
    await state.load()
    expect(state.loadError.value).toBe('Không kết nối được máy chủ.')
    expect(state.isEmpty.value).toBe(false)
    await state.load()
    expect(state.loadError.value).toBeNull()
    expect(state.isEmpty.value).toBe(true)
  })
})
