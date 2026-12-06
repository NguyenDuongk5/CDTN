import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/api/errors'
import { ErrorCodes, type PagedResult, type StudentLecturerGroupDto, type StudentTopicDto } from '@/api/types'
import { useStudentLecturerGroups } from './useStudentLecturerGroups'
import { useStudentTopics } from './useStudentTopics'

const page = <T>(items: T[]): PagedResult<T> => ({ items, total: items.length, page: 1, pageSize: 10 })
const group = (id: number): StudentLecturerGroupDto => ({ id, classId: 1, name: `G${id}`, description: null, publishedTopicCount: 1, lecturers: [] })
const topic = (id: number): StudentTopicDto => ({
  id, classId: 1, lecturerGroupId: 2, lecturerGroupName: 'G2', code: null, title: `T${id}`, description: 'D',
  objective: null, requirements: null, expectedOutput: null, technologies: null, field: null, difficulty: 'MEDIUM',
  source: 'LECTURER', status: 'PUBLISHED', supervisorLecturerId: null, supervisorLecturerName: null,
  maxMember: null, registrationStart: null, registrationEnd: null, registrationStatus: 'LOCKED', requiresCompletion: true, currentAssignment: null,
})

describe('student lecturer group catalog', () => {
  it('resets page on search and ignores a stale class response', async () => {
    let resolveOld!: (value: PagedResult<StudentLecturerGroupDto>) => void
    const old = new Promise<PagedResult<StudentLecturerGroupDto>>((resolve) => { resolveOld = resolve })
    const loader = vi.fn().mockReturnValueOnce(old).mockResolvedValueOnce(page([group(2)]))
    const list = useStudentLecturerGroups(loader)
    list.query.page = 4
    const first = list.load(1)
    list.query.keyword = 'new'
    await list.search(2)
    resolveOld(page([group(1)]))
    await first
    expect(list.query.page).toBe(1)
    expect(list.rows.value.map((x) => x.id)).toEqual([2])
    expect(loader).toHaveBeenLastCalledWith(2, { page: 1, pageSize: 10, keyword: 'new' })
  })
})

describe('student topic catalog', () => {
  it('sends difficulty, resets paging, and ignores an older filter response', async () => {
    let resolveOld!: (value: PagedResult<StudentTopicDto>) => void
    const old = new Promise<PagedResult<StudentTopicDto>>((resolve) => { resolveOld = resolve })
    const loader = vi.fn().mockReturnValueOnce(old).mockResolvedValueOnce(page([topic(2)]))
    const list = useStudentTopics(loader)
    list.query.page = 3
    const first = list.load(1, 2)
    list.query.keyword = 'locked'
    list.query.difficulty = 'HARD'
    await list.search(1, 3)
    resolveOld(page([topic(1)]))
    await first
    expect(list.query.page).toBe(1)
    expect(list.rows.value.map((x) => x.id)).toEqual([2])
    expect(loader).toHaveBeenLastCalledWith(1, 3, { page: 1, pageSize: 10, keyword: 'locked', difficulty: 'HARD' })
  })

  it('clears cached data and marks a 404 resource unavailable', async () => {
    const loader = vi.fn().mockResolvedValueOnce(page([topic(1)]))
      .mockRejectedValueOnce(new ApiError(404, ErrorCodes.NOT_FOUND, 'gone'))
    const list = useStudentTopics(loader)
    await list.load(1, 2)
    await list.load(1, 2)
    expect(list.rows.value).toEqual([])
    expect(list.total.value).toBe(0)
    expect(list.unavailable.value).toBe(true)
    expect(list.loadError.value).toContain('không còn khả dụng')
  })
})
