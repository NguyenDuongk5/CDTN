import { apiClient, unwrap } from './http'
import type {
  ApiResponse,
  ApiMessageResponse,
  CreateTopicPeriodPayload,
  PagedResult,
  PeriodMemberDto,
  PeriodMemberListQuery,
  PeriodMembershipResult,
  TopicPeriodDto,
  TopicPeriodListQuery,
  TopicPeriodMutationResult,
  UpdateTopicPeriodPayload,
} from './types'

async function get<T>(url: string, params?: object): Promise<T> {
  return unwrap((await apiClient.get<ApiResponse<T>>(url, { params })).data)
}

export const topicPeriodApi = {
  list: (query: TopicPeriodListQuery) =>
    get<PagedResult<TopicPeriodDto>>('/topic-periods', query),
  get: (id: number) => get<TopicPeriodDto>(`/topic-periods/${id}`),
  members: (id: number, query: PeriodMemberListQuery) =>
    get<PagedResult<PeriodMemberDto>>(`/topic-periods/${id}/members`, query),
  async join(id: number): Promise<PeriodMembershipResult> {
    const response = await apiClient.post<ApiResponse<PeriodMembershipResult>>(`/topic-periods/${id}/join`)
    return unwrap(response.data)
  },
  async leave(id: number): Promise<PeriodMembershipResult> {
    const response = await apiClient.post<ApiResponse<PeriodMembershipResult>>(`/topic-periods/${id}/leave`)
    return unwrap(response.data)
  },
  async create(payload: CreateTopicPeriodPayload): Promise<TopicPeriodDto> {
    const response = await apiClient.post<ApiResponse<TopicPeriodDto>>('/topic-periods', payload)
    return unwrap(response.data)
  },
  async update(id: number, payload: UpdateTopicPeriodPayload): Promise<TopicPeriodMutationResult> {
    const response = await apiClient.put<ApiResponse<TopicPeriodMutationResult>>(`/topic-periods/${id}`, payload)
    return unwrap(response.data)
  },
  async lock(id: number): Promise<TopicPeriodMutationResult> {
    return unwrap((await apiClient.post<ApiResponse<TopicPeriodMutationResult>>(`/topic-periods/${id}/lock`)).data)
  },
  async open(id: number): Promise<TopicPeriodMutationResult> {
    return unwrap((await apiClient.post<ApiResponse<TopicPeriodMutationResult>>(`/topic-periods/${id}/open`)).data)
  },
  async close(id: number): Promise<TopicPeriodMutationResult> {
    return unwrap((await apiClient.post<ApiResponse<TopicPeriodMutationResult>>(`/topic-periods/${id}/close`)).data)
  },
  async setAllowProposal(id: number, allowProposal: boolean): Promise<TopicPeriodMutationResult> {
    const response = await apiClient.patch<ApiResponse<TopicPeriodMutationResult>>(
      `/topic-periods/${id}/allow-proposal`, { allowProposal },
    )
    return unwrap(response.data)
  },
  async delete(id: number): Promise<string | null> {
    const response = await apiClient.delete<ApiMessageResponse>(`/topic-periods/${id}`)
    return response.data.message
  },
}
