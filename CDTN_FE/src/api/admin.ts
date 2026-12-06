import { apiClient, unwrap } from './http'
import type {
  AccountListQuery,
  AddStudentsResult,
  ApiMessageResponse,
  ApiResponse,
  ClassDto,
  ClassListQuery,
  ClassPayload,
  ClassStudentDto,
  ChangeClassStatusResult,
  CloseClassResult,
  CreatedAccountResult,
  FacultyDto,
  FacultyPayload,
  LecturerDto,
  LecturerPayload,
  PagedResult,
  ResetPasswordResult,
  StudentDto,
  StudentPayload,
} from './types'

async function get<T>(url: string, params?: object): Promise<T> {
  return unwrap((await apiClient.get<ApiResponse<T>>(url, { params })).data)
}
async function send<T>(method: 'post' | 'put' | 'patch', url: string, body?: object): Promise<T> {
  return unwrap((await apiClient[method]<ApiResponse<T>>(url, body)).data)
}

/** API Admin, khớp CDTN.API/Controllers/AdminController.cs (route gốc: /api/admin). */
export const adminApi = {
  listFaculties: () => get<FacultyDto[]>('/admin/faculties'),
  createFaculty: (p: FacultyPayload) => send<FacultyDto>('post', '/admin/faculties', p),
  updateFaculty: (id: number, p: FacultyPayload) => send<FacultyDto>('put', `/admin/faculties/${id}`, p),

  listLecturers: (q: AccountListQuery) => get<PagedResult<LecturerDto>>('/admin/lecturers', q),
  createLecturer: (p: LecturerPayload) => send<CreatedAccountResult<LecturerDto>>('post', '/admin/lecturers', p),
  updateLecturer: (id: number, p: LecturerPayload) => send<LecturerDto>('put', `/admin/lecturers/${id}`, p),

  listStudents: (q: AccountListQuery) => get<PagedResult<StudentDto>>('/admin/students', q),
  createStudent: (p: StudentPayload) => send<CreatedAccountResult<StudentDto>>('post', '/admin/students', p),
  updateStudent: (id: number, p: StudentPayload) => send<StudentDto>('put', `/admin/students/${id}`, p),

  async setUserActive(id: number, isActive: boolean): Promise<string | null> {
    return (await apiClient.patch<ApiMessageResponse>(`/admin/users/${id}/status`, { isActive })).data.message
  },
  resetPassword: (id: number) => send<ResetPasswordResult>('post', `/admin/users/${id}/reset-password`),

  listClasses: (q: ClassListQuery) => get<PagedResult<ClassDto>>('/admin/classes', q),
  getClass: (id: number) => get<ClassDto>(`/admin/classes/${id}`),
  createClass: (p: ClassPayload) => send<ClassDto>('post', '/admin/classes', p),
  updateClass: (id: number, p: ClassPayload) => send<ClassDto>('put', `/admin/classes/${id}`, p),
  setMainLecturer: (id: number, lecturerId: number) =>
    send<ClassDto>('put', `/admin/classes/${id}/main-lecturer`, { lecturerId }),
  openClass: (id: number) => send<ClassDto>('post', `/admin/classes/${id}/open`),
  lockClass: (id: number) => send<ChangeClassStatusResult>('post', `/admin/classes/${id}/lock`),
  unlockClass: (id: number) => send<ChangeClassStatusResult>('post', `/admin/classes/${id}/unlock`),
  closeClass: (id: number) => send<CloseClassResult>('post', `/admin/classes/${id}/close`),

  listClassStudents: (id: number, q: { page?: number; pageSize?: number; keyword?: string }) =>
    get<PagedResult<ClassStudentDto>>(`/admin/classes/${id}/students`, q),
  addClassStudents: (id: number, studentIds: number[]) =>
    send<AddStudentsResult>('post', `/admin/classes/${id}/students`, { studentIds }),
  async removeClassStudent(id: number, studentId: number): Promise<void> {
    await apiClient.delete<ApiMessageResponse>(`/admin/classes/${id}/students/${studentId}`)
  },
}
