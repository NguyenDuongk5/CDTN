import { apiClient, unwrap } from './http'
import type {
  ApiResponse, PagedResult, StudentClassDto, StudentClassListQuery, StudentLecturerGroupDto,
  StudentLecturerGroupListQuery, StudentTopicDto, StudentTopicListQuery,
  StudentTopicRequestDto, SubmitTopicProposalPayload, SubmitTopicRegistrationPayload,
  StudentRequestListQuery, StudentRequestTrackingDto,
  InvitationCandidateDto, InvitationCandidateQuery, StudentCurrentGroupDto,
  StartAssignmentResult, StudentInvitationDto, StudentInvitationListQuery,
  LeaveStudentGroupResult, TransferStudentGroupLeaderPayload, TransferStudentGroupLeaderResult,
  StudentProgressUpdateDto,
  ReportDto, ReportReviewDto, ReportVersionDto,
} from './types'

async function get<T>(url: string, params?: object): Promise<T> {
  return unwrap((await apiClient.get<ApiResponse<T>>(url, { params })).data)
}

async function post<T>(url: string, body: object): Promise<T> {
  return unwrap((await apiClient.post<ApiResponse<T>>(url, body)).data)
}

/** API chỉ đọc dành cho sinh viên; backend giới hạn lớp theo ClassStudent hiệu lực. */
export const studentApi = {
  listClasses: (query: StudentClassListQuery) => get<PagedResult<StudentClassDto>>('/student/classes', query),
  getClass: (id: number) => get<StudentClassDto>(`/student/classes/${id}`),
  listLecturerGroups: (classId: number, query: StudentLecturerGroupListQuery) =>
    get<PagedResult<StudentLecturerGroupDto>>(`/student/classes/${classId}/lecturer-groups`, query),
  listTopics: (classId: number, groupId: number, query: StudentTopicListQuery) =>
    get<PagedResult<StudentTopicDto>>(`/student/classes/${classId}/lecturer-groups/${groupId}/topics`, query),
  getTopic: (classId: number, groupId: number, topicId: number) =>
    get<StudentTopicDto>(`/student/classes/${classId}/lecturer-groups/${groupId}/topics/${topicId}`),
  submitRegistration: (classId: number, groupId: number, topicId: number, payload: SubmitTopicRegistrationPayload) =>
    post<StudentTopicRequestDto>(`/student/classes/${classId}/lecturer-groups/${groupId}/topics/${topicId}/register`, payload),
  submitProposal: (classId: number, groupId: number, payload: SubmitTopicProposalPayload) =>
    post<StudentTopicRequestDto>(`/student/classes/${classId}/lecturer-groups/${groupId}/proposals`, payload),
  listRequests: (classId: number, query: StudentRequestListQuery) =>
    get<PagedResult<StudentRequestTrackingDto>>(`/student/classes/${classId}/requests`, query),
  getRequest: (classId: number, requestId: number) =>
    get<StudentRequestTrackingDto>(`/student/classes/${classId}/requests/${requestId}`),
  getMyGroup: async (classId: number): Promise<StudentCurrentGroupDto | null> => {
    const response = (await apiClient.get<ApiResponse<StudentCurrentGroupDto | null>>(`/student/classes/${classId}/my-group`)).data
    return response.data ?? null
  },
  listMyGroupProgress: (classId: number, query: { page?: number; pageSize?: number }) =>
    get<PagedResult<StudentProgressUpdateDto>>(`/student/classes/${classId}/my-group/progress`, query),
  startMyGroup: async (classId: number): Promise<StartAssignmentResult> =>
    unwrap((await apiClient.post<ApiResponse<StartAssignmentResult>>(`/student/classes/${classId}/my-group/start`)).data),
  leaveMyGroup: async (classId: number): Promise<LeaveStudentGroupResult> =>
    unwrap((await apiClient.post<ApiResponse<LeaveStudentGroupResult>>(`/student/classes/${classId}/my-group/leave`)).data),
  transferMyGroupLeader: (classId: number, payload: TransferStudentGroupLeaderPayload) =>
    post<TransferStudentGroupLeaderResult>(`/student/classes/${classId}/my-group/leader/transfer`, payload),
  listInvitationCandidates: (classId: number, query: InvitationCandidateQuery) =>
    get<PagedResult<InvitationCandidateDto>>(`/student/classes/${classId}/my-group/invitation-candidates`, query),
  listOutgoingInvitations: (classId: number, query: StudentInvitationListQuery) =>
    get<PagedResult<StudentInvitationDto>>(`/student/classes/${classId}/my-group/invitations`, query),
  sendInvitation: (classId: number, studentId: number) =>
    post<StudentInvitationDto>(`/student/classes/${classId}/my-group/invitations`, { studentId }),
  cancelInvitation: (classId: number, invitationId: number) =>
    post<StudentInvitationDto>(`/student/classes/${classId}/my-group/invitations/${invitationId}/cancel`, {}),
  listInvitations: (query: StudentInvitationListQuery) => get<PagedResult<StudentInvitationDto>>('/student/invitations', query),
  getInvitation: (invitationId: number) => get<StudentInvitationDto>(`/student/invitations/${invitationId}`),
  acceptInvitation: (invitationId: number) => post<StudentInvitationDto>(`/student/invitations/${invitationId}/accept`, {}),
  declineInvitation: (invitationId: number) => post<StudentInvitationDto>(`/student/invitations/${invitationId}/decline`, {}),
  getReport: (classId: number, groupId: number) => get<ReportDto>(`/student/classes/${classId}/lecturer-groups/${groupId}/reports`),
  listReportVersions: (classId: number, groupId: number) =>
    get<ReportVersionDto[]>(`/student/classes/${classId}/lecturer-groups/${groupId}/reports/versions`),
  listReportReviews: (classId: number, groupId: number) =>
    get<ReportReviewDto[]>(`/student/classes/${classId}/lecturer-groups/${groupId}/reports/reviews`),
  uploadReport: async (classId: number, groupId: number, file: File) => {
    const form = new FormData()
    form.append('file', file)
    return unwrap((await apiClient.post<ApiResponse<ReportDto>>(
      `/student/classes/${classId}/lecturer-groups/${groupId}/reports`, form,
    )).data)
  },
  reportDownloadUrl: (classId: number, groupId: number, versionId: number) =>
    `/student/classes/${classId}/lecturer-groups/${groupId}/reports/versions/${versionId}/download`,
  reportPreviewUrl: (classId: number, groupId: number, versionId: number) =>
    `/student/classes/${classId}/lecturer-groups/${groupId}/reports/versions/${versionId}/preview`,
}
