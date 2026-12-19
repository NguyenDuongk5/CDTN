import { apiClient, unwrap } from './http'
import type {
  AddProgressPayload, ApiMessageResponse, ApiResponse, ApproveResult, ClassStatus, CreateGroupPayload, HideTopicResult, LecturerClassDto,
  LecturerGroupDto, LecturerGroupRole, LecturerLookupDto, PagedResult, ProgressUpdateDto, RequestDto, RequestListQuery,
  ExtendReservationResult, StudentGroupDetailDto, StudentGroupDto, StudentGroupListQuery, TopicDto, TopicListQuery, TopicPayload, TopicStatus,
  UpdateGroupPayload,
  ReportDto, ReportReviewDto, ReportReviewPayload,
} from './types'

async function get<T>(url: string, params?: object): Promise<T> {
  return unwrap((await apiClient.get<ApiResponse<T>>(url, { params })).data)
}
async function send<T>(method: 'post' | 'put' | 'patch', url: string, body?: object): Promise<T> {
  return unwrap((await apiClient[method]<ApiResponse<T>>(url, body)).data)
}
async function remove<T>(url: string): Promise<T> {
  return unwrap((await apiClient.delete<ApiResponse<T>>(url)).data)
}
async function removeNoData(url: string): Promise<string | null> {
  return (await apiClient.delete<ApiMessageResponse>(url)).data.message
}

/** API giảng viên, khớp CDTN.API/Controllers/LecturerController.cs (route gốc: /api/lecturer). */
export const lecturerApi = {
  listClasses: (q: { page?: number; pageSize?: number; keyword?: string; status?: ClassStatus }) =>
    get<PagedResult<LecturerClassDto>>('/lecturer/classes', q),
  getClass: (id: number) => get<LecturerClassDto>(`/lecturer/classes/${id}`),

  listGroups: (classId: number) => get<LecturerGroupDto[]>(`/lecturer/classes/${classId}/lecturer-groups`),
  createGroup: (classId: number, p: CreateGroupPayload) =>
    send<LecturerGroupDto>('post', `/lecturer/classes/${classId}/lecturer-groups`, p),
  updateGroup: (id: number, p: UpdateGroupPayload) => send<LecturerGroupDto>('put', `/lecturer/lecturer-groups/${id}`, p),
  setGroupActive: (id: number, isActive: boolean) =>
    send<LecturerGroupDto>('patch', `/lecturer/lecturer-groups/${id}/status`, { isActive }),
  deleteGroup: (id: number) => removeNoData(`/lecturer/lecturer-groups/${id}`),
  addMember: (groupId: number, lecturerId: number, role: LecturerGroupRole) =>
    send<LecturerGroupDto>('post', `/lecturer/lecturer-groups/${groupId}/members`, { lecturerId, role }),
  setMemberRole: (groupId: number, lecturerId: number, role: LecturerGroupRole) =>
    send<LecturerGroupDto>('put', `/lecturer/lecturer-groups/${groupId}/members/${lecturerId}`, { role }),
  removeMember: (groupId: number, lecturerId: number) =>
    remove<LecturerGroupDto>(`/lecturer/lecturer-groups/${groupId}/members/${lecturerId}`),
  lookupLecturers: (classId: number, groupId: number | undefined, keyword: string) =>
    get<LecturerLookupDto[]>(`/lecturer/classes/${classId}/lecturer-lookup`, { groupId, keyword: keyword || undefined }),

  listTopics: (classId: number, q: TopicListQuery) => get<PagedResult<TopicDto>>(`/lecturer/classes/${classId}/topics`, q),
  getTopic: (id: number) => get<TopicDto>(`/lecturer/topics/${id}`),
  createTopic: (groupId: number, p: TopicPayload) => send<TopicDto>('post', `/lecturer/lecturer-groups/${groupId}/topics`, p),
  updateTopic: (id: number, p: TopicPayload) => send<TopicDto>('put', `/lecturer/topics/${id}`, p),
  setTopicStatus: (id: number, status: TopicStatus) =>
    send<HideTopicResult>('patch', `/lecturer/topics/${id}/status`, { status }),
  deleteTopic: (id: number) => removeNoData(`/lecturer/topics/${id}`),

  listRequests: (classId: number, q: RequestListQuery) =>
    get<PagedResult<RequestDto>>(`/lecturer/classes/${classId}/requests`, q),
  getRequest: (id: number) => get<RequestDto>(`/lecturer/requests/${id}`),
  approve: (id: number, body: { reviewNote?: string | null; topic: TopicPayload | null }) =>
    send<ApproveResult>('post', `/lecturer/requests/${id}/approve`, body),
  reject: (id: number, reviewNote: string) => send<RequestDto>('post', `/lecturer/requests/${id}/reject`, { reviewNote }),

  listStudentGroups: (classId: number, q: StudentGroupListQuery) =>
    get<PagedResult<StudentGroupDto>>(`/lecturer/classes/${classId}/student-groups`, q),
  getStudentGroup: (id: number) => get<StudentGroupDetailDto>(`/lecturer/student-groups/${id}`),
  addProgress: (id: number, body: AddProgressPayload) =>
    send<ProgressUpdateDto>('post', `/lecturer/student-groups/${id}/progress`, body),
  unassign: (id: number, reason: string) =>
    send<StudentGroupDto>('post', `/lecturer/student-groups/${id}/unassign`, { reason }),
  extendReservation: (id: number, body: { newExpiresAt: string; reason: string }) =>
    send<ExtendReservationResult>('post', `/lecturer/student-groups/${id}/reservation/extend`, body),
  getReport: (classId: number, groupId: number) => get<ReportDto>(`/lecturer/classes/${classId}/student-groups/${groupId}/reports`),
  listReportReviews: (classId: number, groupId: number) =>
    get<ReportReviewDto[]>(`/lecturer/classes/${classId}/student-groups/${groupId}/reports/reviews`),
  reviewReport: (classId: number, groupId: number, versionId: number, payload: ReportReviewPayload) =>
    send<ReportReviewDto>('post', `/lecturer/classes/${classId}/lecturer-groups/${groupId}/reports/versions/${versionId}/reviews`, payload),
  reportDownloadUrl: (classId: number, groupId: number, versionId: number) =>
    `/lecturer/classes/${classId}/student-groups/${groupId}/reports/versions/${versionId}/download`,
  reportPreviewUrl: (classId: number, groupId: number, versionId: number) =>
    `/lecturer/classes/${classId}/student-groups/${groupId}/reports/versions/${versionId}/preview`,
}
