import { apiClient, unwrap } from './http'
import type { ApiResponse, TopicSuggestionRequest, TopicSuggestionResponse } from './types'

/** Client cho trợ lý AI. Kết quả chỉ giữ trong state của màn hình, không lưu trình duyệt. */
export const aiApi = {
  suggestTopics: async (classId: number, groupId: number, payload: TopicSuggestionRequest): Promise<TopicSuggestionResponse> =>
    unwrap((await apiClient.post<ApiResponse<TopicSuggestionResponse>>(
      `/student/classes/${classId}/lecturer-groups/${groupId}/ai/topic-suggestions`, payload,
    )).data),
}
