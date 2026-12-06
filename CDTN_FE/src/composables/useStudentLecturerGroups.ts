import { reactive, ref } from 'vue'
import { studentApi } from '@/api/student'
import { toApiError } from '@/api/errors'
import type { PagedResult, StudentLecturerGroupDto, StudentLecturerGroupListQuery } from '@/api/types'

export type StudentGroupLoader = (classId: number, query: StudentLecturerGroupListQuery) => Promise<PagedResult<StudentLecturerGroupDto>>

export function useStudentLecturerGroups(loader: StudentGroupLoader = studentApi.listLecturerGroups) {
  const rows = ref<StudentLecturerGroupDto[]>([])
  const total = ref(0)
  const loading = ref(false)
  const loadError = ref<string | null>(null)
  const unavailable = ref(false)
  const query = reactive({ page: 1, pageSize: 10, keyword: '' })
  let sequence = 0

  async function load(classId: number) {
    const request = ++sequence
    loading.value = true
    loadError.value = null
    unavailable.value = false
    try {
      const result = await loader(classId, {
        page: query.page, pageSize: query.pageSize, keyword: query.keyword.trim() || undefined,
      })
      if (request !== sequence) return
      rows.value = result.items
      total.value = result.total
    } catch (reason) {
      if (request !== sequence) return
      const error = toApiError(reason)
      rows.value = []
      total.value = 0
      unavailable.value = error.status === 404
      loadError.value = error.status === 404 ? 'Lớp không còn khả dụng hoặc quyền truy cập đã bị thu hồi.' : error.message
    } finally {
      if (request === sequence) loading.value = false
    }
  }

  function search(classId: number) {
    query.page = 1
    return load(classId)
  }

  function clear() {
    sequence++
    rows.value = []
    total.value = 0
    loadError.value = null
    unavailable.value = false
    loading.value = false
  }

  return { rows, total, loading, loadError, unavailable, query, load, search, clear }
}
