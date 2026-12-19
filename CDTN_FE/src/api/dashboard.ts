import { apiClient, unwrap } from './http'
import type { ApiResponse, DashboardStatistics } from './types'

export const dashboardApi = {
  statistics: async (classId?: number): Promise<DashboardStatistics> =>
    unwrap(
      (
        await apiClient.get<ApiResponse<DashboardStatistics>>('/dashboard/statistics', {
          params: classId == null ? {} : { classId },
        })
      ).data,
    ),
}
