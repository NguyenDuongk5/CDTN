import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '@/api/errors'
import { ErrorCodes, type FacultyDto } from '@/api/types'
import { useFacultyCatalog } from '@/composables/useFacultyCatalog'
import { routes } from '@/router'
import { menuFor } from '@/utils/navigation'
import { facultyFieldErrors, facultyLabel, isFacultySelected, UNASSIGNED_FACULTY_LABEL } from './faculties'

const mocks = vi.hoisted(() => ({ listFaculties: vi.fn() }))
vi.mock('@/api/admin', () => ({ adminApi: { listFaculties: mocks.listFaculties } }))

const faculty: FacultyDto = {
  id: 1,
  code: 'CNTT',
  name: 'Công nghệ thông tin',
  createdAt: '2026-11-01T00:00:00Z',
  updatedAt: '2026-11-01T00:00:00Z',
}

describe('Faculty frontend contract', () => {
  beforeEach(() => mocks.listFaculties.mockReset())

  it('requires a valid faculty selection before an account can be submitted', () => {
    expect(isFacultySelected(null)).toBe(false)
    expect(isFacultySelected(0)).toBe(false)
    expect(isFacultySelected(1)).toBe(true)
  })

  it('shows a clear transitional label for legacy accounts without faculty', () => {
    expect(facultyLabel({ facultyCode: null, facultyName: null })).toBe(UNASSIGNED_FACULTY_LABEL)
    expect(facultyLabel({ facultyCode: 'CNTT', facultyName: 'Công nghệ thông tin' })).toBe(
      'CNTT — Công nghệ thông tin',
    )
  })

  it('uses the same required selection and legacy label for topic classes', () => {
    const legacyClass = { facultyCode: null, facultyName: null }
    expect(isFacultySelected(null)).toBe(false)
    expect(facultyLabel(legacyClass)).toBe(UNASSIGNED_FACULTY_LABEL)
  })

  it('keeps a faculty loading failure distinct from an empty catalog and supports retry', async () => {
    mocks.listFaculties.mockRejectedValueOnce(new ApiError(null, ErrorCodes.NETWORK_ERROR, 'Không tải được khoa.'))
    const catalog = useFacultyCatalog()

    await catalog.loadFaculties()
    expect(catalog.faculties.value).toEqual([])
    expect(catalog.facultyLoadError.value).toBe('Không tải được khoa.')
    expect(catalog.hasFaculties.value).toBe(false)

    mocks.listFaculties.mockResolvedValueOnce([faculty])
    await catalog.loadFaculties()
    expect(catalog.facultyLoadError.value).toBeNull()
    expect(catalog.faculties.value).toEqual([faculty])
    expect(catalog.hasFaculties.value).toBe(true)
  })

  it('maps duplicate code and name errors to the matching form fields', () => {
    const error = new ApiError(409, ErrorCodes.DUPLICATE, 'Dữ liệu đã tồn tại.', {
      code: ['Mã khoa đã tồn tại.'],
      name: ['Tên khoa đã tồn tại.'],
    })
    expect(facultyFieldErrors(error)).toEqual({
      code: 'Mã khoa đã tồn tại.',
      name: 'Tên khoa đã tồn tại.',
    })
  })

  it('exposes the faculty route and menu only to Admin', () => {
    const root = routes.find((route) => route.path === '/')
    const facultyRoute = root?.children?.find((route) => route.name === 'admin-faculties')
    expect(facultyRoute?.meta?.roles).toEqual(['ADMIN'])

    expect(menuFor('ADMIN', false).some((item) => item.path === '/admin/faculties')).toBe(true)
    expect(menuFor('LECTURER', false).some((item) => item.path === '/admin/faculties')).toBe(false)
    expect(menuFor('STUDENT', false).some((item) => item.path === '/admin/faculties')).toBe(false)
  })

  it('exposes student class routes and menu only to Student', () => {
    const root = routes.find((route) => route.path === '/')
    const list = root?.children?.find((route) => route.name === 'student-classes')
    const detail = root?.children?.find((route) => route.name === 'student-class-detail')
    expect(list?.meta?.roles).toEqual(['STUDENT'])
    expect(detail?.meta?.roles).toEqual(['STUDENT'])
    expect(menuFor('STUDENT', false).some((item) => item.path === '/student/classes')).toBe(true)
    expect(menuFor('ADMIN', false).some((item) => item.path === '/student/classes')).toBe(false)
    expect(menuFor('LECTURER', false).some((item) => item.path === '/student/classes')).toBe(false)
  })
})
