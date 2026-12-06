import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/api/errors'
import { ErrorCodes, type PagedResult, type StudentClassDto } from '@/api/types'
import { useStudentClassList } from './useStudentClassList'

function item(id: number): StudentClassDto {
  return {
    id, code: `C${id}`, name: `Lớp ${id}`, semester: 'HK1', academicYear: '2026-2027', description: null,
    facultyId: null, facultyCode: null, facultyName: null, status: 'OPEN', mainLecturerId: null,
    mainLecturerName: null, registrationStart: null, registrationEnd: null, reservationDurationHours: null,
    minGroupSize: 1, maxGroupSize: 3,
    allowProposal: true, approvalPolicy: 'GROUP_LEADER', addedAt: '2026-11-03T00:00:00Z',
  }
}

const page = (items: StudentClassDto[]): PagedResult<StudentClassDto> => ({ items, total: items.length, page: 1, pageSize: 10 })

describe('student class list', () => {
  it('sends paging, keyword and status only to the student-scoped loader', async () => {
    const loader = vi.fn().mockResolvedValue(page([item(1)]))
    const list = useStudentClassList(loader)
    list.query.page = 3
    list.query.keyword = '  CNTT  '
    list.query.status = 'OPEN'
    await list.load()
    expect(loader).toHaveBeenCalledWith({ page: 3, pageSize: 10, keyword: 'CNTT', status: 'OPEN' })
    expect(list.rows.value[0]?.id).toBe(1)
  })

  it('resets paging on search and keeps an older response from overwriting a newer filter', async () => {
    let resolveOld!: (value: PagedResult<StudentClassDto>) => void
    const old = new Promise<PagedResult<StudentClassDto>>((resolve) => { resolveOld = resolve })
    const loader = vi.fn()
      .mockReturnValueOnce(old)
      .mockResolvedValueOnce(page([item(2)]))
    const list = useStudentClassList(loader)
    list.query.page = 4
    const first = list.load()
    list.query.keyword = 'mới'
    await list.search()
    resolveOld(page([item(1)]))
    await first
    expect(list.query.page).toBe(1)
    expect(list.rows.value.map((x) => x.id)).toEqual([2])
  })

  it('clears inaccessible cached rows and exposes an error for retry', async () => {
    const loader = vi.fn()
      .mockResolvedValueOnce(page([item(1)]))
      .mockRejectedValueOnce(new ApiError(404, ErrorCodes.NOT_FOUND, 'Không còn quyền truy cập.'))
      .mockResolvedValueOnce(page([]))
    const list = useStudentClassList(loader)
    await list.load()
    await list.load()
    expect(list.rows.value).toEqual([])
    expect(list.total.value).toBe(0)
    expect(list.loadError.value).toBe('Không còn quyền truy cập.')
    await list.load()
    expect(list.loadError.value).toBeNull()
  })
})
