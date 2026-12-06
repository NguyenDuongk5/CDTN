import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/api/errors'
import { ErrorCodes, type LecturerLookupDto } from '@/api/types'
import { useLecturerLookup } from './useLecturerLookup'

const lecturer = (id: number): LecturerLookupDto => ({ id, fullName: `GV ${id}`, lecturerCode: `GV${id}`, department: null })

describe('lecturer lookup', () => {
  it('uses the scoped backend lookup with classId and groupId', async () => {
    const loader = vi.fn().mockResolvedValue([lecturer(3)])
    const lookup = useLecturerLookup(loader)
    await lookup.search(10, 20, ' GV ')
    expect(loader).toHaveBeenCalledWith(10, 20, ' GV ')
    expect(lookup.options.value).toEqual([lecturer(3)])
  })

  it('keeps lookup failure separate from an empty result and supports retry', async () => {
    const loader = vi.fn()
      .mockRejectedValueOnce(new ApiError(null, ErrorCodes.NETWORK_ERROR, 'Không tải được giảng viên.'))
      .mockResolvedValueOnce([])
    const lookup = useLecturerLookup(loader)
    await lookup.search(1, undefined)
    expect(lookup.error.value).toBe('Không tải được giảng viên.')
    expect(lookup.options.value).toEqual([])
    await lookup.search(1, undefined)
    expect(lookup.error.value).toBeNull()
    expect(lookup.options.value).toEqual([])
  })

  it('ignores a stale response after class/group changes', async () => {
    let resolveOld!: (value: LecturerLookupDto[]) => void
    const old = new Promise<LecturerLookupDto[]>((resolve) => { resolveOld = resolve })
    const loader = vi.fn().mockReturnValueOnce(old).mockResolvedValueOnce([lecturer(2)])
    const lookup = useLecturerLookup(loader)
    const first = lookup.search(1, 11, '')
    await lookup.search(2, 22, '')
    resolveOld([lecturer(1)])
    await first
    expect(lookup.options.value).toEqual([lecturer(2)])
  })
})
