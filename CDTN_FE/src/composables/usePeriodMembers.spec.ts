import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { PagedResult, PeriodMemberDto } from '@/api/types'

const membersApi = vi.fn()

import { usePeriodMembers } from './usePeriodMembers'

function member(userId: number, status: 'JOINED' | 'LEFT' = 'JOINED'): PeriodMemberDto {
  return {
    userId, fullName: `User ${userId}`, memberRole: 'STUDENT', facultyId: null,
    facultyCode: null, facultyName: null, status,
    joinDate: '2026-11-01T00:00:00Z', leaveDate: status === 'LEFT' ? '2026-11-02T00:00:00Z' : null,
  }
}

function result(...items: PeriodMemberDto[]): PagedResult<PeriodMemberDto> {
  return { items, total: items.length, page: 1, pageSize: 10 }
}

function deferred<T>() {
  let resolve!: (value: T) => void
  const promise = new Promise<T>((done) => { resolve = done })
  return { promise, resolve }
}

describe('usePeriodMembers', () => {
  beforeEach(() => membersApi.mockReset())

  it('gửi phân trang/trạng thái và reset trang khi đổi bộ lọc', async () => {
    membersApi.mockResolvedValue(result(member(1)))
    const state = usePeriodMembers(vi.fn(), membersApi)
    state.reset(12)
    state.query.page = 3
    await state.setStatus('LEFT')
    expect(state.query.page).toBe(1)
    expect(membersApi).toHaveBeenLastCalledWith(12, { page: 1, pageSize: 10, status: 'LEFT' })
  })

  it('không để response của route cũ ghi đè route mới', async () => {
    const oldRequest = deferred<PagedResult<PeriodMemberDto>>()
    const newRequest = deferred<PagedResult<PeriodMemberDto>>()
    membersApi.mockReturnValueOnce(oldRequest.promise).mockReturnValueOnce(newRequest.promise)
    const state = usePeriodMembers(vi.fn(), membersApi)
    state.reset(1)
    const oldLoad = state.load()
    state.reset(2)
    const newLoad = state.load()
    newRequest.resolve(result(member(2)))
    await newLoad
    oldRequest.resolve(result(member(1)))
    await oldLoad
    expect(state.rows.value.map((item) => item.userId)).toEqual([2])
  })

  it('không để response của bộ lọc cũ ghi đè bộ lọc mới', async () => {
    const joinedRequest = deferred<PagedResult<PeriodMemberDto>>()
    const leftRequest = deferred<PagedResult<PeriodMemberDto>>()
    membersApi.mockReturnValueOnce(joinedRequest.promise).mockReturnValueOnce(leftRequest.promise)
    const state = usePeriodMembers(vi.fn(), membersApi)
    state.reset(1)
    const joinedLoad = state.load()
    const leftLoad = state.setStatus('LEFT')
    leftRequest.resolve(result(member(2, 'LEFT')))
    await leftLoad
    joinedRequest.resolve(result(member(1)))
    await joinedLoad
    expect(state.query.status).toBe('LEFT')
    expect(state.rows.value[0]?.status).toBe('LEFT')
  })

  it('xóa dữ liệu và báo caller tải lại chi tiết khi API trả 403', async () => {
    const forbidden = vi.fn()
    const loader = async () => {
      throw {
        isAxiosError: true,
        response: { status: 403, data: { success: false, code: 'FORBIDDEN', message: 'Mất quyền' } },
      }
    }
    const state = usePeriodMembers(forbidden, loader)
    state.rows.value = [member(1)]
    state.reset(1)
    await state.load()
    expect(state.rows.value).toEqual([])
    expect(forbidden).toHaveBeenCalledOnce()
  })
})
