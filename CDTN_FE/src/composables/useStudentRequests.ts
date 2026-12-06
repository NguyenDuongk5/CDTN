import { reactive, ref } from 'vue'
import { studentApi } from '@/api/student'
import { toApiError } from '@/api/errors'
import type { PagedResult, StudentRequestListQuery, StudentRequestTrackingDto } from '@/api/types'

export type StudentRequestLoader = (classId: number, query: StudentRequestListQuery) => Promise<PagedResult<StudentRequestTrackingDto>>

export function useStudentRequests(loader: StudentRequestLoader = studentApi.listRequests) {
  const rows = ref<StudentRequestTrackingDto[]>([])
  const total = ref(0)
  const loading = ref(false)
  const loadError = ref<string | null>(null)
  const unavailable = ref(false)
  const query = reactive({ page: 1, pageSize: 10 })
  let sequence = 0

  async function load(classId: number) {
    const request = ++sequence
    loading.value = true
    loadError.value = null
    unavailable.value = false
    try {
      const result = await loader(classId, { page: query.page, pageSize: query.pageSize })
      if (request !== sequence) return
      rows.value = result.items
      total.value = result.total
    } catch (reason) {
      if (request !== sequence) return
      const error = toApiError(reason)
      rows.value = []
      total.value = 0
      unavailable.value = error.status === 404
      loadError.value = error.status === 404
        ? 'Lớp không còn khả dụng hoặc quyền truy cập của bạn đã thay đổi.'
        : error.message
    } finally {
      if (request === sequence) loading.value = false
    }
  }

  function clear() {
    sequence++
    rows.value = []
    total.value = 0
    loading.value = false
    loadError.value = null
    unavailable.value = false
  }

  return { rows, total, loading, loadError, unavailable, query, load, clear }
}
