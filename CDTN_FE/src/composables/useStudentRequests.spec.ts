import { describe, expect, it } from 'vitest'
import type { PagedResult, StudentRequestTrackingDto } from '@/api/types'
import { useStudentRequests } from './useStudentRequests'

function deferred<T>() {
  let resolve!: (value: T) => void
  const promise = new Promise<T>((done) => { resolve = done })
  return { promise, resolve }
}

const row = (id: number) => ({ id } as StudentRequestTrackingDto)
const page = (id: number): PagedResult<StudentRequestTrackingDto> => ({ items: [row(id)], total: 1, page: 1, pageSize: 10 })

describe('useStudentRequests', () => {
  it('uses backend total and ignores a late response after switching class', async () => {
    const first = deferred<PagedResult<StudentRequestTrackingDto>>()
    const second = deferred<PagedResult<StudentRequestTrackingDto>>()
    const state = useStudentRequests((classId) => classId === 1 ? first.promise : second.promise)

    const oldLoad = state.load(1)
    const newLoad = state.load(2)
    second.resolve(page(22))
    await newLoad
    first.resolve({ items: [row(11)], total: 99, page: 1, pageSize: 10 })
    await oldLoad

    expect(state.rows.value.map((item) => item.id)).toEqual([22])
    expect(state.total.value).toBe(1)
  })

  it('clear invalidates a pending detail-list response', async () => {
    const pending = deferred<PagedResult<StudentRequestTrackingDto>>()
    const state = useStudentRequests(() => pending.promise)
    const load = state.load(1)
    state.clear()
    pending.resolve(page(1))
    await load
    expect(state.rows.value).toEqual([])
  })
})
